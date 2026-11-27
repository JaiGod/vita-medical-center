# JaKing Studios logo, version 2: "a kingdom of innovation". Builds everything from an empty file and saves a NEW .blend; it never opens another file.
# usage: blender -b --factory-startup --python make_logo_v2.py -- test|full  <outdir>  [frames...]
import bpy, bmesh, math, os, sys, random, time
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else ["test"]
MODE = argv[0]; OUT = argv[1] if len(argv) > 1 else os.path.dirname(os.path.abspath(__file__))
FPS = 30; END = 240
rnd = random.Random(11)
R90 = math.radians(90)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene; sc.name = "JaKingStudios_Logo_v2"; sc.render.fps = FPS; sc.frame_start = 1; sc.frame_end = END
col = sc.collection
def link(o): col.objects.link(o); return o
def empty(name, loc=(0, 0, 0), parent=None):
    o = link(bpy.data.objects.new(name, None)); o.location = loc; o.parent = parent; return o
def key(o, path, frame, value):
    setattr(o, path, value); o.keyframe_insert(path, frame=frame)
def key_socket(sock, fv):
    for f, v in fv: sock.default_value = v; sock.keyframe_insert("default_value", frame=f)
def fcurves(o):
    ad = o.animation_data
    if not ad or not ad.action: return []
    try: return list(ad.action.fcurves)
    except Exception: pass
    out = []
    try:
        for layer in ad.action.layers:
            for strip in layer.strips:
                for bag in strip.channelbags: out.extend(bag.fcurves)
    except Exception: pass
    return out
def ease(o, linear=False):
    for fc in fcurves(o):
        for kp in fc.keyframe_points:
            if linear: kp.interpolation = 'LINEAR'
            else: kp.interpolation = 'BEZIER'; kp.handle_left_type = 'AUTO_CLAMPED'; kp.handle_right_type = 'AUTO_CLAMPED'
def appear(o, f0, grow=6, final=None):
    """hidden until f0, then scales up from nothing over a few frames"""
    s = Vector(final if final else o.scale)
    key(o, "hide_render", 1, True); key(o, "hide_render", f0 - 1, True); key(o, "hide_render", f0, False)
    key(o, "scale", f0, (0.001, 0.001, 0.001)); key(o, "scale", f0 + grow, tuple(s * 1.12)); key(o, "scale", f0 + grow + 3, tuple(s)); ease(o)
def mesh_obj(name, build, mat=None, smooth=False, parent=None, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name); bm = bmesh.new(); build(bm); bm.to_mesh(me); bm.free()
    if smooth:
        for p in me.polygons: p.use_smooth = True
    o = link(bpy.data.objects.new(name, me)); o.location = loc; o.parent = parent
    if mat: me.materials.append(mat)
    return o

# ------------------------------------------------------------------ materials
def principled(name):
    m = bpy.data.materials.new(name); m.use_nodes = True; return m, m.node_tree, m.node_tree.nodes.get("Principled BSDF")
def setin(b, n, v):
    if n in b.inputs: b.inputs[n].default_value = v
pulse = empty("PulseEmpty", (0, 0, -6))
def add_pulse(nt, b, gain_name="PulseGain"):
    # a band of blue light that travels up the emblem, following an animated empty
    tc = nt.nodes.new("ShaderNodeTexCoord"); tc.object = pulse; sep = nt.nodes.new("ShaderNodeSeparateXYZ"); ab = nt.nodes.new("ShaderNodeMath"); ab.operation = 'ABSOLUTE'
    band = nt.nodes.new("ShaderNodeMapRange"); band.inputs["From Min"].default_value = 0.0; band.inputs["From Max"].default_value = 0.5; band.inputs["To Min"].default_value = 1.0; band.inputs["To Max"].default_value = 0.0
    pw = nt.nodes.new("ShaderNodeMath"); pw.operation = 'POWER'; pw.inputs[1].default_value = 2.0
    mul = nt.nodes.new("ShaderNodeMath"); mul.operation = 'MULTIPLY'; mul.inputs[1].default_value = 0.0; mul.name = gain_name
    nt.links.new(tc.outputs["Object"], sep.inputs[0]); nt.links.new(sep.outputs["Z"], ab.inputs[0]); nt.links.new(ab.outputs[0], band.inputs["Value"]); nt.links.new(band.outputs["Result"], pw.inputs[0]); nt.links.new(pw.outputs[0], mul.inputs[0])
    nt.links.new(mul.outputs[0], b.inputs["Emission Strength"]); setin(b, "Emission Color", (0.1, 0.45, 1.0, 1))
PULSED = []
def metal(name, base, rough=0.28, engrave=0.0, do_pulse=True):
    m, nt, b = principled(name); setin(b, "Base Color", (*base, 1)); setin(b, "Metallic", 1.0); setin(b, "Roughness", rough); setin(b, "Anisotropic", 0.5)
    tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Scale"].default_value = (240.0, 2.0, 2.0)
    nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 3.0; nz.inputs["Detail"].default_value = 2.0
    mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs["To Min"].default_value = rough * 0.85; mr.inputs["To Max"].default_value = rough * 1.2
    nt.links.new(tc.outputs["Object"], mp.inputs["Vector"]); nt.links.new(mp.outputs["Vector"], nz.inputs["Vector"]); nt.links.new(nz.outputs[0], mr.inputs["Value"]); nt.links.new(mr.outputs["Result"], b.inputs["Roughness"])
    if engrave > 0:
        # engraved filigree: cell borders of a Voronoi pattern pressed into the metal
        vo = nt.nodes.new("ShaderNodeTexVoronoi"); vo.feature = 'DISTANCE_TO_EDGE'; vo.inputs["Scale"].default_value = 30.0
        cr = nt.nodes.new("ShaderNodeMapRange"); cr.inputs["From Min"].default_value = 0.0; cr.inputs["From Max"].default_value = 0.03
        bump = nt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = engrave; bump.inputs["Distance"].default_value = 0.02
        nt.links.new(tc.outputs["Object"], vo.inputs["Vector"]); nt.links.new(vo.outputs["Distance"], cr.inputs["Value"]); nt.links.new(cr.outputs["Result"], bump.inputs["Height"]); nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    if do_pulse: add_pulse(nt, b); PULSED.append(m)
    return m
