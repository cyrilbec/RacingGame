"""Maîtres Substrate de la voiture, un par rôle (docs/plans/archives/50-unreal-carrosserie/contrat-carrosserie.md). Journal : lignes RG_MATERIAL.

Communs : Dirt, Wet, FilmTex. Le film se lit comme dans Godot, en projection vue de dessus dans le repère de la voiture
(CarOrigin = centre des quatre roues, cm monde ; CarForward, CarRight, CarUp unitaires), alimentés à l'exécution.
"""
import unreal

import rg_materials as rg

MEL = unreal.MaterialEditingLibrary
DOSSIER = "/Game/Generated/Materials/Car"

BLANC = "/Engine/EngineResources/WhiteSquareTexture"
NOIR = "/Engine/EngineResources/Black"
NORMALE = "/Engine/EngineMaterials/DefaultNormal"

FLOAT1 = unreal.CustomMaterialOutputType.CMOT_FLOAT1
FLOAT2 = unreal.CustomMaterialOutputType.CMOT_FLOAT2
FLOAT3 = unreal.CustomMaterialOutputType.CMOT_FLOAT3


def scalar(m, name, value, y):
    node = rg.add(m, unreal.MaterialExpressionScalarParameter, -1700, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("default_value", value)
    return node


def vector(m, name, value, y):
    node = rg.add(m, unreal.MaterialExpressionVectorParameter, -1700, y)
    node.set_editor_property("parameter_name", name)
    node.set_editor_property("default_value", unreal.LinearColor(value[0], value[1], value[2], 1))
    return node


def constant(m, value, y):
    node = rg.add(m, unreal.MaterialExpressionConstant, -700, y)
    node.set_editor_property("r", value)
    return node


def texture(m, name, path, y, uv=None):
    node = rg.add(m, unreal.MaterialExpressionTextureSampleParameter2D, -1400, y)
    node.set_editor_property("parameter_name", name)
    asset = unreal.load_asset(path)
    node.set_editor_property("texture", asset)
    if path == NORMALE:
        sampler = unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL
    elif asset.get_editor_property("srgb"):
        sampler = unreal.MaterialSamplerType.SAMPLERTYPE_COLOR
    else:
        sampler = unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR
    node.set_editor_property("sampler_type", sampler)
    if uv is not None:
        rg.connect(uv, "", node, "UVs")
    return node


class Surface:
    """État de surface commun : saleté, mouillé, film d'eau."""

    def __init__(self, m):
        self.m = m
        self.dirt = scalar(m, "Dirt", 0.0, 900)
        self.wet = scalar(m, "Wet", 0.0, 1000)
        origin = vector(m, "CarOrigin", (0, 0, 0), 1100)
        forward = vector(m, "CarForward", (1, 0, 0), 1300)
        right = vector(m, "CarRight", (0, 1, 0), 1500)
        up = vector(m, "CarUp", (0, 0, 1), 1700)
        position = rg.add(m, unreal.MaterialExpressionWorldPosition, -1700, 1900)
        # Empreinte du pixel en cm (fwidth de la position) ; nœuds DDX/DDY : le compilateur gère les étages sans dérivées.
        ddx = rg.add(m, unreal.MaterialExpressionDDX, -1550, 2200)
        ddy = rg.add(m, unreal.MaterialExpressionDDY, -1550, 2300)
        rg.connect(position, "", ddx, "")
        rg.connect(position, "", ddy, "")
        self.footprint = rg.custom(m, "return length(abs(X) + abs(Y));", FLOAT1, [("X", ddx, ""), ("Y", ddy, "")], x=-1400, y=2200)
        relative = rg.add(m, unreal.MaterialExpressionSubtract, -1550, 1900)
        rg.connect(position, "", relative, "A")
        rg.connect(origin, "", relative, "B")
        normal = rg.add(m, unreal.MaterialExpressionVertexNormalWS, -1700, 2100)
        uv = rg.custom(m, "return float2(0.5 + dot(Rel, Right) / 210.0, 0.5 - dot(Rel, Fwd) / 480.0);", FLOAT2,
                       [("Rel", relative, ""), ("Right", right, ""), ("Fwd", forward, "")], x=-1550, y=1500)
        film = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1400, 1300)
        film.set_editor_property("parameter_name", "FilmTex")
        film.set_editor_property("texture", unreal.load_asset(NOIR))
        self.film = rg.custom(m, """float dedans = step(0.0, UV.x) * step(UV.x, 1.0) * step(0.0, UV.y) * step(UV.y, 1.0);
float H = Texture2DSampleLevel(Film, FilmSampler, UV, 0).r;
return smoothstep(0.02, 0.15, H) * dedans * step(0.2, dot(N, Up));""", FLOAT1,
                              [("Film", film, ""), ("UV", uv, ""), ("N", normal, ""), ("Up", up, "")], x=-1100, y=1500)
        # Gouttes (CarSurfaceCommon.gdshaderinc, drop_offset, film actif) : pente du film × 6 dans le repère de la voiture,
        # projetée sur le plan tangent, longueur ≤ 0,6, atténuée quand un pixel couvre plusieurs cellules de 1/60 m.
        drop = rg.custom(m, """const float px = 1.0 / 256.0;
float h = Texture2DSampleLevel(Film, FilmSampler, UV, 0).r;
float hl = Texture2DSampleLevel(Film, FilmSampler, UV - float2(px, 0.0), 0).r;
float hr = Texture2DSampleLevel(Film, FilmSampler, UV + float2(px, 0.0), 0).r;
float hf = Texture2DSampleLevel(Film, FilmSampler, UV - float2(0.0, px), 0).r;
float hb = Texture2DSampleLevel(Film, FilmSampler, UV + float2(0.0, px), 0).r;
float dedans = step(0.0, UV.x) * step(UV.x, 1.0) * step(0.0, UV.y) * step(UV.y, 1.0);
float fade = (1.0 - smoothstep(0.4, 1.0, Px * 0.6)) * smoothstep(0.02, 0.15, h) * dedans
    * (1.0 - saturate(Dirt)) * step(0.2, dot(N, Up));
float3 g = ((hl - hr) * Right - (hf - hb) * Fwd) * 6.0;
g -= N * dot(g, N);
g *= min(1.0, 0.6 / max(length(g), 1e-4));
return fade * g;""", FLOAT3, [("Film", film, ""), ("UV", uv, ""), ("Px", self.footprint, ""), ("N", normal, ""), ("Up", up, ""),
                               ("Right", right, ""), ("Fwd", forward, ""), ("Dirt", self.dirt, "")], x=-1100, y=1800)
        # Ambiance de l'habitacle (visual.cabinLighting, sonde de VehicleView.Cockpit.cs) : couleur × énergie, noire hors habitacle.
        self.cabin = vector(m, "CabinAmbient", (0, 0, 0), 2500)
        self.drop = rg.add(m, unreal.MaterialExpressionTransform, -800, 1800)
        self.drop.set_editor_property("transform_source_type", unreal.MaterialVectorCoordTransformSource.TRANSFORMSOURCE_WORLD)
        self.drop.set_editor_property("transform_type", unreal.MaterialVectorCoordTransform.TRANSFORM_TANGENT)
        rg.connect(drop, "", self.drop, "")

    def normal(self, tangent_normal=None, sortie="RGB", y=-900):
        """Normale tangente + décalage des gouttes, normalisée (Godot : normalize(nrm + drop))."""
        entrees = [("D", self.drop, "")]
        if tangent_normal is not None:
            entrees.insert(0, ("N", tangent_normal, sortie))
        code = "return normalize(N + D);" if tangent_normal is not None else "return normalize(float3(0.0, 0.0, 1.0) + D);"
        return rg.custom(self.m, code, FLOAT3, entrees, x=-500, y=y)

    def cabin_ambient(self, albedo, occlusion):
        """Lumière ambiante plate de l'habitacle, émise : albédo diffus · CabinAmbient · ciel (luminance du zénith, rugosité 1) · occlusion.
        Lumen n'éclaire presque pas l'habitacle fermé ; Godot y remplace l'ambiance par la couleur de la sonde. Rapportée au ciel,
        elle suit la météo et l'exposition comme le reste de la scène. CabinAmbient noir (défaut) : terme nul."""
        sky = rg.add(self.m, unreal.MaterialExpressionSkyLightEnvMapSample, -700, 2500)
        up = rg.add(self.m, unreal.MaterialExpressionConstant3Vector, -900, 2500)
        up.set_editor_property("constant", unreal.LinearColor(0, 0, 1, 0))
        rg.connect(up, "", sky, "Direction")
        rg.connect(constant(self.m, 1.0, 2600), "", sky, "Roughness")
        return rg.custom(self.m, "return A * C * S * O;", FLOAT3,
                         [("A", albedo, "DiffuseAlbedo"), ("C", self.cabin, ""), ("S", sky, ""), ("O", occlusion, "R")], x=-150, y=2400)

    # Saleté : portage de CarSurface.gdshaderinc et CarGlass.gdshader (client Godot). Eau = max(Wet, Film).

    def color(self, source, y, darken=True, dirt_weight=0.7):
        """Saleté claire à sec, sombre mouillée ; film : −25 % partout ; mouillé seul : −25 % · saleté² (zones sans vernis ni métal)."""
        code = """float k = saturate(Dirt);
float3 tone = lerp(float3(0.42, 0.38, 0.32), float3(0.18, 0.15, 0.11), saturate(max(Wet, Film)));
float3 c = lerp(C, tone, k * DirtWeight);
""".replace("DirtWeight", str(dirt_weight))
        code += "return c * (1.0 - 0.25 * max(Film, Wet * k * k));" if darken else "return c;"
        entrees = [("C", source, ""), ("Dirt", self.dirt, ""), ("Wet", self.wet, ""), ("Film", self.film, "")]
        return rg.custom(self.m, code, FLOAT3, entrees, x=-700, y=y)

    def rough(self, source, y, dirt_dry=0.85, dirt_wet=0.45, halving=0.5):
        """Propre : lissé par l'eau (0,05). Sale : 0,85 à sec ; mouillé 0,45 puis r · (1 − 0,5 · eau)."""
        code = """float w = saturate(max(Wet, Film));
return lerp(lerp(R, 0.05, w), lerp(DirtDry, DirtWet, w) * (1.0 - Halving * w), saturate(Dirt));"""
        code = code.replace("DirtDry", str(dirt_dry)).replace("DirtWet", str(dirt_wet)).replace("Halving", str(halving))
        return rg.custom(self.m, code, FLOAT1,
                         [("R", source, ""), ("Dirt", self.dirt, ""), ("Wet", self.wet, ""), ("Film", self.film, "")], x=-700, y=y)

    def coat_rough(self, source, y):
        """Vernis : lissé à 0,02 par l'eau (CarSurface.gdshaderinc : clearcoat_r = mix(clearcoat_r, 0.02, wet))."""
        return rg.custom(self.m, "return lerp(R, 0.02, saturate(max(Wet, Film)));", FLOAT1,
                         [("R", source, ""), ("Wet", self.wet, ""), ("Film", self.film, "")], x=-700, y=y)

    def uncovered(self, source, y):
        """source · (1 − saleté) : la saleté n'est ni métallique ni vernie (Godot : m, coat *= 1 − dirt)."""
        return rg.custom(self.m, "return V * (1.0 - saturate(Dirt));", FLOAT1,
                         [("V", source, ""), ("Dirt", self.dirt, "")], x=-550, y=y)


