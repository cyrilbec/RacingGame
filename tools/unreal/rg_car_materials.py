"""Maîtres Substrate de la voiture, un par rôle (docs/plans/50-unreal-carrosserie/contrat-carrosserie.md). Journal : lignes RG_MATERIAL.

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
        relative = rg.add(m, unreal.MaterialExpressionSubtract, -1550, 1900)
        rg.connect(position, "", relative, "A")
        rg.connect(origin, "", relative, "B")
        normal = rg.add(m, unreal.MaterialExpressionVertexNormalWS, -1700, 2100)
        uv = rg.custom(m, "return float2(0.5 + dot(Rel, Right) / 210.0, 0.5 - dot(Rel, Fwd) / 480.0);", FLOAT2,
                       [("Rel", relative, ""), ("Right", right, ""), ("Fwd", forward, "")], x=-1550, y=1500)
        sample = texture(m, "FilmTex", NOIR, 1300, uv)
        self.film = rg.custom(m, """float dedans = step(0.0, UV.x) * step(UV.x, 1.0) * step(0.0, UV.y) * step(UV.y, 1.0);
return smoothstep(0.02, 0.15, H) * dedans * step(0.2, dot(N, Up));""", FLOAT1,
                              [("H", sample, "R"), ("UV", uv, ""), ("N", normal, ""), ("Up", up, "")], x=-1100, y=1500)

    def color(self, source, y, darken=True):
        code = "float3 c = lerp(C, float3(0.23, 0.2, 0.16), saturate(Dirt) * 0.6);\n"
        code += "return c * (1.0 - 0.25 * Film);" if darken else "return c;"
        entrees = [("C", source, ""), ("Dirt", self.dirt, "")]
        if darken:
            entrees.append(("Film", self.film, ""))
        return rg.custom(self.m, code, FLOAT3, entrees, x=-700, y=y)

    def rough(self, source, y):
        return rg.custom(self.m, "return lerp(lerp(R, 0.8, saturate(Dirt)), 0.05, saturate(max(Wet, Film)));", FLOAT1,
                         [("R", source, ""), ("Dirt", self.dirt, ""), ("Wet", self.wet, ""), ("Film", self.film, "")], x=-700, y=y)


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


def metal_slab(m, color, metallic, rough, extra=()):
    """Slab opaque avec normale importée ; branche aussi l'occlusion importée."""
    conversion = rg.add(m, unreal.MaterialExpressionSubstrateMetalnessToDiffuseAlbedoF0, -350, -400)
    rg.connect(color, "", conversion, "BaseColor")
    rg.connect(metallic, "", conversion, "Metallic")
    normal = texture(m, "NormalTexture", NORMALE, -900)
    occlusion = texture(m, "OcclusionTexture", BLANC, -1100)
    rg.connect_property(occlusion, "R", unreal.MaterialProperty.MP_AMBIENT_OCCLUSION)
    entrees = [("Diffuse Albedo", conversion, "DiffuseAlbedo"), ("F0", conversion, "F0"), ("Roughness", rough, ""), ("Normal", normal, "RGB")]
    return slab(m, 0, -200, entrees + list(extra))


def clear_coat(m, surface, base):
    """Couche verticale fine : vernis de rugosité 0,03, IOR 1,5, épaisseur 0,05 mm (0,005 cm)."""
    f0 = constant(m, 0.04, 500)
    albedo = constant(m, 0.0, 600)
    rough = surface.rough(scalar(m, "CoatRoughness", 0.03, -1300), 700)
    transmittance = constant(m, 0.99, 900)
    thickness = constant(m, 0.005, 1000)
    mfp = rg.add(m, unreal.MaterialExpressionSubstrateTransmittanceToMFP, -350, 900)
    rg.connect(transmittance, "", mfp, "TransmittanceColor")
    rg.connect(thickness, "", mfp, "Thickness")
    top = slab(m, 0, 600, [("Diffuse Albedo", albedo, ""), ("F0", f0, ""), ("Roughness", rough, ""), ("SSS MFP", mfp, "MFP")])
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
    size = scalar(m, "FlakeSize", 0.1, 300)
    coords = rg.add(m, unreal.MaterialExpressionTextureCoordinate, -1400, 200)
    glint_density = rg.custom(m, "return lerp(D, 1.0, saturate(Dirt));", FLOAT1,  # 1 = aucune paillette
                              [("D", density, ""), ("Dirt", s.dirt, "")], x=-700, y=200)
    glint_uv = rg.custom(m, "return UV / max(Size, 0.0001);", FLOAT2, [("UV", coords, ""), ("Size", size, "")], x=-700, y=300)
    base = metal_slab(m, color, constant(m, 1.0, -100), rough, [("Glint Density", glint_density, ""), ("Glint UVs", glint_uv, "")])
    front(clear_coat(m, s, base))


def build_carbon(m, s):
    metallic, roughness = metallic_roughness(m, 0.0, 0.35)
    base = metal_slab(m, s.color(base_color(m), -600), metallic, s.rough(roughness, 0),
                      [("Anisotropy", scalar(m, "Anisotropy", 0.6, -1500), "")])
    front(clear_coat(m, s, base))


def build_metal(m, s):
    rough = s.rough(scalar(m, "BaseRoughness", 0.25, 0), 0)
    front(metal_slab(m, s.color(base_color(m), -600), constant(m, 1.0, -100), rough))