def glow(name, color, strength):
    m, nt, b = principled(name); setin(b, "Base Color", (*color, 1)); setin(b, "Emission Color", (*color, 1)); setin(b, "Emission Strength", strength); setin(b, "Roughness", 0.4); return m
def strength(m): return m.node_tree.nodes.get("Principled BSDF").inputs["Emission Strength"]
def alpha(m): return m.node_tree.nodes.get("Principled BSDF").inputs["Alpha"]
def gem(name, color, emit):
    m, nt, b = principled(name); setin(b, "Base Color", (*color, 1)); setin(b, "Transmission Weight", 1.0); setin(b, "Roughness", 0.0); setin(b, "IOR", 1.77)
    setin(b, "Emission Color", (*color, 1)); setin(b, "Emission Strength", emit); return m

M_SILVER = metal("JK_Silver", (0.66, 0.70, 0.76), 0.28)
M_BLUE = metal("JK_RoyalBlue", (0.02, 0.13, 0.55), 0.25)
M_CROWN = metal("JK_CrownAlloy", (0.56, 0.61, 0.70), 0.3, engrave=0.1)
M_GOLD = metal("JK_GoldTrim", (1.0, 0.72, 0.30), 0.22, do_pulse=False)
M_SAPPH = gem("JK_Sapphire", (0.005, 0.06, 0.9), 0.0)
M_CRYSTAL = gem("JK_Crystal", (0.03, 0.22, 0.95), 0.18)
M_TEXT = metal("JK_NameSilver", (0.82, 0.85, 0.9), 0.22)
M_TAG = glow("JK_Tagline", (0.7, 0.86, 1.0), 5.0)
M_RUNE = glow("JK_Rune", (0.15, 0.55, 1.0), 7.0)
M_CIRCLE = glow("JK_MagicCircle", (0.1, 0.45, 1.0), 0.0)
M_STAR = glow("JK_Star", (0.7, 0.82, 1.0), 0.0)
M_DUST = glow("JK_Dust", (0.5, 0.72, 1.0), 1.4)
M_ENERGY = glow("JK_Energy", (0.1, 0.5, 1.0), 14.0)
M_SPARK = glow("JK_Spark", (0.75, 0.88, 1.0), 30.0)
M_WAVE = glow("JK_Shockwave", (0.2, 0.6, 1.0), 0.0)
M_MOON = glow("JK_MoonGlow", (0.12, 0.3, 0.8), 0.0)
M_CASTLE, _nt, _b = principled("JK_CastleSilhouette"); setin(_b, "Base Color", (0.0, 0.0, 0.0, 1)); setin(_b, "Roughness", 1.0); setin(_b, "Specular IOR Level", 0.0)

# ------------------------------------------------------------------ fonts and text
def font(*names):
    for f in names:
        p = os.path.join(os.environ.get("WINDIR", r"C:\Windows"), "Fonts", f)
        if os.path.exists(p):
            try: return bpy.data.fonts.load(p)
            except Exception: pass
    return None
F_BLACK = font("seguibl.ttf", "segoeuib.ttf", "arialbd.ttf"); F_NAME = font("palab.ttf", "georgiab.ttf", "timesbd.ttf", "segoeuib.ttf"); F_LIGHT = font("segoeuil.ttf", "segoeui.ttf", "arial.ttf"); F_RUNE = font("seguihis.ttf", "seguisym.ttf")
def text(name, body, size, mat, extrude=0.1, bevel=0.01, fnt=None, spacing=1.0, offset=0.0):
    cu = bpy.data.curves.new(name, 'FONT'); cu.body = body; cu.size = size; cu.extrude = extrude; cu.bevel_depth = bevel; cu.bevel_resolution = 3; cu.align_x = 'CENTER'; cu.space_character = spacing; cu.offset = offset
    if fnt: cu.font = fnt
    o = link(bpy.data.objects.new(name, cu)); o.rotation_euler = (R90, 0, 0); cu.materials.append(mat); return o

# ------------------------------------------------------------------ JK monogram with a gold rim
BASE_Z = -0.45; JX, KX = -0.52, 0.66; LETTER_TOP = BASE_Z + 1.12
EMBLEM = empty("JK_Emblem")
J = text("JK_J", "J", 2.3, M_SILVER, 0.22, 0.02, F_BLACK); K = text("JK_K", "K", 2.3, M_BLUE, 0.22, 0.02, F_BLACK)
JR = text("JK_J_GoldRim", "J", 2.3, M_GOLD, 0.17, 0.0, F_BLACK, offset=0.03); KR = text("JK_K_GoldRim", "K", 2.3, M_GOLD, 0.17, 0.0, F_BLACK, offset=0.03)
for o, x in ((J, JX), (K, KX), (JR, JX), (KR, KX)): o.parent = EMBLEM; o.location = (x, 0, BASE_Z)