def base_color(m, y=-600):
    """BaseColorTexture · BaseColor."""
    tex = texture(m, "BaseColorTexture", BLANC, y)
    factor = vector(m, "BaseColor", (1, 1, 1), y + 200)
    return rg.custom(m, "return T * F;", FLOAT3, [("T", tex, "RGB"), ("F", factor, "")], x=-1000, y=y)


def metallic_roughness(m, metallic, roughness):
    """Métallique et rugosité importés (glTF : B et G de MetallicRoughnessTexture, multipliés par les facteurs)."""
    tex = texture(m, "MetallicRoughnessTexture", BLANC, 0)
    mf = scalar(m, "MetallicFactor", metallic, 200)
    rf = scalar(m, "RoughnessFactor", roughness, 300)
    out_m = rg.custom(m, "return T * F;", FLOAT1, [("T", tex, "B"), ("F", mf, "")], x=-1000, y=0)
    out_r = rg.custom(m, "return T * F;", FLOAT1, [("T", tex, "G"), ("F", rf, "")], x=-1000, y=200)
    return out_m, out_r


def emission(m):
    """EmissiveTexture · EmissiveFactor · EmissiveStrength (facteur noir par défaut : conservé depuis l'instance importée)."""
    tex = texture(m, "EmissiveTexture", BLANC, 400)
    factor = vector(m, "EmissiveFactor", (0, 0, 0), 600)
    strength = scalar(m, "EmissiveStrength", 1.0, 800)
    return rg.custom(m, "return T * F * S;", FLOAT3, [("T", tex, "RGB"), ("F", factor, ""), ("S", strength, "")], x=-1000, y=500)


