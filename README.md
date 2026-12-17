# VoxCrit

Procedural voxel characters → game-ready, animated, engine-agnostic GLB files.

> **Status: experiment (v0.2, art pass 1).** One species (human), two animations (idle, walk), one item (sword),
> three outfits. The goal of this stage is to prove the pipeline and the look before building wider.

![20 random characters](docs/images/random_sheet.png)

```bash
voxcrit random --count 20 --seed 42 -o npcs/
```

## What it does

- **Bodies are sculpted, not stacked.** The body is built from smooth shapes (capsules, ellipsoids, rounded boxes)
  and converted to voxels, so sliders for shoulders, chest, waist, hips, belly, muscle and bust give genuinely different silhouettes:

  ![Body types](docs/images/body_types.png)

- **Clothes are layers with volume**: shirt, trousers, open jacket, boots with cuffs, belt with buckle, pouches, fingerless gloves.
  Thickness is set in metres, so a jacket is as thick as a jacket at every resolution.
- **Hand-painted look**: every material has an 8-step colour ramp; voxels get darker in crevices and under overhangs,
  lighter on edges, plus a per-material wear pattern (blotchy cloth, streaky hair, clean skin).
- **Generates characters from a JSON spec.** Any field you leave out is filled in from the seed, deterministically.
  The same spec always gives the same character, and pinning one field (say, hair colour) never changes the others.
- **Style is a resolution knob.** The same character from chunky (8 voxels tall) to detailed (64); 40 is the default:

  ![Resolutions 8, 16, 24, 40, 64](docs/images/brom_resolutions.png)

- **Animations are generated from the body's proportions.** A short-legged character gets a shorter stride,
  not a stretched copy of someone else's walk. The walk clip stores the ground speed at which the feet don't slide.

  ![Walk cycle](docs/images/brom_walk.png)

- **Attachment slots** for weapons, items and accessories, exported as empty nodes, item meshes, or both.
- **Exports a single `.glb`** with skeleton, rigid skinning, animations, slots and one palette material.
  Every file passes the official Khronos glTF validator with zero errors and zero warnings, and imports into Blender (checked in CI).

## Quick start

Requires the .NET 8 SDK.

```bash
dotnet build
dotnet src/VoxCrit.Cli/bin/Debug/net8.0/voxcrit.dll generate samples/brom.json -o brom.glb --preview brom.png
```

## CLI

```
voxcrit generate <spec.json|-> [-o out.glb] [--preview out.png] [--resolved out.json] [--json]
voxcrit random   [--count N] [--seed S] [--resolution R] [-o dir] [--no-preview] [--json]
voxcrit preview  <spec.json|-> [-o out.png] [--views front,threequarter,side] [--anim walk] [--frames 6] [--size 256]
voxcrit validate <spec.json|->
voxcrit schema   [-o character.schema.json]
```

- `-` reads the spec from stdin; `--seed` and `--resolution` override the spec.
- `random` writes each character's **fully resolved spec** next to its GLB: find one you like in `sheet.png`, edit its JSON, run `generate`.
- `preview` renders PNGs on the CPU (no GPU, no engine) from the exact exported data, including animation frames.
- Exit codes: `0` ok, `1` invalid spec (every problem is listed), `2` usage error.

### For AI agents

The CLI is built so an agent can work in a loop: write a spec (the JSON Schema is in
[`schema/character.schema.json`](schema/character.schema.json), or `voxcrit schema`), `generate --json`
for a machine-readable summary, `preview` to look at the result, adjust, repeat.

## The spec

```jsonc
{
  "name": "Brom",
  "seed": 7,
  "resolution": 40,                       // 8-64 voxels tall: the style knob
  "body":  { "height": 1.75, "build": 0.8, "headSize": 0.45,
             "shoulders": 0.8, "chest": 0.7, "waist": 0.7, "hips": 0.4, "belly": 0.45, "muscle": 0.5, "bust": 0 },
  "parts": { "head": "box", "hair": "short", "beard": "full", "nose": "big", "outfit": "adventurer" },
  "palette": { "skin": "#e0ac69", "hair": "#a8501f", "shirt": "#cfc6b0", "jacket": "#5b6b3a" },
  "animations": ["idle", "walk"],
  "equipment": {
    "hand_r": { "item": "sword", "export": "node+mesh" },
    "back":   { "export": "node" }
  },
  "slots": {                              // optional: your own attachment points
    "tail": { "bone": "Hips", "offset": [0, 0, -0.15], "rotation": [120, 0, 0] }
  }
}
```

