using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using System.Text.Json;
using VoxCrit.Generation;
using VoxCrit.Imaging;
using VoxCrit.Meshing;
using VoxCrit.Spec;

namespace VoxCrit.Export;

/// <summary>
/// Writes a character as a single binary glTF 2.0 file (.glb). No third-party dependencies.
///
/// Layout:
///   Character (root)
///   ├─ Body        skinned mesh (body + "merged" items)
///   └─ Hips …      bone hierarchy; slot nodes ("Slot_hand_r") and item meshes ("Item_sword") hang off bones
/// One material with a 16x16 palette texture sampled with NEAREST filtering.
/// </summary>
public static class GlbExporter
{
    public const string Generator = "VoxCrit 0.1.0";

    public static byte[] Export(GeneratedCharacter c)
    {
        var bin = new BinaryBuilder();
        var skel = c.Skeleton;
        int boneCount = skel.Bones.Count;
        const int firstBoneNode = 2;

        // ---------------- nodes ----------------
        var nodes = new List<NodeDef>
        {
            new NodeDef { Name = c.Spec.Name },
            new NodeDef { Name = "Body", Mesh = 0, Skin = 0 },
        };
        for (int i = 0; i < boneCount; i++)
            nodes.Add(new NodeDef { Name = skel.Bones[i].Name, Translation = skel.LocalBindTranslation(i) });
        for (int i = 0; i < boneCount; i++)
        {
            int p = skel.Bones[i].Parent;
            if (p < 0) nodes[0].Children.Add(firstBoneNode + i);
            else nodes[firstBoneNode + p].Children.Add(firstBoneNode + i);
        }

        // ---------------- meshes ----------------
        var meshes = new List<(string Name, int[] Attributes, int Indices)>();
        meshes.Add(("Body", WriteMeshAttributes(bin, c.Body, skinned: true), WriteIndices(bin, c.Body)));

        foreach (var slot in c.Slots)
        {
            int boneNode = firstBoneNode + slot.Bone;
            int parentForItem = boneNode;
            bool itemUsesSlotTransform = true;
            if (slot.ExportsNode)
            {
                var slotNode = new NodeDef { Name = "Slot_" + slot.Name, Translation = slot.LocalPosition, Rotation = slot.LocalRotation };
                nodes.Add(slotNode);
                nodes[boneNode].Children.Add(nodes.Count - 1);
                parentForItem = nodes.Count - 1;
                itemUsesSlotTransform = false;
            }
            if (slot.ExportsItemMesh)
            {
                int meshIndex = meshes.Count;
                meshes.Add(("Item_" + slot.ItemId, WriteMeshAttributes(bin, slot.ItemMesh!, skinned: false), WriteIndices(bin, slot.ItemMesh!)));
                var itemNode = new NodeDef { Name = $"Item_{slot.ItemId}@{slot.Name}", Mesh = meshIndex };
                if (itemUsesSlotTransform) { itemNode.Translation = slot.LocalPosition; itemNode.Rotation = slot.LocalRotation; }
                nodes.Add(itemNode);
                nodes[parentForItem].Children.Add(nodes.Count - 1);
            }
        }

        // ---------------- skin ----------------
        var ibm = new float[boneCount * 16];
        for (int i = 0; i < boneCount; i++)
        {
            var p = skel.Bones[i].BindPosition;
            // Column-major translation by -pivot.
            ibm[i * 16 + 0] = 1; ibm[i * 16 + 5] = 1; ibm[i * 16 + 10] = 1; ibm[i * 16 + 15] = 1;
            ibm[i * 16 + 12] = -p.X; ibm[i * 16 + 13] = -p.Y; ibm[i * 16 + 14] = -p.Z;
        }
        int ibmAccessor = bin.AddAccessor(bin.AddView(ToBytes(ibm), null), 5126, boneCount, "MAT4");

        // ---------------- texture ----------------
        int imageView = bin.AddView(PngWriter.Encode(16, 16, c.Palette.ToRgbaPixels()), null);

        // ---------------- animations ----------------
        var animations = new List<(string Name, List<(int Input, int Output, string Path, int Node)> Channels, float Speed, bool Loop)>();
        foreach (var clip in c.Clips)
        {
            int input = bin.AddAccessor(bin.AddView(ToBytes(clip.Times), null), 5126, clip.Times.Length, "SCALAR",
                min: new[] { clip.Times[0] }, max: new[] { clip.Times[clip.Times.Length - 1] });
            var channels = new List<(int, int, string, int)>();
            for (int b = 0; b < clip.Rotations.Length; b++)
            {
                var keys = clip.Rotations[b];
                if (keys == null) continue;
                var data = new float[keys.Length * 4];
                for (int k = 0; k < keys.Length; k++)
                {
                    data[k * 4] = keys[k].X; data[k * 4 + 1] = keys[k].Y; data[k * 4 + 2] = keys[k].Z; data[k * 4 + 3] = keys[k].W;
                }
                int output = bin.AddAccessor(bin.AddView(ToBytes(data), null), 5126, keys.Length, "VEC4");
                channels.Add((input, output, "rotation", firstBoneNode + b));
            }
            if (clip.HipsTranslation.Length > 0)
            {
                var data = new float[clip.HipsTranslation.Length * 3];
                for (int k = 0; k < clip.HipsTranslation.Length; k++)
                {
                    data[k * 3] = clip.HipsTranslation[k].X; data[k * 3 + 1] = clip.HipsTranslation[k].Y; data[k * 3 + 2] = clip.HipsTranslation[k].Z;
                }
                int output = bin.AddAccessor(bin.AddView(ToBytes(data), null), 5126, clip.HipsTranslation.Length, "VEC3");
                channels.Add((input, output, "translation", firstBoneNode));
            }
            animations.Add((clip.Name, channels, clip.SpeedMetersPerSecond, clip.Loop));
        }

        // ---------------- JSON ----------------
        using var jsonStream = new MemoryStream();
        using (var w = new Utf8JsonWriter(jsonStream))
        {
            w.WriteStartObject();

            w.WriteStartObject("asset");
            w.WriteString("version", "2.0");
            w.WriteString("generator", Generator);
            w.WriteEndObject();

            w.WriteNumber("scene", 0);
            w.WriteStartArray("scenes");
            w.WriteStartObject();
            w.WriteString("name", c.Spec.Name);
            w.WriteStartArray("nodes"); w.WriteNumberValue(0); w.WriteNumberValue(1); w.WriteEndArray();
            w.WriteStartObject("extras");
            w.WriteStartObject("voxcrit");
            w.WriteString("version", Generator);
            w.WriteNumber("voxelSize", c.VoxelSize);
            w.WritePropertyName("spec");
            w.WriteRawValue(JsonSerializer.Serialize(c.Spec.ToSpec(), SpecJson.Options));
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteEndArray();

            w.WriteStartArray("nodes");
            foreach (var n in nodes) n.Write(w);
            w.WriteEndArray();

            w.WriteStartArray("meshes");
            foreach (var m in meshes)
            {
                w.WriteStartObject();
                w.WriteString("name", m.Name);
                w.WriteStartArray("primitives");
                w.WriteStartObject();
                w.WriteStartObject("attributes");
                w.WriteNumber("POSITION", m.Attributes[0]);
                w.WriteNumber("NORMAL", m.Attributes[1]);
                w.WriteNumber("TEXCOORD_0", m.Attributes[2]);
                if (m.Attributes.Length > 3) { w.WriteNumber("JOINTS_0", m.Attributes[3]); w.WriteNumber("WEIGHTS_0", m.Attributes[4]); }
                w.WriteEndObject();
                w.WriteNumber("indices", m.Indices);
                w.WriteNumber("material", 0);
                w.WriteNumber("mode", 4);
                w.WriteEndObject();
                w.WriteEndArray();
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteStartArray("skins");
            w.WriteStartObject();
            w.WriteString("name", "Armature");
            w.WriteNumber("inverseBindMatrices", ibmAccessor);
            w.WriteNumber("skeleton", firstBoneNode);
            w.WriteStartArray("joints");
            for (int i = 0; i < boneCount; i++) w.WriteNumberValue(firstBoneNode + i);
            w.WriteEndArray();
            w.WriteEndObject();
            w.WriteEndArray();

            w.WriteStartArray("materials");
            w.WriteStartObject();
            w.WriteString("name", "VoxCritPalette");
            w.WriteStartObject("pbrMetallicRoughness");
            w.WriteStartObject("baseColorTexture"); w.WriteNumber("index", 0); w.WriteEndObject();
            w.WriteNumber("metallicFactor", 0);
            w.WriteNumber("roughnessFactor", 1);
            w.WriteEndObject();
            w.WriteEndObject();
            w.WriteEndArray();

            w.WriteStartArray("textures");
            w.WriteStartObject(); w.WriteNumber("source", 0); w.WriteNumber("sampler", 0); w.WriteEndObject();
            w.WriteEndArray();
            w.WriteStartArray("samplers");
            w.WriteStartObject();
            w.WriteNumber("magFilter", 9728); w.WriteNumber("minFilter", 9728); // NEAREST: crisp voxel colours
            w.WriteNumber("wrapS", 33071); w.WriteNumber("wrapT", 33071);    // CLAMP_TO_EDGE
            w.WriteEndObject();
            w.WriteEndArray();
            w.WriteStartArray("images");
            w.WriteStartObject();
            w.WriteString("name", "palette");
            w.WriteNumber("bufferView", imageView);
            w.WriteString("mimeType", "image/png");
            w.WriteEndObject();
            w.WriteEndArray();

            if (animations.Count > 0)
            {
                w.WriteStartArray("animations");
                foreach (var a in animations)
                {
                    w.WriteStartObject();
                    w.WriteString("name", a.Name);
                    w.WriteStartArray("samplers");
                    foreach (var ch in a.Channels)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("input", ch.Input); w.WriteNumber("output", ch.Output); w.WriteString("interpolation", "LINEAR");
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteStartArray("channels");
                    for (int i = 0; i < a.Channels.Count; i++)
                    {
                        w.WriteStartObject();
                        w.WriteNumber("sampler", i);
                        w.WriteStartObject("target"); w.WriteNumber("node", a.Channels[i].Node); w.WriteString("path", a.Channels[i].Path); w.WriteEndObject();
                        w.WriteEndObject();
                    }
                    w.WriteEndArray();
                    w.WriteStartObject("extras");
                    w.WriteBoolean("loop", a.Loop);
                    w.WriteNumber("speed", a.Speed);
                    w.WriteEndObject();
                    w.WriteEndObject();
                }
                w.WriteEndArray();
            }

            bin.WriteJson(w);
            w.WriteEndObject();
        }

        return Pack(jsonStream.ToArray(), bin.ToArray());
    }

    // ------------------------------------------------------------------ mesh data

    private static int[] WriteMeshAttributes(BinaryBuilder bin, MeshData m, bool skinned)
    {
        int n = m.VertexCount;
        var pos = new float[n * 3]; var nrm = new float[n * 3]; var uv = new float[n * 2];
        var (min, max) = m.Bounds();
        for (int i = 0; i < n; i++)
        {
            pos[i * 3] = m.Positions[i].X; pos[i * 3 + 1] = m.Positions[i].Y; pos[i * 3 + 2] = m.Positions[i].Z;
            nrm[i * 3] = m.Normals[i].X; nrm[i * 3 + 1] = m.Normals[i].Y; nrm[i * 3 + 2] = m.Normals[i].Z;
            uv[i * 2] = m.Uvs[i].X; uv[i * 2 + 1] = m.Uvs[i].Y;
        }
        var result = new List<int>
        {
            bin.AddAccessor(bin.AddView(ToBytes(pos), 34962), 5126, n, "VEC3", new[] { min.X, min.Y, min.Z }, new[] { max.X, max.Y, max.Z }),
            bin.AddAccessor(bin.AddView(ToBytes(nrm), 34962), 5126, n, "VEC3"),
            bin.AddAccessor(bin.AddView(ToBytes(uv), 34962), 5126, n, "VEC2"),
        };
        if (skinned)
        {
            var joints = new byte[n * 4];
            var weights = new float[n * 4];
            for (int i = 0; i < n; i++) { joints[i * 4] = m.Joints[i]; weights[i * 4] = 1f; }
            result.Add(bin.AddAccessor(bin.AddView(joints, 34962), 5121, n, "VEC4"));
            result.Add(bin.AddAccessor(bin.AddView(ToBytes(weights), 34962), 5126, n, "VEC4"));
        }
        return result.ToArray();
    }

    private static int WriteIndices(BinaryBuilder bin, MeshData m)
    {
        if (m.VertexCount <= ushort.MaxValue)
        {
            var data = new byte[m.Indices.Count * 2];
            for (int i = 0; i < m.Indices.Count; i++) { data[i * 2] = (byte)m.Indices[i]; data[i * 2 + 1] = (byte)(m.Indices[i] >> 8); }
            return bin.AddAccessor(bin.AddView(data, 34963), 5123, m.Indices.Count, "SCALAR");
        }
        var ints = new byte[m.Indices.Count * 4];
        Buffer.BlockCopy(m.Indices.ToArray(), 0, ints, 0, ints.Length);
        return bin.AddAccessor(bin.AddView(ints, 34963), 5125, m.Indices.Count, "SCALAR");
    }

    private static byte[] ToBytes(float[] data)
    {
        var bytes = new byte[data.Length * 4];
        Buffer.BlockCopy(data, 0, bytes, 0, bytes.Length);
        if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("GLB export requires a little-endian platform.");
        return bytes;
    }

    // ------------------------------------------------------------------ GLB container

    private static byte[] Pack(byte[] json, byte[] bin)
    {
        int jsonPadded = (json.Length + 3) & ~3, binPadded = (bin.Length + 3) & ~3;
        int total = 12 + 8 + jsonPadded + 8 + binPadded;
        using var ms = new MemoryStream(total);
        using var bw = new BinaryWriter(ms);
        bw.Write(0x46546C67u); // "glTF"
        bw.Write(2u);
        bw.Write((uint)total);
        bw.Write((uint)jsonPadded); bw.Write(0x4E4F534Au); // "JSON"
        bw.Write(json);
        for (int i = json.Length; i < jsonPadded; i++) bw.Write((byte)0x20);
        bw.Write((uint)binPadded); bw.Write(0x004E4942u); // "BIN\0"
        bw.Write(bin);
        for (int i = bin.Length; i < binPadded; i++) bw.Write((byte)0);
        bw.Flush();
        return ms.ToArray();
    }

    private sealed class NodeDef
    {
        public string Name = "";
        public int? Mesh, Skin;
        public Vector3? Translation;
        public Quaternion? Rotation;
        public List<int> Children = new();

        public void Write(Utf8JsonWriter w)
        {
            w.WriteStartObject();
            w.WriteString("name", Name);
            if (Mesh.HasValue) w.WriteNumber("mesh", Mesh.Value);
            if (Skin.HasValue) w.WriteNumber("skin", Skin.Value);
            if (Translation.HasValue && Translation.Value != Vector3.Zero)
            {
                var t = Translation.Value;
                w.WriteStartArray("translation"); w.WriteNumberValue(t.X); w.WriteNumberValue(t.Y); w.WriteNumberValue(t.Z); w.WriteEndArray();
            }
            if (Rotation.HasValue && Rotation.Value != Quaternion.Identity)
            {
                var r = Quaternion.Normalize(Rotation.Value);
                w.WriteStartArray("rotation"); w.WriteNumberValue(r.X); w.WriteNumberValue(r.Y); w.WriteNumberValue(r.Z); w.WriteNumberValue(r.W); w.WriteEndArray();
            }
            if (Children.Count > 0)
            {
                w.WriteStartArray("children");
                foreach (var ch in Children) w.WriteNumberValue(ch);
                w.WriteEndArray();
            }
            w.WriteEndObject();
        }
    }

    /// <summary>Accumulates the binary chunk, buffer views (4-byte aligned) and accessors.</summary>
    private sealed class BinaryBuilder
    {
        private readonly MemoryStream _data = new();
        private readonly List<(int Offset, int Length, int? Target)> _views = new();
        private readonly List<(int View, int ComponentType, int Count, string Type, float[]? Min, float[]? Max)> _accessors = new();

        public int AddView(byte[] bytes, int? target)
        {
            while (_data.Length % 4 != 0) _data.WriteByte(0);
            int offset = (int)_data.Length;
            _data.Write(bytes, 0, bytes.Length);
            _views.Add((offset, bytes.Length, target));
            return _views.Count - 1;
        }

        public int AddAccessor(int view, int componentType, int count, string type, float[]? min = null, float[]? max = null)
        {
            _accessors.Add((view, componentType, count, type, min, max));
            return _accessors.Count - 1;
        }

        public byte[] ToArray() => _data.ToArray();

        public void WriteJson(Utf8JsonWriter w)
        {
            w.WriteStartArray("buffers");
            w.WriteStartObject(); w.WriteNumber("byteLength", (_data.Length + 3) & ~3); w.WriteEndObject();
            w.WriteEndArray();

            w.WriteStartArray("bufferViews");
            foreach (var v in _views)
            {
                w.WriteStartObject();
                w.WriteNumber("buffer", 0);
                w.WriteNumber("byteOffset", v.Offset);
                w.WriteNumber("byteLength", v.Length);
                if (v.Target.HasValue) w.WriteNumber("target", v.Target.Value);
                w.WriteEndObject();
            }
            w.WriteEndArray();

            w.WriteStartArray("accessors");
            foreach (var a in _accessors)
            {
                w.WriteStartObject();
                w.WriteNumber("bufferView", a.View);
                w.WriteNumber("componentType", a.ComponentType);
                w.WriteNumber("count", a.Count);
                w.WriteString("type", a.Type);
                if (a.Min != null) { w.WriteStartArray("min"); foreach (var x in a.Min) w.WriteNumberValue(x); w.WriteEndArray(); }
                if (a.Max != null) { w.WriteStartArray("max"); foreach (var x in a.Max) w.WriteNumberValue(x); w.WriteEndArray(); }
                w.WriteEndObject();
            }
            w.WriteEndArray();
        }
    }
}