def slab(m, x, y, entrees):
    """Nœud Substrate Slab ; entrees : liste de (entrée, expression, sortie)."""
    node = rg.add(m, unreal.MaterialExpressionSubstrateSlabBSDF, x, y)
    for entree, expression, sortie in entrees:
        rg.connect(expression, sortie, node, entree)
    return node


def metal_slab(m, s, color, metallic, rough, extra=()):
    """Slab opaque avec normale importée et gouttes du film ; branche aussi l'occlusion importée."""
    conversion = rg.add(m, unreal.MaterialExpressionSubstrateMetalnessToDiffuseAlbedoF0, -350, -400)
    rg.connect(color, "", conversion, "BaseColor")
    rg.connect(s.uncovered(metallic, -300), "", conversion, "Metallic")
    normal = s.normal(texture(m, "NormalTexture", NORMALE, -900))
    occlusion = texture(m, "OcclusionTexture", BLANC, -1100)
    # Habitacle : reflets indirects (ciel, Lumen) × CabinReflection = visual.cabinLighting.reflectionIntensity, comme l'intensité
    # de la sonde Godot ; l'ambiance diffuse vient de CabinAmbient. 1 (défaut) hors habitacle.
    reflection = scalar(m, "CabinReflection", 1.0, 2700)
    occlusion_out = rg.custom(m, "return O * R;", FLOAT1, [("O", occlusion, "R"), ("R", reflection, "")], x=-700, y=-1100)
    rg.connect_property(occlusion_out, "", unreal.MaterialProperty.MP_AMBIENT_OCCLUSION)
    entrees = [("Diffuse Albedo", conversion, "DiffuseAlbedo"), ("F0", conversion, "F0"), ("Roughness", rough, ""), ("Normal", normal, "")]
    # Émission propre (disque, garniture) + ambiance de l'habitacle.
    emissive = s.cabin_ambient(conversion, occlusion)
    autres = []
    for entree, expression, sortie in extra:
        if entree == "Emissive Color":
            emissive = rg.custom(m, "return E + A;", FLOAT3, [("E", expression, sortie), ("A", emissive, "")], x=-150, y=2600)
        else:
            autres.append((entree, expression, sortie))
    return slab(m, 0, -200, entrees + autres + [("Emissive Color", emissive, "")])


def clear_coat(m, surface, base):
    """Couche verticale fine : vernis de rugosité 0,03, IOR 1,5, épaisseur 0,05 mm (0,005 cm)."""
    f0 = surface.uncovered(constant(m, 0.04, 500), 500)
    albedo = constant(m, 0.0, 600)
    rough = surface.coat_rough(scalar(m, "CoatRoughness", 0.03, -1300), 700)
    transmittance = constant(m, 0.99, 900)
    thickness = constant(m, 0.005, 1000)
    mfp = rg.add(m, unreal.MaterialExpressionSubstrateTransmittanceToMFP, -350, 900)
    rg.connect(transmittance, "", mfp, "TransmittanceColor")
    rg.connect(thickness, "", mfp, "Thickness")
    # Les gouttes sont sur le vernis : sa normale porte aussi leur décalage.
    top = slab(m, 0, 600, [("Diffuse Albedo", albedo, ""), ("F0", f0, ""), ("Roughness", rough, ""), ("SSS MFP", mfp, "MFP"),
                           ("Normal", surface.normal(y=800), "")])
    layer = rg.add(m, unreal.MaterialExpressionSubstrateVerticalLayering, 300, 200)
    rg.connect(top, "", layer, "Top")
    rg.connect(base, "", layer, "Bottom")
    rg.connect(mfp, "Thickness", layer, "Top Thickness")
    return layer


def front(node):
    rg.connect_property(node, "", unreal.MaterialProperty.MP_FRONT_MATERIAL)


def build_paint(m, s):
    color = s.color(base_color(m), -600)
    rough = s.rough(scalar(m, "BaseRoughness", 0.35, 0), 0)
    density = scalar(m, "FlakeDensity", 0.6, 200)
    size = scalar(m, "FlakeSize", 0.001, 300)
    coords = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1400, 200)
    # 1 = aucune paillette. Comme Godot (CarSurface.gdshaderinc, flakes) : cellules de 1/900 m, paillettes effacées quand
    # un pixel couvre plusieurs cellules ; sinon la brillance clairsemée et sa réflectivité réduite (F0 · densité) assombrissent.
    glint_density = rg.custom(m, """float loin = smoothstep(0.4, 1.0, Px * 9.0);
return lerp(lerp(D, 1.0, loin), 1.0, saturate(Dirt));""", FLOAT1,
                              [("D", density, ""), ("Dirt", s.dirt, ""), ("Px", s.footprint, "")], x=-700, y=200)
    glint_uv = rg.custom(m, "return UV / max(Size, 0.0001);", FLOAT2, [("UV", coords, ""), ("Size", size, "")], x=-700, y=300)
    base = metal_slab(m, s, color, constant(m, 1.0, -100), rough, [("Glint Density", glint_density, ""), ("Glint UVs", glint_uv, "")])
    front(clear_coat(m, s, base))


def build_carbon(m, s):
    metallic, roughness = metallic_roughness(m, 0.0, 0.35)
    base = metal_slab(m, s, s.color(base_color(m), -600), metallic, s.rough(roughness, 0),
                      [("Anisotropy", scalar(m, "Anisotropy", 0.6, -1500), "")])
    front(clear_coat(m, s, base))


def build_metal(m, s):
    rough = s.rough(scalar(m, "BaseRoughness", 0.25, 0), 0)
    front(metal_slab(m, s, s.color(base_color(m), -600), constant(m, 1.0, -100), rough))