# ------------------------------------------------------------------ the crown: eight alloy segments, gold trim, sapphires
CR = 1.02; BAND = 0.36; THICK = 0.085; NSEG = 8
CROWN_Z = LETTER_TOP + 0.11
CROWN = empty("JK_Crown"); CROWN.rotation_euler = (math.radians(11), 0, 0)
def spike_h(k): return 0.66 if k % 2 == 0 else 0.44
def segment_builder(k):
    a0 = math.radians(-90 + (k - 0.5) * 45 + 0.7); a1 = math.radians(-90 + (k + 0.5) * 45 - 0.7); steps = 14
    def build(bm):
        rings = []
        for i in range(steps + 1):
            u = i / steps; a = a0 + (a1 - a0) * u; top = BAND + spike_h(k) * (1 - abs(2 * u - 1)) ** 0.9
            c, s = math.cos(a), math.sin(a)
            flare = 1.0 + 0.10 * (top - BAND)                      # points lean outwards a little
            rings.append((bm.verts.new((CR * c, CR * s, 0)), bm.verts.new((CR * flare * c, CR * flare * s, top)), bm.verts.new(((CR - THICK) * c, (CR - THICK) * s, 0)), bm.verts.new(((CR - THICK) * flare * c, (CR - THICK) * flare * s, top))))
        for i in range(steps):
            ob, ot, ib, it = rings[i]; ob2, ot2, ib2, it2 = rings[i + 1]
            bm.faces.new((ob, ob2, ot2, ot)); bm.faces.new((ib2, ib, it, it2)); bm.faces.new((ot, ot2, it2, it)); bm.faces.new((ob2, ob, ib, ib2))
        ob, ot, ib, it = rings[0]; bm.faces.new((ob, ot, it, ib)); ob, ot, ib, it = rings[-1]; bm.faces.new((ot, ob, ib, it))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return build
SEGS = []
for k in range(NSEG):
    o = mesh_obj("JK_Crown_Segment_%d" % k, segment_builder(k), M_CROWN, parent=CROWN); bv = o.modifiers.new("Bevel", 'BEVEL'); bv.width = 0.014; bv.segments = 2; bv.limit_method = 'ANGLE'; SEGS.append(o)
def torus(major, minor):
    return lambda bm: bmesh.ops.create_torus(bm, major_radius=major, minor_radius=minor, major_segments=96, minor_segments=12) if hasattr(bmesh.ops, "create_torus") else None
def ring_mesh(major, minor, seg=96, mseg=10):
    def build(bm):
        vs = [[bm.verts.new(((major + minor * math.cos(2 * math.pi * j / mseg)) * math.cos(2 * math.pi * i / seg), (major + minor * math.cos(2 * math.pi * j / mseg)) * math.sin(2 * math.pi * i / seg), minor * math.sin(2 * math.pi * j / mseg))) for j in range(mseg)] for i in range(seg)]
        for i in range(seg):
            for j in range(mseg): bm.faces.new((vs[i][j], vs[(i + 1) % seg][j], vs[(i + 1) % seg][(j + 1) % mseg], vs[i][(j + 1) % mseg]))
    return build
TRIM_LO = mesh_obj("JK_Crown_GoldTrim_Base", ring_mesh(CR - THICK * 0.5, 0.062), M_GOLD, True, CROWN, (0, 0, 0.0))
TRIM_HI = mesh_obj("JK_Crown_GoldTrim_Top", ring_mesh(CR - THICK * 0.4, 0.04), M_GOLD, True, CROWN, (0, 0, BAND))
GEMS = []
def ico(r, sub): return lambda bm: bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
for k in range(NSEG):
    a = math.radians(-90 + k * 45); c, s = math.cos(a), math.sin(a); big = (k == 0)
    r = 0.12 if big else 0.075
    g = mesh_obj("JK_Sapphire_Band_%d" % k, ico(r, 1), M_SAPPH, False, CROWN, ((CR + 0.035) * c, (CR + 0.035) * s, BAND * 0.5)); g.scale = (1, 1, 1.25); GEMS.append(g)
    bz = mesh_obj("JK_Bezel_%d" % k, ring_mesh(r * 1.02, 0.018, 24, 8), M_GOLD, True, CROWN, ((CR + 0.012) * c, (CR + 0.012) * s, BAND * 0.5)); bz.rotation_euler = (R90, 0, a + R90); bz.scale = (1, 1.25, 1); GEMS.append(bz)
    fl = 1.0 + 0.10 * spike_h(k); tipz = BAND + spike_h(k)
    tip = mesh_obj("JK_Tip_%d" % k, ico(0.075 if k % 2 == 0 else 0.055, 1 if k % 2 == 0 else 2), M_SAPPH if k % 2 == 0 else M_GOLD, k % 2 == 1, CROWN, ((CR - THICK * 0.5) * fl * c, (CR - THICK * 0.5) * fl * s, tipz + 0.05)); GEMS.append(tip)
GLOW_IN = bpy.data.lights.new("Crown_InnerGlow", 'POINT'); GLOW_IN.color = (0.15, 0.45, 1.0); GLOW_IN.shadow_soft_size = 0.3
GI = link(bpy.data.objects.new("Crown_InnerGlow", GLOW_IN)); GI.parent = CROWN; GI.location = (0, 0, 0.3)

# ------------------------------------------------------------------ words
NAME = text("Name_JAKING_STUDIOS", "JAKING STUDIOS", 0.5, M_TEXT, 0.05, 0.006, F_NAME, 1.14); NAME.location = (0, 0, -1.27)
TAG = text("Tagline", "WHERE INNOVATION REIGNS", 0.23, M_TAG, 0.0, 0.0, font("seguisb.ttf", "segoeuib.ttf", "arialbd.ttf"), 1.35); TAG.location = (0, 0, -1.69)
def cube(sx, sy, sz): return lambda bm: bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bmesh.ops.create_cube(bm, size=1.0)["verts"])
RULE = mesh_obj("Gold_Rule", cube(2.6, 0.012, 0.012), M_GOLD, loc=(0, 0, -1.44))

