extends RefCounted

# Reglages proposes par l'atelier image. Un reglage : key (chemin sous l'entree), label, min, max, step, value (valeur sans la cle ; null : celle du
# modele), tip ; kind "num" par defaut, sinon "int", "bool", "enum" (options) ou "vector" (labels). reload : lu au chargement du circuit seulement.
# Les bornes sont celles de l'interface ; le coeur ramene toute valeur lue a ses propres bornes.

static func num(key: Variant, label: String, low: float, high: float, step: float, value: Variant, tip := "") -> Dictionary:
	return {"key": key if key is Array else [key], "label": label, "kind": "num", "min": low, "max": high, "step": step, "value": value, "tip": tip}

static func whole(key: Variant, label: String, low: int, high: int, step: int, value: Variant, tip := "") -> Dictionary:
	return num(key, label, low, high, step, value, tip).merged({"kind": "int"}, true)

static func choice(key: Variant, label: String, options: Array, value: Variant, tip := "") -> Dictionary:
	return {"key": key if key is Array else [key], "label": label, "kind": "enum", "options": options, "value": value, "tip": tip}

static func flag(key: Variant, label: String, value: Variant, tip := "") -> Dictionary:
	return {"key": key if key is Array else [key], "label": label, "kind": "bool", "value": value, "tip": tip}

static func vector(key: Variant, label: String, labels: Array, low: float, high: float, step: float, value: Variant, tip := "") -> Dictionary:
	return num(key, label, low, high, step, value, tip).merged({"kind": "vector", "labels": labels}, true)

static func reload(setting: Dictionary) -> Dictionary:
	return setting.merged({"reload": true}, true)

static func tint(key: Variant = "tint") -> Dictionary:
	return vector(key, "Teinte", ["rouge", "vert", "bleu"], 0.5, 1.5, 0.01, [1.0, 1.0, 1.0], "Gain par canal ; 1 : inchangé")

static func image() -> Array:
	return [
		["Lumière", ["look"], [
			num("exposure", "Exposition", 0.5, 3.0, 0.01, null),
			num(["render", "godot", "exposureEv"], "Correction (EV)", -3.0, 3.0, 0.05, 0.0, "+1 : deux fois plus clair"),
			num(["render", "godot", "sunIntensity"], "Soleil", 0.0, 4.0, 0.02, 1.0, "Facteur sur la lumière directe"),
			num(["render", "godot", "ambientIntensity"], "Lumière ambiante", 0.0, 4.0, 0.02, 1.0, "Facteur sur la lumière dans les ombres"),
			num(["render", "godot", "skyLuminance"], "Éclat du ciel", 0.1, 10.0, 0.05, 1.0),
			num(["render", "godot", "fogDensity"], "Brume", 0.0, 10.0, 0.05, 1.0, "Facteur sur la densité de la brume"),
			num(["render", "godot", "glow"], "Halo des hautes lumières", 0.0, 4.0, 0.05, 1.0),
		]],
		["Couleur et tons", ["look", "render", "godot"], [
			num("saturation", "Saturation", 0.0, 2.0, 0.01, 1.0),
			num("warmth", "Froid / chaud", -1.0, 1.0, 0.01, 0.0),
			num("contrast", "Contraste", 0.5, 2.0, 0.01, 1.06),
			num("toneSlope", "Pente des tons", 0.3, 1.5, 0.01, 1.0),
			num("toneToe", "Noirs enfoncés", 0.0, 1.0, 0.01, 0.0),
			num("shadowContrast", "Contraste des ombres", 0.3, 1.5, 0.01, 1.0, "Sous 1 : ombres relevées"),
			num("vignette", "Vignettage", 0.0, 1.0, 0.01, null),
		]],
		["Ombres", ["look"], [
			num("ssaoIntensity", "Ombres d'ambiance", 0.0, 4.0, 0.05, null),
			num("contactShadows", "Ombres de contact", 0.0, 1.0, 0.02, 0.0),
			reload(whole("shadowAtlasHaut", "Finesse des ombres (Haut)", 4096, 8192, 1024, null)),
		]],
	]