def build_rim(m, s):
    dust = scalar(m, "BrakeDust", 0.0, 400)
    dusty = rg.custom(m, "return lerp(C, float3(0.12, 0.11, 0.1), saturate(Dust) * 0.7);", FLOAT3,
                      [("C", base_color(m), ""), ("Dust", dust, "")], x=-850, y=-500)
    dusty_rough = rg.custom(m, "return lerp(R, 0.7, saturate(Dust) * 0.7);", FLOAT1,
                            [("R", scalar(m, "BaseRoughness", 0.2, 0), ""), ("Dust", dust, "")], x=-850, y=0)
    front(metal_slab(m, s, s.color(dusty, -600), constant(m, 1.0, -100), s.rough(dusty_rough, 0)))


def build_disc(m, s):
    glow = vector(m, "GlowColor", (0, 0, 0), 400)
    energy = scalar(m, "GlowEnergy", 0.0, 600)
    emissive = rg.custom(m, "return C * E;", FLOAT3, [("C", glow, ""), ("E", energy, "")], x=-700, y=500)
    rough = s.rough(scalar(m, "BaseRoughness", 0.35, 0), 0)
    front(metal_slab(m, s, s.color(base_color(m), -600), constant(m, 1.0, -100), rough, [("Emissive Color", emissive, "")]))


def build_trim(m, s):
    metallic, roughness = metallic_roughness(m, 0.0, 0.6)
    front(metal_slab(m, s, s.color(base_color(m), -600), metallic, s.rough(roughness, 0), [("Emissive Color", emission(m), "")]))


def build_soft_trim(m, s):
    """Garniture déformable du harnais et du filet (plan 53, contrat-habitacle.md ; VehicleHarness.cs, VehicleWindowNet.cs) :
    M_RgCarTrim, deux faces, sommets déplacés selon leur position locale (cm ; z = y glTF, y = z glTF). SoftNet = 0, harnais :
    SoftOffset (monde, cm) pondéré par la hauteur. SoftNet = 1, filet : bosse nulle au bord de la boîte SoftBox (min y, z ;
    taille R, G puis B, A), SoftOffset plus l'ondulation SoftRipple (monde, cm) le long du filet. Paramètres nuls : au repos."""
    build_trim(m, s)
    m.set_editor_property("two_sided", True)
    m.set_editor_property("max_world_position_offset_displacement", 20.0)
    position = rg.add(m, unreal.MaterialExpressionPreSkinnedPosition, -900, 2900)
    box = vector(m, "SoftBox", (0, 0, 1), 3000)
    offset = rg.custom(m, """if (Net < 0.5) return Offset * smoothstep(HMin + HRange * 0.3, HMin + HRange * 0.95, P.z);
float2 uv = saturate((P.yz - Box.xy) / max(float2(Box.z, BoxW), 1e-3));
float bump = sin(3.14159265 * uv.x) * sin(3.14159265 * uv.y);
bump = bump * bump * (3.0 - 2.0 * bump);
float wave = sin(6.2831853 * 2.5 * uv.x + 1.7 * uv.y);
return (Offset + Ripple * wave) * bump;""", FLOAT3,
                       [("P", position, ""), ("Box", box, ""), ("BoxW", box, "A"), ("Net", scalar(m, "SoftNet", 0.0, 3200), ""),
                        ("HMin", scalar(m, "SoftHeightMin", 0.0, 3300), ""), ("HRange", scalar(m, "SoftHeightRange", 1.0, 3400), ""),
                        ("Offset", vector(m, "SoftOffset", (0, 0, 0), 3500), ""), ("Ripple", vector(m, "SoftRipple", (0, 0, 0), 3700), "")],
                       x=-300, y=3000)
    rg.connect_property(offset, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)


def build_tire(m, s):
    """Pneu déformable (plan 71, prompt 05 ; VehicleTireDeformation.cs et TireDeformation.gdshader, mêmes étapes dans le même ordre).

    Sommets déplacés selon leur position locale (PreSkinnedPosition, unités locales du maillage) : repère de roue TireCenter, TireAxle (vers la
    gauche du véhicule), TireForward, TireDown (unitaires, repère local) ; TireShape = écrasement radial, décalage latéral, longitudinal, inclinaison ;
    TireGeometry = R, Rb, W, kb ; TireControl = actif (0 ou 1), cInf. Tout en unités locales : l'exécution convertit les mètres publiés par l'hôte.
    TyreWear01 assombrit l'albédo (jusqu'à -15 %), TyreTempC rend la gomme chaude plus brillante (rugosité x 0,8 entre 60 et 100 degrés).
    Contrôle à 0 : aucun déplacement (pneu au repos)."""
    metallic, roughness = metallic_roughness(m, 0.0, 0.9)
    wear = scalar(m, "TyreWear01", 0.0, 3800)
    temperature = scalar(m, "TyreTempC", 0.0, 3900)
    tinted = rg.custom(m, "return C * (1.0 - 0.15 * saturate(W));", FLOAT3, [("C", base_color(m), ""), ("W", wear, "")], x=-850, y=-500)
    glossy = rg.custom(m, "return R * lerp(1.0, 0.8, smoothstep(60.0, 100.0, T));", FLOAT1,
                       [("R", roughness, ""), ("T", temperature, "")], x=-850, y=200)
    front(metal_slab(m, s, s.color(tinted, -600), metallic, s.rough(glossy, 0)))
    m.set_editor_property("two_sided", True)
    m.set_editor_property("max_world_position_offset_displacement", 30.0)
    position = rg.add(m, unreal.MaterialExpressionPreSkinnedPosition, -900, 4000)
    shape = vector(m, "TireShape", (0, 0, 0), 4100)
    geometry = vector(m, "TireGeometry", (35, 23, 15), 4300)
    control = vector(m, "TireControl", (0, 0, 0), 4500)
    local = rg.custom(m, """if (Control.x < 0.5) return float3(0.0, 0.0, 0.0);
float delta = Shape.x, vy = Shape.y, vx = Shape.z, phi = ShapeW;
float R = Geo.x, Rb = Geo.y, W = Geo.z, kb = GeoW;
float cInf = Control.y;
float3 q = P - Center;
float a = dot(q, Axle);
float f = dot(q, Forward);
float d = dot(q, Down);
float rho = sqrt(f * f + d * d);
if (rho <= Rb || rho < 1e-6) return float3(0.0, 0.0, 0.0);
float s = saturate((rho - Rb) / max(R - Rb, 1e-6));
float wr = s * s * (3.0 - 2.0 * s);
float cosTheta = d / rho;
float wc = smoothstep(cInf, 1.0, cosTheta);
float tanPhi = tan(phi);
float t = 0.5 * (delta + W * abs(tanPhi));
float h = R - delta - t * 0.5 - a * tanPhi;
float e = d - h;
float c = (t < 1e-6) ? max(e, 0.0) : (e >= t ? e - t * 0.5 : (e > 0.0 ? e * e / (2.0 * t) : 0.0));
float dPrime = d - c;
float cTheta = max(0.0, R * cosTheta - (R - delta));
float aPrime = a + sign(a) * kb * cTheta * sin(3.14159265 * s);
aPrime += vy * wr * wc;
float fPrime = f + vx * wr * wc;
return Center + Axle * aPrime + Forward * fPrime + Down * dPrime - P;""", FLOAT3,
                     [("P", position, ""), ("Center", vector(m, "TireCenter", (0, 0, 0), 3950), ""), ("Axle", vector(m, "TireAxle", (0, 1, 0), 4000), ""),
                      ("Forward", vector(m, "TireForward", (1, 0, 0), 4050), ""), ("Down", vector(m, "TireDown", (0, 0, -1), 4075), ""),
                      ("Shape", shape, ""), ("ShapeW", shape, "A"), ("Geo", geometry, ""), ("GeoW", geometry, "A"), ("Control", control, "")],
                     x=-300, y=4000)
    world = rg.add(m, unreal.MaterialExpressionTransform, -100, 4000)
    world.set_editor_property("transform_source_type", unreal.MaterialVectorCoordTransformSource.TRANSFORMSOURCE_LOCAL)
    world.set_editor_property("transform_type", unreal.MaterialVectorCoordTransform.TRANSFORM_WORLD)
    rg.connect(local, "", world, "")
    rg.connect_property(world, "", unreal.MaterialProperty.MP_WORLD_POSITION_OFFSET)