| Field | Values |
|---|---|
| `parts.head` | `box`, `round`, `long` |
| `body.*` sliders | `build`, `headSize`, `shoulders`, `chest`, `waist`, `hips`, `belly`, `muscle`, `bust`: all 0–1 |
| `parts.hair` | `bald`, `short`, `messy`, `long`, `ponytail`, `bun`, `mohawk` |
| `parts.beard` | `none`, `stubble`, `short`, `full`, `mustache` |
| `parts.nose` | `small`, `button`, `big` |
| `parts.outfit` | `base` (underwear), `casual`, `adventurer` |
| `parts.sleeves` | `short`, `long` (casual outfit) |
| `animations` | `idle`, `walk` |
| items | `sword` |

## Export format

Conventions: **Y up, facing +Z, 1 unit = 1 metre, feet at the origin.** The character's left is +X.

```
<Name>                 armature root
└─ Hips
   ├─ Spine ─ Chest ─ Neck ─ Head ─ Slot_head_top
   │          ├─ Slot_back
   │          ├─ LeftUpperArm ─ LeftLowerArm ─ LeftHand ─ Slot_hand_l
   │          └─ RightUpperArm ─ RightLowerArm ─ RightHand ─ Slot_hand_r ─ Item_sword@hand_r
   ├─ Slot_hip_l, Slot_hip_r
   └─ LeftUpperLeg … RightFoot
Body                   skinned mesh (a scene root, as glTF requires)
```

- **Bone names match Unity's `HumanBodyBones`**, so Unity's humanoid avatar can map them automatically.
- **Rest pose is an A-pose** (arms 34° from vertical); the animations lower the arms.
- **Rigid skinning**: every vertex follows exactly one bone (weight 1). Joints are rounded (ball-shaped), which hides gaps when limbs bend.
- **One material**: a 16×16 palette texture with NEAREST sampling, so colours stay crisp.
- **Greedy meshing**: faces of the same colour are merged. With the painted shading, a 40-voxel character is about
  4–8k triangles and ~0.9 MB per GLB (a "flat colours" option for low-poly/mobile is planned).
- **Clips**: `idle` and `walk`, looping and in place. `animations[].extras.speed` is the walk's ground speed in m/s.
- The resolved spec is embedded in `scenes[0].extras.voxcrit.spec`, so every file carries its own recipe.

### Slots and export modes

Default slots: `hand_r`, `hand_l`, `back`, `hip_l`, `hip_r`, `head_top`. Add your own under `slots`.
Every slot is exported as an empty node unless its equipment says otherwise:

| `export` | Result |
|---|---|
| `node` | Empty `Slot_<name>` node only: attach items in your engine. |
| `mesh` | Item mesh at the slot's position, no slot node. |
| `node+mesh` (default) | Slot node with the item mesh under it: ships equipped, still easy to swap. |
| `merged` | Item welded into the body mesh: one draw call, not removable. |

## Engine support

| Target | Status |
|---|---|
| Khronos glTF validator | ✅ 0 errors, 0 warnings (CI) |
| Blender | ✅ import checked in CI: armature, 17 bones, skinned body, actions, slots |
| Godot 4, Unity (glTFast), Unreal (Interchange), three.js | ⚠️ standard glTF, expected to work, **not yet tested** |

Known gaps: the rest pose is an A-pose, not a T-pose (Unity's avatar setup can enforce a T-pose);
Unreal does not turn imported slot nodes into skeleton sockets automatically; seeds from v0.1 produce different characters in v0.2.

## Architecture

```
src/VoxCrit.Core   netstandard2.1, MIT. The whole generator. Pipeline:
                   Anatomy (smooth shapes) → Voxelizer (+ Wardrobe layers: clothes, hair, beards)
                   → Details (face, buckle, pouches) → Shading → GreedyMesher → skeleton, slots, animation
                   → GlbExporter / PreviewRenderer. Runs in Unity and Godot (.NET) too.
src/VoxCrit.Cli    net8.0, MIT. Thin command line over Core.
tests/             xUnit: determinism, validation, GLB structure, export modes, walk keeps feet on the ground.
tools/             glTF validator and Blender import scripts used by CI.
```

The only dependency of Core is `System.Text.Json`. GLB and PNG writing are built in.

## Roadmap

- **Experiment go/no-go:** 20 random characters you'd actually use; imports cleanly in Blender and Godot; looks like the same character at every resolution.
- **Art pass 2:** hats and hoods with hiding rules, more garments (coats, aprons, overalls, scarves), finger detail, expressions, flat-colour mode.
- **v1:** more races (dwarf, elf, orc, goblin), idle/walk/run/jump/attack/hit/death, `.vox` export, Avalonia app.
- **v2:** quadrupeds, armour system, sprite sheets, LODs, MCP server, part editor.

## License

VoxCrit.Core and VoxCrit.Cli are MIT licensed. Characters you generate are yours.
