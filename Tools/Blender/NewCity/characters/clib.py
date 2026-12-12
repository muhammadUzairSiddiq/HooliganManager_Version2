"""Shared helpers for WP6 (characters, horse, vegetation). Blender 5.3, headless.

Sources are CC0 Quaternius packs in D:/HooliganAssets/raw/quaternius (see Asset_Sources.md).
Colour is vertex colour `Col` (sRGB RGB = tint, A = AO) on one material slot, as in WP4/WP5.
"""
import math
import os
import uuid

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", "..", ".."))
RAW = "D:/HooliganAssets/raw/quaternius"
UBC = RAW + "/universal-base-characters/x/Universal Base Characters[Standard]"
BODY = {"M": UBC + "/Base Characters/Godot - UE/Superhero_Male_FullBody.gltf",
        "F": UBC + "/Base Characters/Godot - UE/Superhero_Female_FullBody.gltf"}
HAIR_DIR = UBC + "/Hairstyles/Rigged to Head Bone/glTF (Godot -Unreal)"
UAL1 = RAW + "/universal-animation-library/x/Universal Animation Library[Standard]/Unreal-Godot/UAL1_Standard.glb"
UAL2 = RAW + "/universal-animation-library-2/x/Universal Animation Library 2[Standard]/Unreal-Godot/UAL2_Standard.glb"
HORSE = RAW + "/farm-animals-animated/x/FBX/Horse.fbx"
SNM = RAW + "/stylized-nature-megakit/x/glTF"

CHAR_OUT = os.path.join(ROOT, "Assets", "NewCity", "Art", "Characters")
NATURE_OUT = os.path.join(ROOT, "Assets", "NewCity", "Art", "Models", "Nature")
ART = os.path.join(ROOT, "Artifacts", "NewCity", "Art", "characters")
MAT_CHAR = "M_Character"
MAT_CHAR_META = os.path.join(CHAR_OUT, "Materials", "M_Character.mat.meta")


def reset(fps=30):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.render.fps = fps
    bpy.context.scene.render.fps_base = 1.0


def imported(fn):
    before = set(bpy.data.objects)
    fn()
    return [o for o in bpy.data.objects if o not in before]


def import_gltf(path):
    return imported(lambda: bpy.ops.import_scene.gltf(filepath=path))


def import_fbx(path):
    return imported(lambda: bpy.ops.import_scene.fbx(filepath=path))


def override(obj):
    return bpy.context.temp_override(object=obj, active_object=obj, selected_objects=[obj],
                                     selected_editable_objects=[obj])


def get_mat(name):
    m = bpy.data.materials.get(name)
    if m is None:
        m = bpy.data.materials.new(name)
    return m


def single_material(obj, name):
    obj.data.materials.clear()
    obj.data.materials.append(get_mat(name))
    for p in obj.data.polygons:
        p.material_index = 0


def clean_mesh(obj, keep_uv=True):
    """Drops shape keys, custom normals, extra UV maps and colour layers; smooth shading."""
    me = obj.data
    if me.shape_keys:
        obj.shape_key_clear()
    if me.has_custom_normals:
        with override(obj):
            bpy.ops.mesh.customdata_custom_splitnormals_clear()
    while len(me.uv_layers) > (1 if keep_uv else 0):
        me.uv_layers.remove(me.uv_layers[-1])
    while me.color_attributes:
        me.color_attributes.remove(me.color_attributes[0])
    for p in me.polygons:
        p.use_smooth = True


def copy_obj(obj, name):
    o = obj.copy()
    o.data = obj.data.copy()
    o.name = name
    o.data.name = name
    bpy.context.scene.collection.objects.link(o)
    return o


def cut_planes(obj, planes):
    """Bisects obj by (point, normal) planes and returns the vertex indices lying on the cuts."""
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    for co, no in planes:
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    on = []
    for v in bm.verts:
        if any(abs((v.co - Vector(co)).dot(Vector(no))) < 1e-4 for co, no in planes):
            on.append(v.index)
    bm.to_mesh(obj.data)
    bm.free()
    return on