# ------------------------------------------------------------------ magic: floor circle, runes, crystals
FLOOR_Z = -2.1
FLOOR = mesh_obj("ReflectiveFloor", lambda bm: bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=60), loc=(0, 0, FLOOR_Z))
mf, ntf, bf = principled("JK_Floor"); setin(bf, "Base Color", (0.005, 0.007, 0.013, 1)); setin(bf, "Roughness", 0.2); FLOOR.data.materials.append(mf)
CIRC = empty("MagicCircle", (0, 0, FLOOR_Z + 0.012))
for i, (rad, th) in enumerate(((3.05, 0.03), (2.45, 0.018), (1.5, 0.014))): mesh_obj("Circle_Ring_%d" % i, ring_mesh(rad, th, 128, 6), M_CIRCLE, True, CIRC)
def star_lines(bm, R=2.45, n=8, skip=3, w=0.012):
    pts = [Vector((R * math.cos(2 * math.pi * i / n), R * math.sin(2 * math.pi * i / n), 0)) for i in range(n)]
    for i in range(n):
        a, b = pts[i], pts[(i + skip) % n]; d = (b - a).normalized(); nrm = Vector((-d.y, d.x, 0)) * w
        bm.faces.new([bm.verts.new(a + nrm), bm.verts.new(b + nrm), bm.verts.new(b - nrm), bm.verts.new(a - nrm)])
mesh_obj("Circle_Star", star_lines, M_CIRCLE, parent=CIRC)
RUNES = "\u16A0\u16A2\u16A6\u16A8\u16B1\u16B2\u16B7\u16B9\u16BA\u16BE\u16C1\u16C3\u16C7\u16C8\u16C9\u16CA\u16CF\u16D2\u16D6\u16D7\u16DA\u16DC\u16DE\u16DF" if F_RUNE else "+x*o<>#=+x*o<>#=+x*o<>#="
FLOOR_RUNES = []
for i in range(20):
    a = 2 * math.pi * i / 20; r = text("FloorRune_%d" % i, RUNES[i % len(RUNES)], 0.34, M_RUNE, 0.0, 0.0, F_RUNE); r.parent = CIRC; r.rotation_euler = (0, 0, a - R90); r.location = (2.74 * math.cos(a), 2.74 * math.sin(a), 0.004); FLOOR_RUNES.append((a, r))
ORBIT = empty("Rune_Orbit", (0, 0, 0.15)); ORBIT.rotation_euler = (math.radians(9), 0, 0)
ORBIT_SPIN = empty("Rune_Orbit_Spin", parent=ORBIT)
ORB_RUNES = []
for i in range(14):
    a = 2 * math.pi * i / 14; r = text("OrbitRune_%d" % i, RUNES[(i * 5 + 3) % len(RUNES)], 0.26, M_RUNE, 0.0, 0.0, F_RUNE); r.parent = ORBIT_SPIN; r.rotation_euler = (R90, 0, a + R90); r.location = (2.75 * math.cos(a), 2.75 * math.sin(a), 0.25 * math.sin(a * 3)); ORB_RUNES.append(r)
SHARD_SPIN = empty("Crystal_Orbit_Spin", (0, 0, 0.3))
def shard(bm):
    top = bm.verts.new((0, 0, 0.5)); bot = bm.verts.new((0, 0, -0.5)); ring = [bm.verts.new((0.16 * math.cos(2 * math.pi * i / 5), 0.16 * math.sin(2 * math.pi * i / 5), 0.08)) for i in range(5)]
    for i in range(5): bm.faces.new((ring[i], ring[(i + 1) % 5], top)); bm.faces.new((ring[(i + 1) % 5], ring[i], bot))
SHARDS = []
for i in range(7):
    a = 2 * math.pi * i / 7 + 0.3; rr = 3.3 + rnd.uniform(-0.5, 0.5); s = mesh_obj("Crystal_%d" % i, shard, M_CRYSTAL, parent=SHARD_SPIN, loc=(rr * math.cos(a), rr * math.sin(a), rnd.uniform(-0.9, 1.5)))
    sz = rnd.uniform(0.3, 0.6); s.scale = (sz, sz, sz); s.rotation_euler = (rnd.uniform(-0.6, 0.6), rnd.uniform(-0.6, 0.6), rnd.uniform(0, 6.28)); SHARDS.append(s)

# ------------------------------------------------------------------ night sky: stars, a soft glow on the horizon, a castle in silhouette
def stars(bm):
    for i in range(520):
        p = Vector((rnd.uniform(-95, 95), rnd.uniform(55, 80), rnd.uniform(-8, 52))); r = rnd.choice((0.035, 0.05, 0.05, 0.07, 0.11))
        bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r, matrix=Matrix.Translation(p))
