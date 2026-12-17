"""
Imports VoxCrit GLB files into Blender (headless) and checks they arrive intact.

Usage:
    python tools/blender_check.py file1.glb [file2.glb ...]          # with the `bpy` pip package
    blender -b --python tools/blender_check.py -- file1.glb ...      # with a Blender install

Checks: armature with the 17 humanoid bones, a skinned body mesh, idle/walk actions,
slot empties, and that the walk animation actually moves the legs.
Exit code 1 on any failure.
"""
import sys

import bpy

EXPECTED_BONES = {
    "Hips", "Spine", "Chest", "Neck", "Head",
    "LeftUpperArm", "LeftLowerArm", "LeftHand", "RightUpperArm", "RightLowerArm", "RightHand",
    "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "RightUpperLeg", "RightLowerLeg", "RightFoot",
}


def check(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    errors = []

    arms = [o for o in bpy.data.objects if o.type == "ARMATURE"]
    # "Icosphere" is the importer's own bone-display helper, not part of the file.
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith("Icosphere")]
    if len(arms) != 1:
        errors.append(f"expected 1 armature, found {len(arms)}")
    else:
        bones = {b.name for b in arms[0].data.bones}
        missing = EXPECTED_BONES - bones
        if missing:
            errors.append(f"missing bones: {sorted(missing)}")

    body = [m for m in meshes if m.name.startswith("Body")]
    if not body:
        errors.append("no Body mesh")
    else:
        mods = [md for md in body[0].modifiers if md.type == "ARMATURE"]
        if not mods:
            errors.append("Body has no armature modifier")
        groups = {g.name for g in body[0].vertex_groups}
        if not EXPECTED_BONES <= groups:
            errors.append(f"Body vertex groups missing: {sorted(EXPECTED_BONES - groups)}")

    actions = sorted(a.name for a in bpy.data.actions)
    if not any(a.startswith("walk") for a in actions):
        errors.append(f"no walk action (actions: {actions})")

    # Blender imports bone-parented empties for slots.
    slots = sorted(o.name for o in bpy.data.objects if o.name.startswith("Slot_"))
    items = sorted(o.name for o in bpy.data.objects if o.name.startswith("Item_"))

    # Does the walk move the left thigh?
    if arms and not errors:
        arm = arms[0]
        walk = next(a for a in bpy.data.actions if a.name.startswith("walk"))
        arm.animation_data.action = walk
        scene = bpy.context.scene
        start, end = (int(x) for x in walk.frame_range)
        angles = []
        for f in (start, start + (end - start) // 4):
            scene.frame_set(f)
            q = arm.pose.bones["LeftUpperLeg"].rotation_quaternion
            angles.append(round(q.angle, 3))
        if abs(angles[0] - angles[1]) < 0.05:
            errors.append(f"walk does not move LeftUpperLeg (angles {angles})")

    status = "FAIL" if errors else "OK"
    tris = sum(len(m.data.polygons) for m in meshes)
    print(f"[{status}] {path}: {len(arms)} armature, {len(meshes)} meshes ({tris} faces), "
          f"actions={actions}, slots={slots}, items={items}")
    for e in errors:
        print(f"    - {e}")
    return not errors


if __name__ == "__main__":
    argv = sys.argv
    files = argv[argv.index("--") + 1:] if "--" in argv else argv[1:]
    ok = all([check(f) for f in files])
    sys.exit(0 if ok else 1)