def decimate(obj, ratio, keep=None):
    """Collapse decimation. keep: vertex indices to protect (region borders)."""
    if ratio >= 0.999:
        return obj
    mod = obj.modifiers.new("dec", "DECIMATE")
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    if keep:
        vg = obj.vertex_groups.new(name="_keep")
        vg.add(keep, 1.0, "REPLACE")
        mod.vertex_group = vg.name
        mod.invert_vertex_group = True
        mod.vertex_group_factor = 1.0
    with override(obj):
        bpy.ops.object.modifier_move_to_index(modifier=mod.name, index=0)
        bpy.ops.object.modifier_apply(modifier=mod.name)
    vg = obj.vertex_groups.get("_keep")
    if vg:
        obj.vertex_groups.remove(vg)
    return obj


def tri_count(obj):
    return sum(len(p.vertices) - 2 for p in obj.data.polygons)


def paint_faces(obj, colour_of_face, ao_of_face=None):
    """colour_of_face(poly) -> (r, g, b) 0-255 sRGB. Writes corner colours `Col` (flat per face)."""
    me = obj.data
    col = me.color_attributes.get("Col") or me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    for p in me.polygons:
        r, g, b = colour_of_face(p)
        a = ao_of_face(p) if ao_of_face else 1.0
        c = (r / 255.0, g / 255.0, b / 255.0, a)
        for li in p.loop_indices:
            col.data[li].color_srgb = c
    me.color_attributes.active_color = col
    return col


def bind_rigid(obj, arm, bone):
    """Skins every vertex of obj to one bone of arm (weight 1) and adds the armature modifier."""
    obj.vertex_groups.clear()
    vg = obj.vertex_groups.new(name=bone)
    vg.add(list(range(len(obj.data.vertices))), 1.0, "REPLACE")
    bind_modifier(obj, arm)


def bind_modifier(obj, arm):
    for m in list(obj.modifiers):
        if m.type == "ARMATURE":
            obj.modifiers.remove(m)
    mod = obj.modifiers.new("Armature", "ARMATURE")
    mod.object = arm
    obj.parent = arm
    obj.matrix_parent_inverse = arm.matrix_world.inverted()


def mesh_from_bmesh(bm, name):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(o)
    return o


def join(objs, name):
    objs = [o for o in objs if o is not None]
    main = objs[0]
    with bpy.context.temp_override(object=main, active_object=main, selected_objects=objs,
                                   selected_editable_objects=objs):
        bpy.ops.object.join()
    main.name = name
    main.data.name = name
    return main


def strip_leaf_bones(arm, meshes=()):
    """Deletes *_leaf end bones (no deform use; 65 -> 53 bones for GPU skinning), merging any weights
    into the parent bone's group."""
    leaves = [b.name for b in arm.data.bones if "leaf" in b.name]
    parent = {n: arm.data.bones[n].parent.name for n in leaves}
    for m in meshes:
        for n in leaves:
            g = m.vertex_groups.get(n)
            if not g:
                continue
            pg = m.vertex_groups.get(parent[n]) or m.vertex_groups.new(name=parent[n])
            for v in m.data.vertices:
                for e in v.groups:
                    if e.group == g.index and e.weight > 0:
                        pg.add([v.index], e.weight, "ADD")
            m.vertex_groups.remove(g)
    for act in bpy.data.actions:
        for layer in act.layers:
            for strip in layer.strips:
                for cb in strip.channelbags:
                    for fc in [fc for fc in cb.fcurves if any(f'"{n}"' in fc.data_path for n in leaves)]:
                        cb.fcurves.remove(fc)
    vl = bpy.context.view_layer
    for o in [o for o in bpy.data.objects if o.name in vl.objects]:
        o.select_set(False)
    arm.hide_set(False)
    arm.select_set(True)
    vl.objects.active = arm
    bpy.ops.object.mode_set(mode="EDIT")
    for n in leaves:
        eb = arm.data.edit_bones.get(n)
        if eb:
            arm.data.edit_bones.remove(eb)
    bpy.ops.object.mode_set(mode="OBJECT")
    return len(arm.data.bones)