static func nature() -> Array:
	return [
		["Herbe", ["vegetation", "grass"], tone()],
		["Sol sous l'herbe", ["ground"], [
			num("tint", "Variation de teinte", 0.0, 0.5, 0.01, 0.0),
			num("maxLuma", "Clarté maximale", 0.0, 2.0, 0.01, 0.0, "0 : sans limite"),
			num("backlight", "Reflet à contre-jour", 0.0, 1.0, 0.02, 0.0),
			reload(choice("style", "Style", ["Classic", "Varied"], "Classic")),
		]],
		["Arbres et feuillages", ["vegetation"], [
			num(["foliage", "gain"], "Clarté", 0.3, 1.5, 0.01, 1.0),
			num(["foliage", "saturation"], "Saturation", 0.0, 1.5, 0.01, 1.0),
			tint(["foliage", "tint"]),
			num("alphaCutoffFloor", "Finesse des feuilles", 0.0, 0.45, 0.01, 0.0, "Seuil de découpe : plus haut, feuillage plus ajouré"),
			reload(vector(["haut", "lodMeters"], "Distances de détail (Haut)", ["près", "moyen", "loin"], 5.0, 600.0, 5.0, null)),
			reload(whole(["haut", "shadowLod"], "Détail des ombres (Haut)", 0, 2, 1, null)),
		]],
	]

static func tone() -> Array:
	return [num("gain", "Clarté", 0.3, 1.5, 0.01, 1.0), num("saturation", "Saturation", 0.0, 1.5, 0.01, 1.0), tint()]

const LAYER_NAMES := {
	"RoadTone": "Teinte de route", "SlabTint": "Dalles de béton", "Streaks": "Coulures", "WallBlocks": "Murs en blocs", "SoilDetail": "Relief du sol",
}

# Calques acceptes par le shader d'une surface deja chargee.
const LAYERS_OF_SHADER := {
	"AcMultilayer": ["RoadTone", "SlabTint"], "RoadSurface": ["RoadTone"], "TrackSurface": ["Streaks", "WallBlocks"],
	"TrackSurfaceTwoSided": ["Streaks", "WallBlocks"], "SoilGround": ["SoilDetail"],
}

static func layer(kind: String) -> Array:
	var quality := choice("minQuality", "À partir de", ["Low", "Medium", "High", "Ultra"], "Low", "Qualité graphique minimale")
	match kind:
		"Streaks":
			return [num("strength", "Force", 0.0, 1.0, 0.01, 0.0), quality]
		"SlabTint":
			return [num("tint", "Écart entre dalles", 0.0, 0.5, 0.01, 0.0), vector("cells", "Dalles par texture", ["en largeur", "en longueur"], 1.0, 32.0, 1.0, [4.0, 4.0]), quality]
		"WallBlocks":
			return [num("albedoMax", "Clarté maximale", 0.0, 1.0, 0.01, 0.0), num("jointSpacing", "Écart des joints (m)", 0.0, 12.0, 0.1, 3.0),
				num("top", "Hauteur du mur (m)", 0.0, 6.0, 0.05, 1.05), num("wear", "Usure", 0.0, 2.0, 0.02, 1.0), quality]
		"SoilDetail":
			return [num("tile", "Répétition", 0.05, 8.0, 0.05, 0.5), num("relief", "Relief", 0.0, 0.15, 0.002, 0.03),
				num("pebble", "Cailloux", 0.0, 0.08, 0.001, null), num("tintScale", "Clarté", 0.2, 2.0, 0.01, 1.0), quality]
	return [num("albedo", "Clarté", 0.3, 1.5, 0.01, 1.0), num("saturation", "Saturation", 0.0, 1.5, 0.01, 1.0), tint(),
		num("roughness", "Rugosité minimale", 0.0, 1.0, 0.01, 0.0, "Sans effet sur les sols multicouches (ac_ml_…), qui ont la leur"), quality]