mesh_obj("Stars", stars, M_STAR)
def disc(bm): bmesh.ops.create_circle(bm, cap_ends=True, radius=1.0, segments=64)
MOON = mesh_obj("Horizon_Glow", disc, None, loc=(-6, 78, 5)); MOON.rotation_euler = (R90, 0, 0); MOON.scale = (34, 20, 1)
mm = bpy.data.materials.new("JK_HorizonGlow"); mm.use_nodes = True; n2 = mm.node_tree; n2.nodes.clear(); o2 = n2.nodes.new("ShaderNodeOutputMaterial"); em = n2.nodes.new("ShaderNodeEmission"); tr = n2.nodes.new("ShaderNodeBsdfTransparent"); mx = n2.nodes.new("ShaderNodeMixShader")
tcg = n2.nodes.new("ShaderNodeTexCoord"); grad = n2.nodes.new("ShaderNodeTexGradient"); grad.gradient_type = 'SPHERICAL'; mpg = n2.nodes.new("ShaderNodeMapping"); mpg.inputs["Location"].default_value = (-1.0, -1.0, 0); mpg.inputs["Scale"].default_value = (2.0, 2.0, 1.0)
em.inputs["Color"].default_value = (0.07, 0.2, 0.75, 1); em.inputs["Strength"].default_value = 0.0; em.name = "Glow"
n2.links.new(tcg.outputs["Generated"], mpg.inputs["Vector"]); n2.links.new(mpg.outputs["Vector"], grad.inputs["Vector"]); n2.links.new(grad.outputs["Fac"] if "Fac" in grad.outputs else grad.outputs[1], mx.inputs["Fac"]); n2.links.new(tr.outputs[0], mx.inputs[1]); n2.links.new(em.outputs[0], mx.inputs[2]); n2.links.new(mx.outputs[0], o2.inputs["Surface"])
MOON.data.materials.append(mm); MOON.visible_shadow = False
def castle(bm):
    def box(x, w, h, d=3.0, z0=0.0):
        bmesh.ops.create_cube(bm, size=1.0, matrix=Matrix.Translation((x, 0, z0 + h / 2)) @ Matrix.Diagonal((w, d, h, 1)))
    def tower(x, w, h, roof):
        box(x, w, h)
        for i in range(3): box(x - w / 2 + w * (i + 0.5) / 3, w / 4.2, 0.5, 3.0, h)            # battlements
        if roof > 0: bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=w * 0.62, radius2=0.0, depth=roof, matrix=Matrix.Translation((x, 0, h + 0.5 + roof / 2)))
    box(0, 34, 6.5)
    for i in range(17): box(-16 + i * 2.0, 0.9, 0.7, 3.0, 6.5)
    tower(0, 7.0, 15.0, 7.0); tower(-6.5, 3.6, 19.0, 6.0); tower(6.5, 3.6, 17.5, 5.5); tower(-17, 5.0, 11.5, 5.0); tower(17, 5.0, 12.5, 5.0); tower(-11.5, 2.6, 13.5, 4.0); tower(11.5, 2.6, 14.5, 4.0); tower(0, 3.0, 22.0, 6.5)
CASTLE = mesh_obj("Castle_Silhouette", castle, M_CASTLE, loc=(-9.0, 70, FLOOR_Z - 1.0)); CASTLE.scale = (0.62, 1.0, 0.62)

# ------------------------------------------------------------------ world, lights, haze, camera
w = bpy.data.worlds.new("JK_World"); sc.world = w; w.use_nodes = True; wn = w.node_tree; wn.nodes.clear()
wo = wn.nodes.new("ShaderNodeOutputWorld"); refl = wn.nodes.new("ShaderNodeBackground"); sky = wn.nodes.new("ShaderNodeBackground"); mixw = wn.nodes.new("ShaderNodeMixShader"); lp = wn.nodes.new("ShaderNodeLightPath")
sky.inputs["Color"].default_value = (0.0015, 0.004, 0.016, 1); sky.inputs["Strength"].default_value = 1.0
hdr = None
try:
    base = bpy.utils.system_resource('DATAFILES')
    for f in ("studio.exr", "city.exr", "courtyard.exr"):
        p = os.path.join(base, "studiolights", "world", f)
        if os.path.exists(p): hdr = p; break
except Exception: pass
if hdr: env = wn.nodes.new("ShaderNodeTexEnvironment"); env.image = bpy.data.images.load(hdr); wn.links.new(env.outputs["Color"], refl.inputs["Color"])
wn.links.new(lp.outputs["Is Camera Ray"], mixw.inputs["Fac"]); wn.links.new(refl.outputs[0], mixw.inputs[1]); wn.links.new(sky.outputs[0], mixw.inputs[2]); wn.links.new(mixw.outputs[0], wo.inputs["Surface"])
key_socket(refl.inputs["Strength"], [(1, 0.0), (70, 0.03), (128, 0.26), (190, 0.36)])
def area(name, loc, target, size, keys, color=(1, 1, 1), size_y=None):
    ld = bpy.data.lights.new(name, 'AREA'); ld.size = size; ld.color = color
    if size_y: ld.shape = 'RECTANGLE'; ld.size_y = size_y
    o = link(bpy.data.objects.new(name, ld)); o.location = loc; o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
    for f, e in keys: ld.energy = e; ld.keyframe_insert("energy", frame=f)
    return o