def limit_weights(obj, limit=4):
    if not obj.vertex_groups:
        return
    with override(obj):
        bpy.ops.object.vertex_group_limit_total(group_select_mode="ALL", limit=limit)
        bpy.ops.object.vertex_group_normalize_all(group_select_mode="ALL", lock_active=False)


def export_fbx(objs, path, anim=False, scale=1.0, actions_all=False):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    for o in bpy.context.scene.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, object_types={"ARMATURE", "MESH", "EMPTY"},
        global_scale=scale, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z", axis_up="Y", bake_space_transform=False,
        mesh_smooth_type="FACE", use_mesh_modifiers=False, colors_type="SRGB",
        add_leaf_bones=False, primary_bone_axis="Y", secondary_bone_axis="X",
        use_armature_deform_only=False, armature_nodetype="NULL",
        bake_anim=anim, bake_anim_use_all_bones=True, bake_anim_use_nla_strips=False,
        bake_anim_use_all_actions=actions_all, bake_anim_force_startend_keying=True,
        bake_anim_step=1.0, bake_anim_simplify_factor=0.0, path_mode="STRIP")
    print("EXPORTED", path, flush=True)


def new_guid():
    return uuid.uuid4().hex


def mat_guid():
    with open(MAT_CHAR_META, encoding="utf-8") as f:
        for line in f:
            if line.startswith("guid:"):
                return line.split()[1]
    raise RuntimeError("no M_Character meta")


