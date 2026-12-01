"""Generate the athlete, humanoid armature and batting equipment for Unity."""
import json
import math
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
ASSETS = ROOT / "Assets" / "Players"
SOURCE = ROOT / "Tools" / "Blender" / "Source"
ASSETS.mkdir(parents=True, exist_ok=True)
SOURCE.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

# Metres, ground at Z=0, player faces -Y. The rest skeleton is a T-pose.
skeleton = {
    "Hips": (None, (0, 0, .94), (0, 0, 1.06)),
    "Spine": ("Hips", (0, 0, 1.06), (0, 0, 1.29)),
    "Chest": ("Spine", (0, 0, 1.29), (0, 0, 1.53)),
    "Neck": ("Chest", (0, 0, 1.53), (0, 0, 1.63)),
    "Head": ("Neck", (0, 0, 1.63), (0, 0, 1.84)),
}
for side, sign in (("Right", -1), ("Left", 1)):
    shoulder, elbow, wrist = [(sign * x, 0, 1.49) for x in (.205, .493, .744)]
    hip, knee, ankle = [(sign * x, y, z) for x, y, z in ((.096, 0, .94), (.103, -.023, .51), (.105, 0, .092))]
    skeleton[side + " Upper Arm"] = ("Chest", shoulder, elbow)
    skeleton[side + " Lower Arm"] = (side + " Upper Arm", elbow, wrist)
    skeleton[side + " Hand"] = (side + " Lower Arm", wrist, (sign * .849, 0, 1.49))
    skeleton[side + " Upper Leg"] = ("Hips", hip, knee)
    skeleton[side + " Lower Leg"] = (side + " Upper Leg", knee, ankle)
    skeleton[side + " Foot"] = (side + " Lower Leg", ankle, (sign * .105, -.17, .045))

armature = bpy.data.armatures.new("Cricket Humanoid")
rig = bpy.data.objects.new("Cricket Humanoid", armature)
bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
rig.select_set(True)
bpy.ops.object.mode_set(mode="EDIT")
for name, (parent, head, tail) in skeleton.items():
    bone = armature.edit_bones.new(name)
    bone.head, bone.tail = head, tail
    if parent:
        bone.parent = armature.edit_bones[parent]
bpy.ops.object.mode_set(mode="OBJECT")
rig.show_in_front = True

palette_colors = ((.052,.31,.41,1), (.075,.14,.23,1), (.57,.35,.25,1), (.83,.85,.77,1), (.71,.52,.24,1))
palette = bpy.data.images.new("Cricket kit preview", width=5, height=1)
palette.pixels = [channel for color in palette_colors for channel in color]
palette.pack()
material = bpy.data.materials.new("Cricket kit palette")
material.use_nodes = True
nodes = material.node_tree.nodes
sample = nodes.new("ShaderNodeTexImage")
sample.image, sample.interpolation = palette, "Closest"
material.node_tree.links.new(sample.outputs["Color"], nodes.get("Principled BSDF").inputs["Base Color"])