def build_glass(m, s, emissive=False):
    """Surface fine translucide : teinte transmise, opacité 0,15 portée à 0,55 par la saleté."""
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT_COLORED_TRANSMITTANCE)
    m.set_editor_property("is_thin_surface", True)
    # Vitre fine, sans réfraction (comme Godot) : l'IOR tiré de F0 décalerait la scène vue à travers.
    m.set_editor_property("refraction_method", unreal.RefractionMode.RM_NONE)
    m.set_editor_property("translucency_lighting_mode", unreal.TranslucencyLightingMode.TLM_SURFACE_PER_PIXEL_LIGHTING)
    tint = vector(m, "Tint", (0.92, 0.95, 0.95), -900)
    opacity = scalar(m, "Opacity", 0.15, -1100)
    cover = rg.custom(m, "return saturate(max(O, saturate(Dirt) * 0.55));", FLOAT1,
                      [("O", opacity, ""), ("Dirt", s.dirt, "")], x=-700, y=-900)
    color = s.color(base_color(m), -600, darken=False, dirt_weight=0.6)
    diffuse = rg.custom(m, "return C * A;", FLOAT3, [("C", color, ""), ("A", cover, "")], x=-350, y=-600)
    transmitted = rg.custom(m, "return T * (1.0 - A);", FLOAT3, [("T", tint, ""), ("A", cover, "")], x=-700, y=-750)
    mfp = rg.add(m, unreal.MaterialExpressionSubstrateTransmittanceToMFP, -350, -750)
    rg.connect(transmitted, "", mfp, "TransmittanceColor")
    f0 = rg.custom(m, "float r = (Ior - 1.0) / (Ior + 1.0); return r * r;", FLOAT1,
                   [("Ior", scalar(m, "IOR", 1.52, -1300), "")], x=-700, y=-300)
    normal = s.normal(texture(m, "NormalTexture", NORMALE, -100), y=-100)
    rough = s.rough(scalar(m, "BaseRoughness", 0.02, 100), 100, dirt_dry=0.6, dirt_wet=0.6, halving=0.0)
    entrees = [("Diffuse Albedo", diffuse, ""), ("F0", f0, ""), ("Roughness", rough, ""), ("Normal", normal, ""), ("SSS MFP", mfp, "MFP")]
    if emissive:
        entrees.append(("Emissive Color", emission(m), ""))
    # Couverture : Substrate ignore l'opacité classique ; sans poids, la vitre couvrait tout et masquait la piste en vue intérieure.
    weight = rg.add(m, unreal.MaterialExpressionSubstrateWeight, 300, -200)
    rg.connect(slab(m, 0, -200, entrees), "", weight, "A")
    rg.connect(cover, "", weight, "Weight")
    front(weight)


MAITRES = (
    ("M_RgCarPaint", build_paint, ("BaseColorTexture", "NormalTexture", "BaseColor", "FlakeDensity", "FlakeSize")),
    ("M_RgCarCarbon", build_carbon, ("BaseColorTexture", "NormalTexture", "MetallicRoughnessTexture", "Anisotropy")),
    ("M_RgCarMetal", build_metal, ("BaseColorTexture", "BaseColor")),
    ("M_RgCarRim", build_rim, ("BaseColorTexture", "BrakeDust")),
    ("M_RgCarDisc", build_disc, ("BaseColorTexture", "GlowColor", "GlowEnergy")),
    ("M_RgCarGlass", build_glass, ("Tint", "Opacity", "IOR")),
    ("M_RgCarLens", lambda m, s: build_glass(m, s, emissive=True), ("Tint", "Opacity", "EmissiveTexture", "EmissiveFactor")),
    ("M_RgCarTrim", build_trim, ("BaseColorTexture", "MetallicRoughnessTexture", "RoughnessFactor", "EmissiveTexture")),
    ("M_RgCarTrimSoft", build_soft_trim, ("BaseColorTexture", "SoftNet", "SoftHeightMin", "SoftHeightRange", "SoftBox", "SoftOffset",
                                         "SoftRipple")),
    ("M_RgCarTire", build_tire, ("BaseColorTexture", "MetallicRoughnessTexture", "TireCenter", "TireAxle", "TireForward", "TireDown",
                                 "TireShape", "TireGeometry", "TireControl", "TyreWear01", "TyreTempC")),
)