# Valeurs de depart d'un calque ajoute : visibles tout de suite, faciles a doser.
static func new_layer(kind: String, names: Array) -> Dictionary:
	var entry := {"kind": kind, "match": names}
	match kind:
		"Streaks": entry.merge({"minQuality": "High", "strength": 0.25})
		"SlabTint": entry.merge({"tint": 0.08, "cells": [4, 4]})
		"WallBlocks": entry.merge({"minQuality": "High", "albedoMax": 0.46, "jointSpacing": 3.0, "top": 1.05, "wear": 1.0})
		"SoilDetail": entry.merge({"tile": 0.5, "relief": 0.03, "pebble": 0.012, "tintScale": 1.0})
		_: entry.merge({"albedo": 1.0, "saturation": 1.0})
	return entry

# Bandes, pieds de murs et drapeaux : aucun reglage de matiere ne les atteint.
const DRAWN_BY_GAME := ["RoadRibbons", "WallFoot", ""]
# Shaders qui reprennent la rugosite ou les reflets du modele ; les autres ont les leurs.
const WITH_ROUGHNESS := ["Standard", "RoadSurface", "RoadDecal", "Grillage", "Foliage", "FoliageTwoSided"]
const WITH_REFLECTIONS := ["Standard", "TrackSurface", "TrackSurfaceTwoSided", "Grillage", "Foliage", "FoliageTwoSided"]

static func material(shader := "Standard") -> Array:
	var all := [num("albedo", "Clarté", 0.3, 1.5, 0.01, 1.0), tint()]
	if shader in WITH_ROUGHNESS:
		all.append(num("roughnessFactor", "Rugosité", 0.0, 1.0, 0.01, null, "0 : miroir, 1 : mat"))
	if shader in WITH_REFLECTIONS:
		all.append(num("specularFactor", "Reflets", 0.0, 1.0, 0.01, null))
	return all + [reload(choice("shadows", "Ombres portées", ["Default", "TwoSided", "Off"], "Default")),
		reload(choice("alphaMode", "Transparence", ["Opaque", "Mask", "Blend"], null)),
		reload(num("alphaCutoff", "Seuil de découpe", 0.0, 1.0, 0.01, null)),
		reload(flag("doubleSided", "Deux faces", null)), reload(flag("anisotropic", "Texture nette de loin", null))]

static func multilayer() -> Array:
	return [num("detailStrength", "Force du détail", 0.0, 3.0, 0.02, null), num("roughness", "Rugosité", 0.0, 1.0, 0.01, null),
		vector("layerTile", "Répétition des couches", ["1", "2", "3", "4"], 0.1, 60.0, 0.1, null), flag("replaceBase", "Couches sans texture de fond", null)]

static func light() -> Array:
	return [vector("color", "Couleur", ["rouge", "vert", "bleu"], 0.0, 1.0, 0.01, [1.0, 1.0, 1.0]), num("energy", "Puissance", 0.0, 10.0, 0.05, 1.0),
		num("range", "Portée (m)", 0.5, 60.0, 0.5, 10.0)]

static func underpass() -> Array:
	return [num("ambient", "Lumière ambiante", 0.0, 2.0, 0.01, 0.0, "Partir de 0 demande un rechargement")]

static func jet() -> Array:
	return [num("height", "Hauteur (m)", 0.2, 20.0, 0.1, 4.0), vector("lean", "Inclinaison (m)", ["est", "nord"], -6.0, 6.0, 0.1, [0.0, 0.0])]

static func flags() -> Array:
	return [reload(num("amplitude", "Ampleur (m)", 0.0, 1.5, 0.01, 0.25)), reload(num("frequency", "Vitesse", 0.0, 20.0, 0.1, 7.0))]

const FAMILIES := ["beton", "metal", "pneus", "grillage", "tole", "toile", "crepi", "vitrage", "vehicule", "coque"]