class Geometry:
    def __init__(self):
        self.vertices, self.faces, self.indices, self.weights = [], [], [], []

    def tube(self, start, end, sections, bone, shade, sides=10, cross=(1, 0, 0)):
        a, b = Vector(start), Vector(end)
        axis = (b-a).normalized()
        u = Vector(cross) - axis * Vector(cross).dot(axis)
        u.normalize()
        v = axis.cross(u)
        first = len(self.vertices)
        for t, radius, depth in sections:
            center = a.lerp(b, t)
            for i in range(sides):
                angle = 2 * math.pi * i / sides
                self.vertices.append(center + u * (math.cos(angle) * radius) + v * (math.sin(angle) * depth))
                self.weights.append(bone(t) if callable(bone) else {bone: 1})
        self.faces.append(tuple(first + i for i in reversed(range(sides))))
        for ring in range(len(sections) - 1):
            k = first + ring * sides
            for i in range(sides):
                j = (i + 1) % sides
                self.faces.append((k+i, k+j, k+j+sides, k+i+sides))
        last = first + (len(sections) - 1) * sides
        self.faces.append(tuple(last + i for i in range(sides)))
        self.indices.extend([shade] * (2 + (len(sections) - 1) * sides))

    def oval(self, center, radius, bone, shade, sides=10):
        x, y, z = center
        a, b, c = radius
        self.tube((x,y,z-c),(x,y,z+c),[(t,a*s,b*s) for t,s in
                  ((.02,.22),(.14,.69),(.33,.93),(.53,1),(.72,.92),(.90,.58),(.98,.20))],
                  bone,shade,sides)

    def build(self, name):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.vertices, [], self.faces)
        mesh.update()
        assert not mesh.validate(), name
        mesh.materials.append(material)
        uv = mesh.uv_layers.new(name="Palette")
        for face in mesh.polygons:
            face.use_smooth = len(face.vertices) == 4
            for loop in face.loop_indices:
                uv.data[loop].uv = ((self.indices[face.index] + .5) / 5, .5)
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(obj)
        obj.parent = rig
        modifier = obj.modifiers.new("Humanoid deformation", "ARMATURE")
        modifier.object = rig
        groups = {name: obj.vertex_groups.new(name=name) for name in skeleton}
        for index, weights in enumerate(self.weights):
            for joint, weight in weights.items():
                if weight > 0:
                    groups[joint].add([index], weight, "REPLACE")
        mesh.calc_loop_triangles()
        assert all(triangle.area > 1e-9 for triangle in mesh.loop_triangles), name
        return len(mesh.loop_triangles)


def blend(a, b, t):
    return {a: 1-t, b: t}


body, cap, gear = Geometry(), Geometry(), Geometry()
body.tube((0,0,.83),(0,0,1.55),[
    (0,.148,.092),(.14,.171,.116),(.29,.147,.103),(.45,.15,.105),(.64,.176,.118),
    (.82,.205,.129),(.94,.214,.102),(1,.133,.078)],
    lambda t: blend("Hips","Spine",t/.50) if t < .5 else blend("Spine","Chest",(t-.5)*2),0,14)
body.tube((0,0,.823),(0,0,1),[(0,.155,.098),(.38,.171,.113),(1,.16,.112)],"Hips",1,12)
body.tube((0,0,1.49),(0,0,1.65),[(0,.075,.062),(.55,.055,.051),(1,.064,.054)],"Neck",2)
body.tube((0,0,1.52),(0,0,1.569),[(0,.084,.071),(1,.076,.065)],"Chest",3)
body.tube((0,-.007,1.607),(0,.01,1.848),[(0,.049,.053),(.18,.070,.077),(.40,.088,.088),
          (.61,.091,.085),(.82,.079,.071),(1,.043,.048)],"Head",2,14)
body.oval((0,-.086,1.716),(.025,.024,.032),"Head",2,8)
body.oval((0,-.073,1.66),(.032,.011,.009),"Head",4,8)
for sign in (-1,1):
    body.oval((sign*.088,.005,1.712),(.015,.020,.032),"Head",2,8)
    body.oval((sign*.038,-.076,1.741),(.018,.012,.008),"Head",3,8)
    body.oval((sign*.038,-.085,1.741),(.008,.006,.007),"Head",1,8)