area("Key_Front", (2.5, -15, 6.5), (0, 0, 0.2), 5.0, [(1, 0), (84, 0), (128, 1700), (240, 2100)])
area("Rim_Blue_Left", (-6, 4, 2.5), (0, 0, 0.5), 4.0, [(1, 0), (50, 0), (100, 1100), (240, 1500)], (0.15, 0.45, 1.0))
area("Rim_Blue_Right", (6, 5, 1.5), (0, 0, 0.5), 4.0, [(1, 0), (70, 0), (118, 1000), (240, 1400)], (0.2, 0.55, 1.0))
area("Top_Warm", (0, -2, 7), (0, 0, 0.6), 5.0, [(1, 0), (118, 0), (132, 260), (240, 260)], (1.0, 0.86, 0.6))
SW = area("Sweep_Streak", (-9, -5.5, 0.4), (-9, 0, 0.2), 0.35, [(1, 0), (186, 0), (189, 2600), (210, 2600), (214, 0)], (0.8, 0.9, 1.0), 7.0)
key(SW, "location", 186, (-9, -5.5, 0.4)); key(SW, "location", 212, (9, -5.5, 0.4)); ease(SW)
fd = bpy.data.lights.new("Slam_Flash", 'POINT'); fd.color = (0.3, 0.6, 1.0); fd.shadow_soft_size = 0.5; FLASH = link(bpy.data.objects.new("Slam_Flash", fd)); FLASH.location = (0, -1.4, 0.9)
for f, e in [(1, 0), (127, 0), (129, 7000), (146, 0)]: fd.energy = e; fd.keyframe_insert("energy", frame=f)
for f, e in [(1, 0), (118, 0), (132, 420), (240, 520)]: GLOW_IN.energy = e; GLOW_IN.keyframe_insert("energy", frame=f)
sd = bpy.data.lights.new("Back_Rays", 'SPOT'); sd.spot_size = math.radians(58); sd.spot_blend = 0.6; sd.color = (0.2, 0.5, 1.0)
SP = link(bpy.data.objects.new("Back_Rays", sd)); SP.location = (0, 7.0, 0.7); SP.rotation_euler = (Vector((0, -12, 0.3)) - Vector(SP.location)).to_track_quat('-Z', 'Y').to_euler()
for f, e in [(1, 0), (84, 0), (112, 9000), (128, 34000), (160, 17000), (240, 14000)]: sd.energy = e; sd.keyframe_insert("energy", frame=f)
HAZE = mesh_obj("Haze_Volume", cube(18, 13, 8), loc=(0, 1.0, 1.6))
mh = bpy.data.materials.new("JK_Haze"); mh.use_nodes = True; nh = mh.node_tree; nh.nodes.clear(); oh = nh.nodes.new("ShaderNodeOutputMaterial"); pv = nh.nodes.new("ShaderNodeVolumePrincipled")
pv.inputs["Density"].default_value = 0.0009; pv.inputs["Anisotropy"].default_value = 0.6; pv.inputs["Color"].default_value = (0.6, 0.75, 1.0, 1); nh.links.new(pv.outputs[0], oh.inputs["Volume"]); HAZE.data.materials.append(mh)

RIG = empty("Camera_Orbit", (0, 0, 0)); FOCUS = empty("Camera_Target", (0, 0, 0.1))
cd = bpy.data.cameras.new("LogoCam"); cd.lens = 50; CAM = link(bpy.data.objects.new("LogoCam", cd)); CAM.parent = RIG; sc.camera = CAM
tk = CAM.constraints.new('TRACK_TO'); tk.target = FOCUS; tk.track_axis = 'TRACK_NEGATIVE_Z'; tk.up_axis = 'UP_Y'
cd.dof.use_dof = True; cd.dof.focus_object = FOCUS; cd.dof.aperture_fstop = 4.0
key(CAM, "location", 1, (0, -15.0, 2.4)); key(CAM, "location", 84, (0, -14.4, 1.6)); key(CAM, "location", 150, (0, -12.9, 0.3)); key(CAM, "location", 240, (0, -11.9, -0.3)); ease(CAM)
key(FOCUS, "location", 1, (0, 0, -0.5)); key(FOCUS, "location", 110, (0, 0, 0.35)); key(FOCUS, "location", 160, (0, 0, 0.06)); key(FOCUS, "location", 240, (0, 0, 0.0)); ease(FOCUS)
key(RIG, "rotation_euler", 1, (0, 0, math.radians(-30))); key(RIG, "rotation_euler", 128, (0, 0, math.radians(-9))); key(RIG, "rotation_euler", 196, (0, 0, 0)); key(RIG, "rotation_euler", 240, (0, 0, math.radians(2))); ease(RIG)

# ------------------------------------------------------------------ the sequence
# 2. stars appear   3. the circle and its runes ignite
key_socket(strength(M_STAR), [(1, 0.0), (8, 0.0), (48, 3.2), (240, 3.2)])
key_socket(em.inputs["Strength"], [(1, 0.0), (20, 0.0), (90, 0.35), (128, 0.7), (240, 0.55)])
key_socket(strength(M_CIRCLE), [(1, 0.0), (26, 0.0), (52, 5.0), (126, 5.0), (129, 22.0), (150, 5.0), (240, 4.5)])
key(CIRC, "rotation_euler", 1, (0, 0, 0)); key(CIRC, "rotation_euler", 240, (0, 0, math.radians(55))); ease(CIRC, True)
for i, (a, r) in enumerate(FLOOR_RUNES): appear(r, 32 + i * 2, 5)
for i, r in enumerate(ORB_RUNES): appear(r, 50 + i * 2, 6)
key(ORBIT_SPIN, "rotation_euler", 1, (0, 0, 0)); key(ORBIT_SPIN, "rotation_euler", 240, (0, 0, math.radians(-150))); ease(ORBIT_SPIN, True)
for i, s in enumerate(SHARDS):
    appear(s, 60 + i * 3, 8); r0 = tuple(s.rotation_euler); s.keyframe_insert("rotation_euler", frame=1); s.rotation_euler = (r0[0] + rnd.uniform(1, 3), r0[1] + rnd.uniform(1, 3), r0[2] + rnd.uniform(2, 5)); s.keyframe_insert("rotation_euler", frame=240); ease(s, False)
key(SHARD_SPIN, "rotation_euler", 1, (0, 0, 0)); key(SHARD_SPIN, "rotation_euler", 240, (0, 0, math.radians(120))); ease(SHARD_SPIN, True)
# 4. the crown assembles above, segment by segment
HOVER = 1.05
for k, o in enumerate(SEGS):
    a = math.radians(-90 + k * 45); f0 = 58 + k * 4; out = Vector((math.cos(a), math.sin(a), 0)) * 4.2 + Vector((0, 0, rnd.uniform(-0.8, 1.2)))
    key(o, "hide_render", 1, True); key(o, "hide_render", f0 - 1, True); key(o, "hide_render", f0, False)
    key(o, "location", f0, tuple(out)); key(o, "location", f0 + 13, (0.03 * math.cos(a), 0.03 * math.sin(a), 0)); key(o, "location", f0 + 17, (0, 0, 0))
    key(o, "rotation_euler", f0, (rnd.uniform(-1.4, 1.4), rnd.uniform(-1.4, 1.4), rnd.uniform(-2.2, 2.2))); key(o, "rotation_euler", f0 + 13, (0, 0, 0)); ease(o)