def write_model_meta(fbx_path, animation_type, clips=None):
    """Writes the ModelImporter .meta. An existing meta keeps its guid (references survive) and gets
    our importer settings again. animation_type: 2 = Generic, 3 = Humanoid.
    clips: [(name, take, first, last, loop)]."""
    meta = fbx_path + ".meta"
    guid = new_guid()
    if os.path.exists(meta):
        with open(meta, encoding="utf-8") as fh:
            for line in fh:
                if line.startswith("guid:"):
                    guid = line.split()[1]
                    break
    clip_yaml = ""
    for name, take, first, last, loop in clips or []:
        clip_yaml += (
            "    - serializedVersion: 16\n"
            f"      name: {name}\n      takeName: {take}\n      internalID: 0\n"
            f"      firstFrame: {first}\n      lastFrame: {last}\n      wrapMode: 0\n"
            "      orientationOffsetY: 0\n      level: 0\n      cycleOffset: 0\n      loop: 0\n"
            f"      hasAdditiveReferencePose: 0\n      loopTime: {1 if loop else 0}\n      loopBlend: 0\n"
            "      loopBlendOrientation: 1\n      loopBlendPositionY: 1\n      loopBlendPositionXZ: 0\n"
            "      keepOriginalOrientation: 0\n      keepOriginalPositionY: 1\n      keepOriginalPositionXZ: 0\n"
            "      heightFromFeet: 0\n      mirror: 0\n"
            "      curves: []\n      events: []\n      transformMask: []\n      maskType: 3\n      maskSource: {instanceID: 0}\n"
            "      additiveReferencePoseFrame: 0\n")
    text = f"""fileFormatVersion: 2
guid: {guid}
ModelImporter:
  serializedVersion: 22200
  internalIDToNameTable: []
  externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: {MAT_CHAR}
    second: {{fileID: 2100000, guid: {mat_guid()}, type: 2}}
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
    bakeSimulation: 0
    resampleCurves: 1
    optimizeGameObjects: 0
    removeConstantScaleCurves: 0
    motionNodeName:
    animationImportErrors:
    animationImportWarnings:
    animationRetargetingWarnings:
    animationDoRetargetingWarnings: 0
    importAnimatedCustomProperties: 0
    importConstraints: 0
    animationCompression: 3
    animationRotationError: 0.5
    animationPositionError: 0.5
    animationScaleError: 0.5
    animationWrapMode: 0
    extraExposedTransformPaths: []
    extraUserProperties: []
    clipAnimations:{(" []" if not clip_yaml else chr(10) + clip_yaml.rstrip(chr(10)))}
    isReadable: 0
  meshes:
    lODScreenPercentages: []
    globalScale: 1
    meshCompression: 0
    addColliders: 0
    useSRGBMaterialColor: 1
    sortHierarchyByName: 1
    importVisibility: 0
    importBlendShapes: 0
    importCameras: 0
    importLights: 0
    nodeNameCollisionStrategy: 1
    fileIdsGeneration: 2
    swapUVChannels: 0
    generateSecondaryUV: 0
    useFileUnits: 1
    keepQuads: 0
    weldVertices: 1
    bakeAxisConversion: 1
    preserveHierarchy: 0
    skinWeightsMode: 0
    maxBonesPerVertex: 4
    minBoneWeight: 0.001
    optimizeBones: 1
    meshOptimizationFlags: -1
    indexFormat: 0
    useFileScale: 1
    strictVertexDataChecks: 0
  tangentSpace:
    normalSmoothAngle: 60
    normalImportMode: 0
    tangentImportMode: 3
    normalCalculationMode: 4
    legacyComputeAllNormalsFromSmoothingGroupsWhenMeshHasBlendShape: 0
    blendShapeNormalImportMode: 1
    normalSmoothingSource: 0
  referencedClips: []
  importAnimation: 1
  humanDescription:
    serializedVersion: 3
    human: []
    skeleton: []
    armTwist: 0.5
    foreArmTwist: 0.5
    upperLegTwist: 0.5
    legTwist: 0.5
    armStretch: 0.05
    legStretch: 0.05
    feetSpacing: 0
    globalScale: 1
    rootMotionBoneName:
    hasTranslationDoF: 0
    hasExtraRoot: 0
    skeletonHasParents: 1
  lastHumanDescriptionAvatarSource: {{instanceID: 0}}
  autoGenerateAvatarMappingIfUnspecified: 1
  animationType: {animation_type}
  humanoidOversampling: 1
  avatarSetup: 1
  addHumanoidExtraRootOnlyWhenUsingAvatar: 1
  importBlendShapeDeformPercent: 0
  remapMaterialsIfMaterialImportModeChanged: 1
  additionalBone: 0
  userData:
  assetBundleName:
  assetBundleVariant:
"""
    with open(meta, "w", encoding="utf-8", newline="\n") as f:
        f.write(text)
    return True


def log_line(path, text):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "a", encoding="utf-8") as f:
        f.write(text + "\n")
    print(text, flush=True)


# ---------------------------------------------------------------- bmesh primitives (rest pose, metres)

def bm_box(bm, c, size, rot=None):
    m = Matrix.Translation(Vector(c))
    if rot is not None:
        m = m @ rot.to_4x4()
    m = m @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    bmesh.ops.create_cube(bm, size=1.0, matrix=m)


def bm_cyl(bm, c, r, depth, segs=10, r2=None, rot=None, cap=True):
    m = Matrix.Translation(Vector(c))
    if rot is not None:
        m = m @ rot.to_4x4()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r,
                          radius2=r if r2 is None else r2, depth=depth, matrix=m)


def bm_sphere(bm, c, r, segs=10, rings=6, scale=(1, 1, 1)):
    m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r, matrix=m)


def bm_ico(bm, c, r, sub=1, scale=(1, 1, 1)):
    m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((scale[0], scale[1], scale[2], 1.0))
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r, matrix=m)


def rot_x(deg):
    return Matrix.Rotation(math.radians(deg), 3, "X")


def rot_y(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Y")


def rot_z(deg):
    return Matrix.Rotation(math.radians(deg), 3, "Z")