for side, sign in (("Right",-1),("Left",1)):
    upper, lower, hand = (side + " " + part for part in ("Upper Arm","Lower Arm","Hand"))
    thigh, shin, foot = (side + " " + part for part in ("Upper Leg","Lower Leg","Foot"))
    body.tube((sign*.176,0,1.49),(sign*.49,0,1.49),[(0,.072,.073),(.20,.091,.089),(.45,.077,.073),
              (.61,.070,.066),(.76,.062,.058),(1,.051,.052)],upper,0,10,(0,0,1))
    body.tube((sign*.40,0,1.49),(sign*.75,0,1.49),[(0,.063,.058),(.24,.054,.051),(.40,.056,.055),
              (.68,.047,.046),(.86,.036,.036),(1,.028,.029)],
              lambda t: blend(upper,lower,min(1,max(0,(t-.08)*4))),2,10,(0,0,1))
    body.tube((sign*.368,0,1.49),(sign*.398,0,1.49),[(0,.073,.069),(1,.070,.067)],upper,3,10,(0,0,1))
    body.oval((sign*.791,-.004,1.49),(.061,.032,.032),hand,2,8)
    body.oval((sign*.773,-.027,1.467),(.032,.016,.017),hand,2,8)
    body.tube((sign*.101,0,.966),(sign*.105,0,.097),[(0,.090,.10),(.16,.094,.096),(.31,.078,.077),
              (.48,.063,.065),(.57,.063,.054),(.68,.069,.063),(.82,.054,.051),(1,.041,.038)],
              lambda t: blend(thigh,shin,min(1,max(0,(t-.40)*7))),1,12)
    body.tube((sign*.105,0,.025),(sign*.105,0,.122),[(0,.064,.130),(.22,.072,.137),(.57,.066,.117),(1,.045,.059)],foot,3,10)
    # Lower leg front and wrist protection use the same bone weights as the kit.
    gear.tube((sign*.105,-.052,.142),(sign*.105,-.072,.554),[(0,.050,.026),(.16,.068,.030),
              (.61,.073,.030),(.84,.074,.034),(1,.056,.024)],shin,3,10)
    for offset in (-.031,0,.031):
        gear.oval((sign*.105+offset,-.076,.348),(.009,.018,.16),shin,3,6)
    gear.oval((sign*.796,-.007,1.49),(.068,.044,.043),hand,3,10)

cap.tube((0,.003,1.784),(0,.013,1.886),[(0,.094,.090),(.38,.096,.093),(.76,.074,.071),(1,.035,.035)],"Head",1,14)
cap.oval((0,-.094,1.802),(.087,.072,.012),"Head",1,12)
gear.tube((0,0,1.758),(0,.014,1.906),[(0,.114,.107),(.36,.119,.117),(.69,.098,.103),(1,.024,.043)],"Head",1,14)
gear.oval((0,-.092,1.803),(.108,.066,.015),"Head",1,12)
for z in (1.696,1.733,1.765):
    points = [(x,y,z) for x,y in ((-.104,-.02),(-.085,-.10),(-.047,-.124),(.047,-.124),(.085,-.10),(.104,-.02))]
    for a,b in zip(points,points[1:]):
        gear.tube(a,b,[(0,.0042,.0042),(1,.0042,.0042)],"Head",3,5,(0,0,1))
for sign in (-1,1):
    gear.tube((sign*.058,-.118,1.688),(sign*.058,-.118,1.784),[(0,.004,.004),(1,.004,.004)],"Head",3,6)

# Held in the right hand. Align along the outstretched hand in the T-pose.
gear.tube((-.749,-.028,1.466),(-1.00,-.028,1.466),[(0,.013,.013),(1,.013,.013)],"Right Hand",1,8,(0,0,1))
gear.tube((-.962,-.028,1.466),(-1.547,-.028,1.466),[(0,.026,.012),(.16,.055,.017),(.84,.054,.015),(1,.049,.012)],
          "Right Hand",4,8,(0,0,1))

body_tris, cap_tris, gear_tris = body.build("Athlete"), cap.build("Fielder Cap"), gear.build("Batting Gear")
budget = {"body_triangles": body_tris, "fielder_triangles": body_tris+cap_tris,
          "batter_triangles": body_tris+gear_tris, "maximum_player_triangles": max(body_tris+cap_tris, body_tris+gear_tris)}
assert budget["maximum_player_triangles"] <= 6000, budget
SOURCE.joinpath("player-budget.json").write_text(json.dumps(budget, indent=2) + "\n", encoding="utf-8")
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE / "CricketPlayer.blend"), compress=True)
bpy.ops.export_scene.fbx(filepath=str(ASSETS / "CricketPlayer.fbx"), axis_forward="-Z", axis_up="Y",
                         add_leaf_bones=False, use_armature_deform_only=True, bake_anim=False,
                         object_types={"ARMATURE", "MESH"}, path_mode="STRIP")
print("RGC_PLAYER_GEOMETRY " + json.dumps(budget))