appear(TRIM_LO, 100, 5); appear(TRIM_HI, 103, 5)
for i, g in enumerate(GEMS): appear(g, 105 + (i // 3), 4)
key(CROWN, "location", 1, (0.04, 0, CROWN_Z + HOVER)); key(CROWN, "location", 116, (0.04, 0, CROWN_Z + HOVER + 0.12)); key(CROWN, "location", 128, (0.04, 0, CROWN_Z - 0.07)); key(CROWN, "location", 132, (0.04, 0, CROWN_Z + 0.035)); key(CROWN, "location", 138, (0.04, 0, CROWN_Z))
key(CROWN, "rotation_euler", 1, (math.radians(11), 0, math.radians(50))); key(CROWN, "rotation_euler", 116, (math.radians(11), 0, math.radians(8))); key(CROWN, "rotation_euler", 128, (math.radians(11), 0, 0)); ease(CROWN)
for fc in fcurves(CROWN):                                   # the slam itself accelerates into the hit
    for kp in fc.keyframe_points:
        if abs(kp.co[0] - 116) < 0.5: kp.interpolation = 'QUAD'; kp.easing = 'EASE_IN'
key_socket(strength(M_SAPPH), [(1, 0.0), (104, 0.0), (112, 0.4), (128, 3.5), (150, 0.9), (240, 0.8)])
# 5. JK rises from the floor through the circle
key(EMBLEM, "location", 1, (0, 0, -3.3)); key(EMBLEM, "location", 86, (0, 0, -3.3)); key(EMBLEM, "location", 114, (0, 0, 0.05)); key(EMBLEM, "location", 120, (0, 0, 0)); ease(EMBLEM)
for o in (J, K, JR, KR): key(o, "hide_render", 1, True); key(o, "hide_render", 85, True); key(o, "hide_render", 86, False)
# 7. shockwave and the pulse that climbs the emblem
WAVE = mesh_obj("Shockwave", ring_mesh(1.0, 0.035, 128, 8), M_WAVE, True, loc=(0, 0, LETTER_TOP)); WAVE2 = mesh_obj("Shockwave_Floor", ring_mesh(1.0, 0.03, 128, 8), M_WAVE, True, loc=(0, 0, FLOOR_Z + 0.03))
for wv, f0, mx in ((WAVE, 128, 13.0), (WAVE2, 131, 16.0)):
    key(wv, "hide_render", 1, True); key(wv, "hide_render", f0 - 1, True); key(wv, "hide_render", f0, False); key(wv, "hide_render", f0 + 26, False); key(wv, "hide_render", f0 + 27, True)
    key(wv, "scale", f0, (0.4, 0.4, 1)); key(wv, "scale", f0 + 26, (mx, mx, 1)); ease(wv)
    for fc in fcurves(wv):
        for kp in fc.keyframe_points: kp.interpolation = 'QUAD'; kp.easing = 'EASE_OUT'
key_socket(strength(M_WAVE), [(1, 0.0), (127, 0.0), (128, 50.0), (140, 16.0), (158, 0.0)])
key(pulse, "location", 128, (0, 0, -1.9)); key(pulse, "location", 156, (0, 0, 3.2)); ease(pulse, True)
for m in PULSED: key_socket(m.node_tree.nodes.get("PulseGain").inputs[1], [(1, 0.0), (127, 0.0), (130, 8.0), (152, 8.0), (157, 0.0)])
# 8. the name   9. the line under it
def fade(mat, fv):
    key_socket(alpha(mat), fv)
    try: mat.blend_method = 'BLEND'
    except Exception: pass
fade(M_TEXT, [(1, 0.0), (146, 0.0), (170, 1.0)]); fade(M_TAG, [(1, 0.0), (172, 0.0), (194, 1.0)])
for o, f0 in ((NAME, 146), (TAG, 172)): key(o, "hide_render", 1, True); key(o, "hide_render", f0 - 1, True); key(o, "hide_render", f0, False)
key(NAME, "location", 146, (0, 0, -1.4)); key(NAME, "location", 174, (0, 0, -1.27)); ease(NAME)
key(RULE, "hide_render", 1, True); key(RULE, "hide_render", 161, True); key(RULE, "hide_render", 162, False); key(RULE, "scale", 162, (0.001, 1, 1)); key(RULE, "scale", 180, (1, 1, 1)); ease(RULE)

# ------------------------------------------------------------------ particles
def tiny(name, mat): return mesh_obj(name, ico(1.0, 1), mat, loc=(0, 0, -80))
P_DUST = tiny("P_Dust", M_DUST); P_EN = tiny("P_Energy", M_ENERGY); P_SPK = tiny("P_Spark", M_SPARK)
def emitter(name, build, loc, scale=(1, 1, 1), parent=None):
    o = mesh_obj(name, build, loc=loc, parent=parent); o.scale = scale; o.show_instancer_for_render = False; o.show_instancer_for_viewport = False; return o
def psys(obj, name, count, f0, f1, life, inst, size, size_rand, vn=0.0, vr=0.0, grav=0.0, brown=0.0, emit='FACE', obj_vel=None):
    md = obj.modifiers.new(name, 'PARTICLE_SYSTEM'); ps = md.particle_system.settings; ps.name = name; ps.count = count; ps.frame_start = f0; ps.frame_end = f1; ps.lifetime = life; ps.lifetime_random = 0.3; ps.emit_from = emit
    ps.normal_factor = vn; ps.factor_random = vr; ps.brownian_factor = brown; ps.effector_weights.gravity = grav; ps.render_type = 'OBJECT'; ps.instance_object = inst; ps.particle_size = size; ps.size_random = size_rand; ps.use_rotations = False
    if obj_vel is not None: ps.object_align_factor = obj_vel
    return ps
psys(emitter("Emit_Dust", cube(18, 13, 8), (0, -2, 1.0)), "Dust", 520, -260, 1, 800, P_DUST, 0.008, 0.8, 0.0, 0.03, 0.0, 0.25, 'VOLUME')
RING = emitter("Emit_EnergyRing", lambda bm: bmesh.ops.create_circle(bm, cap_ends=False, radius=1.0, segments=48), (0, 0, CROWN_Z + HOVER + 0.35))
key(RING, "scale", 44, (5.2, 5.2, 5.2)); key(RING, "scale", 92, (1.15, 1.15, 1.15)); key(RING, "scale", 108, (0.9, 0.9, 0.9))
key(RING, "rotation_euler", 44, (math.radians(11), 0, 0)); key(RING, "rotation_euler", 108, (math.radians(11), 0, math.radians(1400))); ease(RING)
psys(RING, "Energy", 3600, 44, 108, 22, P_EN, 0.016, 0.6, 0.0, 0.2, 0.0, 0.5, 'VERT')
SPK = emitter("Emit_Sparks", lambda bm: bmesh.ops.create_circle(bm, cap_ends=True, radius=1.05, segments=24), (0, 0, LETTER_TOP))
psys(SPK, "Sparks", 260, 127, 130, 20, P_SPK, 0.009, 0.6, 1.0, 3.0, 0.5, 0.0, 'FACE')
# wisps of energy rising from the crown once it is seated
WISP = emitter("Emit_Wisps", lambda bm: bmesh.ops.create_circle(bm, cap_ends=False, radius=1.0, segments=40), (0.04, 0, CROWN_Z + BAND))
psys(WISP, "Wisps", 900, 130, 240, 42, P_EN, 0.011, 0.7, 0.0, 0.12, 0.0, 0.35, 'VERT', obj_vel=(0.0, 0.0, 0.9))
# motes lifting off the magic circle
MOTE = emitter("Emit_CircleMotes", lambda bm: bmesh.ops.create_circle(bm, cap_ends=False, radius=2.75, segments=64), (0, 0, FLOOR_Z + 0.05))
psys(MOTE, "CircleMotes", 700, 40, 240, 70, P_DUST, 0.012, 0.7, 0.0, 0.1, 0.0, 0.2, 'VERT', obj_vel=(0.0, 0.0, 0.55))

# ------------------------------------------------------------------ render settings
sc.render.engine = 'CYCLES'; cy = sc.cycles; dev = "CPU"
try:
    prefs = bpy.context.preferences.addons['cycles'].preferences
    for t in ('OPTIX', 'CUDA', 'HIP', 'ONEAPI'):
        try:
            prefs.compute_device_type = t; prefs.get_devices(); ds = [d for d in prefs.devices if d.type == t]
            if ds:
                for d in prefs.devices: d.use = (d.type == t)
                cy.device = 'GPU'; dev = t + " " + ds[0].name; break
        except Exception: continue
except Exception as e: dev = "CPU (" + str(e)[:60] + ")"
cy.samples = 64 if MODE == "full" else 48; cy.use_adaptive_sampling = True; cy.adaptive_threshold = 0.05; cy.use_denoising = True
try: cy.denoiser = 'OPENIMAGEDENOISE'
except Exception: pass
cy.max_bounces = 10; cy.transmission_bounces = 8; cy.volume_bounces = 0
sc.render.use_motion_blur = True
try: sc.render.motion_blur_shutter = 0.5
except Exception: pass
sc.render.resolution_x, sc.render.resolution_y = (1920, 1080) if MODE == "full" else (960, 540); sc.render.resolution_percentage = 100
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGB'; sc.render.image_settings.compression = 30
try: sc.view_settings.look = 'AgX - Medium High Contrast'
except Exception: pass
os.makedirs(OUT, exist_ok=True); bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "JaKingStudios_Logo_v2.blend"))
print("LOGO2 device:", dev, "| rune font:", F_RUNE.name if F_RUNE else "none", "| name font:", F_NAME.name if F_NAME else "default")