def build_rim(m, s):
    dust = scalar(m, "BrakeDust", 0.0, 400)
    dusty = rg.custom(m, "return lerp(C, float3(0.12, 0.11, 0.1), saturate(Dust) * 0.7);", FLOAT3,
                      [("C", base_color(m), ""), ("Dust", dust, "")], x=-850, y=-500)
    dusty_rough = rg.custom(m, "return lerp(R, 0.7, saturate(Dust) * 0.7);", FLOAT1,
                            [("R", scalar(m, "BaseRoughness", 0.2, 0), ""), ("Dust", dust, "")], x=-850, y=0)
    front(metal_slab(m, s.color(dusty, -600), constant(m, 1.0, -100), s.rough(dusty_rough, 0)))


def build_disc(m, s):
    glow = vector(m, "GlowColor", (0, 0, 0), 400)
    energy = scalar(m, "GlowEnergy", 0.0, 600)
    emissive = rg.custom(m, "return C * E;", FLOAT3, [("C", glow, ""), ("E", energy, "")], x=-700, y=500)
    rough = s.rough(scalar(m, "BaseRoughness", 0.35, 0), 0)
    front(metal_slab(m, s.color(base_color(m), -600), constant(m, 1.0, -100), rough, [("Emissive Color", emissive, "")]))


def build_trim(m, s):
    metallic, roughness = metallic_roughness(m, 0.0, 0.6)
    front(metal_slab(m, s.color(base_color(m), -600), metallic, s.rough(roughness, 0), [("Emissive Color", emission(m), "")]))


def build_glass(m, s, emissive=False):
    """Surface fine translucide : teinte transmise, opacité 0,15 portée à 0,55 par la saleté."""
    m.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT_COLORED_TRANSMITTANCE)
    m.set_editor_property("is_thin_surface", True)
    m.set_editor_property("translucency_lighting_mode", unreal.TranslucencyLightingMode.TLM_SURFACE_PER_PIXEL_LIGHTING)
    tint = vector(m, "Tint", (0.92, 0.95, 0.95), -900)
    opacity = scalar(m, "Opacity", 0.15, -1100)
    cover = rg.custom(m, "return saturate(max(O, saturate(Dirt) * 0.55));", FLOAT1,
                      [("O", opacity, ""), ("Dirt", s.dirt, "")], x=-700, y=-900)
    color = s.color(base_color(m), -600, darken=False)
    diffuse = rg.custom(m, "return C * A;", FLOAT3, [("C", color, ""), ("A", cover, "")], x=-350, y=-600)
    transmitted = rg.custom(m, "return T * (1.0 - A);", FLOAT3, [("T", tint, ""), ("A", cover, "")], x=-700, y=-750)
    mfp = rg.add(m, unreal.MaterialExpressionSubstrateTransmittanceToMFP, -350, -750)
    rg.connect(transmitted, "", mfp, "TransmittanceColor")
    f0 = rg.custom(m, "float r = (Ior - 1.0) / (Ior + 1.0); return r * r;", FLOAT1,
                   [("Ior", scalar(m, "IOR", 1.52, -1300), "")], x=-700, y=-300)
    normal = texture(m, "NormalTexture", NORMALE, -100)
    rough = s.rough(scalar(m, "BaseRoughness", 0.02, 100), 100)
    entrees = [("Diffuse Albedo", diffuse, ""), ("F0", f0, ""), ("Roughness", rough, ""), ("Normal", normal, "RGB"), ("SSS MFP", mfp, "MFP")]
    if emissive:
        entrees.append(("Emissive Color", emission(m), ""))
    front(slab(m, 0, -200, entrees))


MAITRES = (
    ("M_RgCarPaint", build_paint, ("BaseColorTexture", "NormalTexture", "BaseColor", "FlakeDensity", "FlakeSize")),
    ("M_RgCarCarbon", build_carbon, ("BaseColorTexture", "NormalTexture", "MetallicRoughnessTexture", "Anisotropy")),
    ("M_RgCarMetal", build_metal, ("BaseColorTexture", "BaseColor")),
    ("M_RgCarRim", build_rim, ("BaseColorTexture", "BrakeDust")),
    ("M_RgCarDisc", build_disc, ("BaseColorTexture", "GlowColor", "GlowEnergy")),
    ("M_RgCarGlass", build_glass, ("Tint", "Opacity", "IOR")),
    ("M_RgCarLens", lambda m, s: build_glass(m, s, emissive=True), ("Tint", "Opacity", "EmissiveTexture", "EmissiveFactor")),
    ("M_RgCarTrim", build_trim, ("BaseColorTexture", "MetallicRoughnessTexture", "RoughnessFactor", "EmissiveTexture")),
)


def verify(name, attendus):
    m = unreal.EditorAssetLibrary.load_asset(f"{DOSSIER}/{name}")
    if m is None:
        rg.log(f"{name} erreur : introuvable au rechargement")
        return False
    noms = set()
    for lst in (MEL.get_texture_parameter_names(m), MEL.get_vector_parameter_names(m), MEL.get_scalar_parameter_names(m)):
        noms.update(str(n) for n in lst)
    manquants = [n for n in ("Dirt", "Wet", "FilmTex") + attendus if n not in noms]
    # recompile_material ne lève pas d'exception : zéro instruction signale des shaders absents (échec ou commandlet sans rendu).
    instructions = MEL.get_statistics(m).num_pixel_shader_instructions
    rg.log(f"{name} instructions={instructions} manquants={','.join(manquants) or 'aucun'}")
    return not manquants and instructions > 0


def build_all():
    ok = True
    for name, build, attendus in MAITRES:
        m = rg.create_material(name, unreal.MaterialDomain.MD_SURFACE, DOSSIER)
        build(m, Surface(m))
        ok = rg.finish(m) and verify(name, attendus) and ok
    return ok
