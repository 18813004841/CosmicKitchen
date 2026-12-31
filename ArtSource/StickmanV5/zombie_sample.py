"""Sample Quaternius Universal Animation Library 2 Standard (CC0), non-root-motion GLB.
Run from project root with Blender --background --factory-startup -P this_file.
"""
from pathlib import Path
import bpy

scene = bpy.context.scene
scene.render.fps = 30
bpy.ops.import_scene.gltf(filepath=str(Path("Logs/UAL2_Standard.glb").resolve()))
rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
joints = ["pelvis", "neck_01", "Head"]
for suffix in ("_l", "_r"):
    joints.extend(name + suffix for name in
                  ("thigh", "calf", "foot", "ball", "upperarm", "lowerarm", "hand"))
for name, target in [("Zombie_Idle_Loop", "ZombieIdle"),
                     ("Zombie_Walk_Fwd_Loop", "ZombieWalk"),
                     ("Zombie_Scratch", "ZombieScratch")]:
    action = bpy.data.actions[name]
    rig.animation_data.action = action
    with Path("Logs", target + ".txt").open("w") as output:
        for frame in range(int(action.frame_range.y) + 1):
            scene.frame_set(frame)
            points = [rig.matrix_world @ rig.pose.bones[k].head for k in joints]
            print(*(round(c, 6) for p in points for c in (p.x, p.z, -p.y)), file=output)