if MODE == "test":
    frames = [int(a) for a in argv[2:]] or [50, 96, 118, 130, 150, 236]; last = 1
    for f in frames:
        for g in range(last, f + 1): sc.frame_set(g)
        last = f; t0 = time.time(); sc.render.filepath = os.path.join(OUT, "test2", "t_%04d.png" % f); bpy.ops.render.render(write_still=True); print("LOGO2 test frame %d took %.1f s" % (f, time.time() - t0))
elif MODE == "full":
    fdir = os.path.join(OUT, "frames_v2"); os.makedirs(fdir, exist_ok=True); start = 1
    while os.path.exists(os.path.join(fdir, "f_%04d.png" % start)) and start <= END: start += 1
    for g in range(1, start): sc.frame_set(g)
    for f in range(start, END + 1):
        sc.frame_set(f); t0 = time.time(); sc.render.filepath = os.path.join(fdir, "f_%04d.png" % f); bpy.ops.render.render(write_still=True)
        with open(os.path.join(OUT, "progress_v2.txt"), "w") as fh: fh.write("%d of %d, last frame %.1f s\n" % (f, END, time.time() - t0))
    with open(os.path.join(OUT, "progress_v2.txt"), "a") as fh: fh.write("done\n")
print("LOGO2 finished", MODE)