def verify(name, attendus):
    m = unreal.EditorAssetLibrary.load_asset(f"{DOSSIER}/{name}")
    if m is None:
        rg.log(f"{name} erreur : introuvable au rechargement")
        return False
    noms = set()
    for lst in (MEL.get_texture_parameter_names(m), MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)):
        noms.update(str(n) for n in lst)
    opaque = name not in ("M_RgCarGlass", "M_RgCarLens")
    manquants = [n for n in ("Dirt", "Wet", "FilmTex") + (("CabinAmbient", "CabinReflection") if opaque else ()) + attendus if n not in noms]
    # recompile_material ne lève pas d'exception : zéro instruction signale des shaders absents (échec ou commandlet sans rendu).
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{name} instructions={instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants and instructions > 0


def build_water_film_step():
    """Un pas du film d'eau (portage de WaterFilmStep.gdshader) : lit PrevFilm, écrit l'épaisseur 0-1. Gains 0,25 / 0,6 / 0,15."""
    nom = "M_RgCarWaterFilmStep"
    # Surface non éclairée : sortie émissive écrite telle quelle dans la cible de rendu.
    m = rg.create_material(nom, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    prev = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -900, -300)
    prev.set_editor_property("parameter_name", "PrevFilm")
    prev.set_editor_property("texture", unreal.load_asset(NOIR))
    rain = scalar(m, "Rain", 0.0, 0)
    accel = vector(m, "Accel", (0, 0, 0), 200)
    dt = scalar(m, "Dt", 0.0166, 400)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -900, 600)
    step = rg.custom(m, """// v = 0 avant, u = 0 gauche ; Accel : x latérale (droite), y longitudinale (avant), m/s².
float2 p = UV - 0.6 * Dt * float2(-Accel.x, Accel.y);
const float t = 1.0 / 256.0;
float film = Texture2DSampleLevel(Prev, PrevSampler, p, 0).r;
float avg = 0.25 * (Texture2DSampleLevel(Prev, PrevSampler, p + float2(t, 0), 0).r + Texture2DSampleLevel(Prev, PrevSampler, p - float2(t, 0), 0).r
    + Texture2DSampleLevel(Prev, PrevSampler, p + float2(0, t), 0).r + Texture2DSampleLevel(Prev, PrevSampler, p - float2(0, t), 0).r);
film = lerp(film, avg, 0.15);
if (film < 0.0008) film *= pow(0.97, Dt);
film += saturate(Rain) * 0.25 * Dt;
return saturate(film);""", FLOAT1,
                     [("Prev", prev, ""), ("UV", uv, ""), ("Accel", accel, ""), ("Dt", dt, ""), ("Rain", rain, "")], x=-350, y=0)
    rg.connect_property(step, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    if not rg.finish(m):
        return False
    noms = {str(n) for lst in (MEL.get_texture_parameter_names(m), MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)) for n in lst}
    manquants = [n for n in ("PrevFilm", "Rain", "Accel", "Dt") if n not in noms]
    rg.log(f"{nom} instructions={MEL.get_statistics(m).num_pixel_shader_instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants


def build_windscreen_drop():
    """Goutte du pare-brise dessinée sur un triangle de canevas (WindscreenDrops.gdshader) : calotte d'angle de contact 60°.
    R, G : pente de la hauteur (x droite, y haut de la vitre) codée 0,5 + pente / 4 (au plus tan 60° au bord) ; B : masque.
    La pente d'une calotte ne dépend pas de son rayon : elle remplace la hauteur en mm et ses différences finies de Godot."""
    nom = "M_RgWindscreenDrop"
    m = rg.create_material(nom, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_MASKED)
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    m.set_editor_property("two_sided", True)
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -900, 0)
    color = rg.custom(m, """float2 d = (UV - 0.5) * 2.0;
float h = sqrt(max(1.3333333 - dot(d, d), 0.3333333));   // 1 / sin2(60°)
return float3(0.5 - 0.25 * d.x / h, 0.5 + 0.25 * d.y / h, 1.0);""", FLOAT3, [("UV", uv, "")], x=-500, y=0)
    inside = rg.custom(m, "float2 d = (UV - 0.5) * 2.0; return step(dot(d, d), 1.0);", FLOAT1, [("UV", uv, "")], x=-500, y=300)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    rg.connect_property(inside, "", unreal.MaterialProperty.MP_OPACITY_MASK)
    if not rg.finish(m):
        return False
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{nom} instructions={instructions}")
    return instructions > 0


