using System.Text;
using System.Text.Json;

namespace VoxCrit.Tests;

/// <summary>Reads the JSON chunk of a GLB for structural assertions.</summary>
public static class GlbReader
{
    public static JsonDocument Json(byte[] glb)
    {
        Assert.Equal(0x46546C67u, BitConverter.ToUInt32(glb, 0)); // "glTF"
        Assert.Equal(2u, BitConverter.ToUInt32(glb, 4));
        Assert.Equal((uint)glb.Length, BitConverter.ToUInt32(glb, 8));
        int jsonLen = (int)BitConverter.ToUInt32(glb, 12);
        Assert.Equal(0x4E4F534Au, BitConverter.ToUInt32(glb, 16)); // "JSON"
        Assert.Equal(0, jsonLen % 4);
        int binHeader = 20 + jsonLen;
        Assert.Equal(0x004E4942u, BitConverter.ToUInt32(glb, binHeader + 4)); // "BIN\0"
        return JsonDocument.Parse(Encoding.UTF8.GetString(glb, 20, jsonLen));
    }

    public static List<string> NodeNames(JsonDocument doc) =>
        doc.RootElement.GetProperty("nodes").EnumerateArray().Select(n => n.GetProperty("name").GetString()!).ToList();
}