def build_windscreen():
    """Eau sur le pare-brise, matériau de superposition du verre (WindscreenGlass.gdshader) : la pente des gouttes (DropTex) réfracte
    la scène, le film (WaterFilmTex, µm) la brouille. Écart à Godot : le haut de chaque goutte renvoie un peu de ciel (SkyGlint,
    luminance affichée), sans quoi les gouttes disparaissent devant l'habitacle sombre vu de l'extérieur. u, v : affines dans la position locale du maillage (UPlane, VPlane).
    Debug = 1 : damier de 10 cm, rouge croissant vers la droite de la vitre, vert vers le haut. Debug = 2 : gouttes seules (masque
    blanc sur la scène assombrie), pour juger leur taille et l'essuyage."""
    nom = "M_RgWindscreen"
    m = rg.create_material(nom, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    m.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    m.set_editor_property("two_sided", True)
    world = rg.add(m, unreal.MaterialExpressionWorldPosition, -1900, 0)
    world.set_editor_property("world_position_shader_offset", unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    local = rg.add(m, unreal.MaterialExpressionTransformPosition, -1700, 0)
    local.set_editor_property("transform_source_type", unreal.MaterialPositionTransformSource.TRANSFORMPOSSOURCE_WORLD)
    local.set_editor_property("transform_type", unreal.MaterialPositionTransformSource.TRANSFORMPOSSOURCE_LOCAL)
    rg.connect(world, "", local, "")
    planes = []
    for order, (name, default) in enumerate((("UPlane", (0.0, 0.007, 0.0, 0.5)), ("VPlane", (0.0, 0.0, -0.012, 0.5)))):
        planes.append(vector(m, name, default[:3], 200 + 200 * order))
        planes[-1].set_editor_property("default_value", unreal.LinearColor(*default))
    uv = rg.custom(m, "return float2(dot(P, U) + Uw, dot(P, V) + Vw);", FLOAT2,
                   [("P", local, ""), ("U", planes[0], ""), ("Uw", planes[0], "A"), ("V", planes[1], ""), ("Vw", planes[1], "A")], x=-1400, y=0)
    drop = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1400, 300)
    drop.set_editor_property("parameter_name", "DropTex")
    drop.set_editor_property("texture", unreal.load_asset(NOIR))
    film = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1400, 500)
    film.set_editor_property("parameter_name", "WaterFilmTex")
    film.set_editor_property("texture", unreal.load_asset(NOIR))
    # x, y : normale de la goutte ; z : masque ; w : film 0-1.
    water = rg.custom(m, """if (any(UV < 0.0) || any(UV > 1.0)) return float4(0.0, 0.0, 0.0, 0.0);
float3 d = Texture2DSampleLevel(Drop, DropSampler, UV, 0).rgb;
float mask = saturate(d.b);
float2 slope = mask > 0.001 ? (d.rg - 0.5) * 4.0 : float2(0.0, 0.0);
float3 n = normalize(float3(-slope, 1.0));
float f = saturate(Texture2DSampleLevel(Film, FilmSampler, UV, 0).r / FilmFullUm);
return float4(n.xy, mask, f);""", unreal.CustomMaterialOutputType.CMOT_FLOAT4,
                      [("UV", uv, ""), ("Drop", drop, ""), ("Film", film, ""), ("FilmFullUm", scalar(m, "FilmFullUm", 40.0, 700), "")], x=-1100, y=300)
    refraction = scalar(m, "Refraction", 0.015, 800)
    blur = scalar(m, "FilmBlur", 0.004, 900)
    # Cinq lectures de la scène : au point réfracté, puis autour (flou du film, textureLod de Godot).
    samples = []
    for order, (dx, dy) in enumerate(((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1))):
        offset = rg.custom(m, f"return W.xy * Refraction * W.z + float2({dx}.0, {dy}.0 * 1.7778) * Blur * W.w * (1.0 - W.z);", FLOAT2,
                           [("W", water, ""), ("Refraction", refraction, ""), ("Blur", blur, "")], x=-800, y=900 + 150 * order)
        sample = rg.add(m, unreal.MaterialExpressionSceneColor, -600, 900 + 150 * order)
        sample.set_editor_property("input_mode", unreal.MaterialSceneAttributeInputMode.OFFSET_FRACTION)
        rg.connect(offset, "", sample, "")
        samples.append(sample)
    debug = scalar(m, "Debug", 0.0, 1800)
    exposure = rg.add(m, unreal.MaterialExpressionEyeAdaptation, -600, 1900)
    size = vector(m, "GlassSize", (1.4, 0.8, 0.0), 2000)
    color = rg.custom(m, """float3 c = 0.4 * S0 + 0.15 * (S1 + S2 + S3 + S4);
float nz = sqrt(saturate(1.0 - dot(W.xy, W.xy)));
c *= 1.0 - 0.6 * (1.0 - nz) * W.z;   // bord de goutte plus sombre (réflexion totale)
c += SkyGlint * W.z * saturate(W.y + 0.25) / max(Exposure, 1e-8);
if (Debug < 0.5) return c;
if (Debug > 1.5) return lerp(c * 0.35, float3(1.0, 1.0, 1.0) / max(Exposure, 1e-8), W.z);
float2 cell = floor(float2(UV.x, 1.0 - UV.y) * Size.xy * 10.0);
float k = fmod(cell.x + cell.y, 2.0) > 0.5 ? 1.0 : 0.15;
return float3(saturate(UV.x), saturate(1.0 - UV.y), 0.2) * k / max(Exposure, 1e-8);""", FLOAT3,
                      [("W", water, "")] + [(f"S{i}", s, "") for i, s in enumerate(samples)]
                      + [("Debug", debug, ""), ("UV", uv, ""), ("Size", size, ""), ("Exposure", exposure, ""),
                         ("SkyGlint", scalar(m, "SkyGlint", 0.35, 2100), "")], x=-300, y=900)
    opacity = rg.custom(m, """if (Debug > 0.5) return all(UV >= 0.0) && all(UV <= 1.0) ? (Debug > 1.5 ? 1.0 : 0.75) : 0.0;
return max(W.z, 0.6 * W.w);""", FLOAT1, [("W", water, ""), ("UV", uv, ""), ("Debug", debug, "")], x=-300, y=1500)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    rg.connect_property(opacity, "", unreal.MaterialProperty.MP_OPACITY)
    if not rg.finish(m):
        return False
    noms = {str(n) for lst in (MEL.get_texture_parameter_names(m), MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)) for n in lst}
    manquants = [n for n in ("UPlane", "VPlane", "GlassSize", "DropTex", "WaterFilmTex", "Debug") if n not in noms]
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{nom} instructions={instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants and instructions > 0


def build_mirror():
    """Rétroviseur (plan 53, contrat-habitacle.md) : la cible de capture est émise (ramenée à la luminance de scène), glace noire
    de rugosité 0, légère vignette. UV reprojetés depuis la position locale du maillage : reflet (Screen = 0) par la perspective de
    la caméra à l'œil réfléchi (EyeLocal, axes M^T, Bounds à la profondeur 1), le retournement du miroir en découle ; écran de caméra
    arrière (Screen = 1) : projection plane autour du centre de la glace, image retournée (portage de ScreenShader)."""
    nom = "M_RgMirror"
    m = rg.create_material(nom, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
    m.set_editor_property("two_sided", True)
    try:
        m.set_editor_property("has_pixel_animation", True)   # TSR : l'image bouge sur une surface immobile
    except Exception as e:  # noqa: BLE001
        rg.log(f"{nom} sans has_pixel_animation : {e}")
    world = rg.add(m, unreal.MaterialExpressionWorldPosition, -1900, 0)
    world.set_editor_property("world_position_shader_offset", unreal.WorldPositionIncludedOffsets.WPT_EXCLUDE_ALL_SHADER_OFFSETS)
    local = rg.add(m, unreal.MaterialExpressionTransformPosition, -1700, 0)
    local.set_editor_property("transform_source_type", unreal.MaterialPositionTransformSource.TRANSFORMPOSSOURCE_WORLD)
    local.set_editor_property("transform_type", unreal.MaterialPositionTransformSource.TRANSFORMPOSSOURCE_LOCAL)
    rg.connect(world, "", local, "")
    eye = vector(m, "EyeLocal", (0, 0, 0), 200)
    right = vector(m, "AxisRight", (0, 1, 0), 400)
    up = vector(m, "AxisUp", (0, 0, 1), 600)
    forward = vector(m, "AxisForward", (1, 0, 0), 800)
    bounds = vector(m, "Bounds", (-1, 1, -1), 1000)
    screen = scalar(m, "Screen", 0.0, 1200)
    luminance = scalar(m, "Luminance", 1.0, 1500)   # luminance de scène par unité de la cible (exposition manuelle de la capture)
    tex = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1400, 1300)
    tex.set_editor_property("parameter_name", "MirrorTex")
    tex.set_editor_property("texture", unreal.load_asset(NOIR))
    color = rg.custom(m, """float3 v = P - Eye;
float2 uv;
if (Screen < 0.5)
{
    float d = max(dot(v, F), 1e-4);
    uv = float2((dot(v, R) / d - B.x) / max(B.y - B.x, 1e-6), (Bw - dot(v, U) / d) / max(Bw - B.z, 1e-6));
}
else uv = float2(0.5 - 0.5 * dot(v, R), 0.5 - 0.5 * dot(v, U));
uv = saturate(uv);
float vignette = 1.0 - 0.25 * smoothstep(0.7, 1.4, length(uv * 2.0 - 1.0));
return max(Texture2DSampleLevel(Tex, TexSampler, uv, 0).rgb, 0.0) * Luminance * vignette;""", FLOAT3,
                      [("P", local, ""), ("Eye", eye, ""), ("R", right, ""), ("U", up, ""), ("F", forward, ""), ("B", bounds, ""),
                       ("Bw", bounds, "A"), ("Screen", screen, ""), ("Tex", tex, ""), ("Luminance", luminance, "")], x=-900, y=0)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    rg.connect_property(constant(m, 0.0, 600), "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(constant(m, 0.0, 700), "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(constant(m, 0.0, 800), "", unreal.MaterialProperty.MP_ROUGHNESS)
    if not rg.finish(m):
        return False
    noms = {str(n) for lst in (MEL.get_texture_parameter_names(m), MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)) for n in lst}
    manquants = [n for n in ("MirrorTex", "EyeLocal", "AxisRight", "AxisUp", "AxisForward", "Bounds", "Screen", "Luminance") if n not in noms]
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{nom} instructions={instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants and instructions > 0


def build_dash_screen():
    """Écran de bord (plan 53, contrat-habitacle.md, « Écrans ») : la toile (sRGB écrit tel quel dans une cible à gamma 1) est
    émise à Nits cd/m², sans reflet (écran « unshaded » de Godot). UV du maillage échangées si Transposed, puis
    (uv - UvOrigin) / UvSize ; noir hors de [0, 1]."""
    nom = "M_RgDashScreen"
    m = rg.create_material(nom, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
    m.set_editor_property("two_sided", True)
    try:
        m.set_editor_property("has_pixel_animation", True)   # TSR : l'image change sur une surface immobile
    except Exception as e:  # noqa: BLE001
        rg.log(f"{nom} sans has_pixel_animation : {e}")
    uv = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1700, 0)
    origin = vector(m, "UvOrigin", (0, 0, 0), 200)
    size = vector(m, "UvSize", (1, 1, 0), 400)
    transposed = scalar(m, "Transposed", 0.0, 600)
    nits = scalar(m, "Nits", 250.0, 800)
    tex = rg.add(m, unreal.MaterialExpressionTextureObjectParameter, -1400, 1000)
    tex.set_editor_property("parameter_name", "ScreenTex")
    tex.set_editor_property("texture", unreal.load_asset(NOIR))
    color = rg.custom(m, """float2 uv = Transposed > 0.5 ? UV.yx : UV;
float2 p = (uv - O) / S;
float2 s = saturate(p);
float3 c = Texture2DSample(Tex, TexSampler, s).rgb;
c = lerp(c / 12.92, pow(max(c + 0.055, 0.0) / 1.055, 2.4), step(0.04045, c));
return all(p == s) ? c * Nits : float3(0.0, 0.0, 0.0);""", FLOAT3,
                      [("UV", uv, ""), ("O", origin, ""), ("S", size, ""), ("Transposed", transposed, ""), ("Tex", tex, ""),
                       ("Nits", nits, "")], x=-900, y=0)
    rg.connect_property(color, "", unreal.MaterialProperty.MP_EMISSIVE_COLOR)
    rg.connect_property(constant(m, 0.0, 600), "", unreal.MaterialProperty.MP_BASE_COLOR)
    rg.connect_property(constant(m, 0.0, 700), "", unreal.MaterialProperty.MP_SPECULAR)
    rg.connect_property(constant(m, 1.0, 800), "", unreal.MaterialProperty.MP_ROUGHNESS)
    if not rg.finish(m):
        return False
    noms = {str(n) for lst in (MEL.get_texture_parameter_names(m), MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)) for n in lst}
    manquants = [n for n in ("ScreenTex", "UvOrigin", "UvSize", "Transposed", "Nits") if n not in noms]
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{nom} instructions={instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants and instructions > 0


def build_all():
    ok = build_water_film_step()
    ok = build_mirror() and ok
    ok = build_dash_screen() and ok
    ok = build_windscreen_drop() and ok
    ok = build_windscreen() and ok
    for name, build, attendus in MAITRES:
        m = rg.create_material(name, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
        build(m, Surface(m))
        # Panneaux deformables (maillages squelettiques a cibles dmg_*) : sans ces drapeaux, repli sur le materiau par defaut en jeu.
        m.set_editor_property("used_with_skeletal_mesh", True)
        m.set_editor_property("used_with_morph_targets", True)
        ok = rg.finish(m) and verify(name, attendus) and ok
    return ok
