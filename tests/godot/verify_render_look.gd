extends SceneTree

# Verifie (--headless, sans partie) l'application Godot des reglages du plan 85 (contrat-godot.md) : pour chaque choix, applique et relit les proprietes.
# Lignes ajoutees ici : LensEffects, DepthOfField, VolumetricFogQuality, LightShafts, ExhaustHaze. Sortie PASS/FAIL par ligne, code de retour non nul au premier echec.
# Plan 86 (prompts 08 et 09) : GrassVariation (verify_grass).

var failures := 0

func _initialize() -> void:
	call_deferred("verify")

func check(ok: bool, label: String) -> void:
	print(("PASS  " if ok else "FAIL  ") + label)
	if not ok:
		failures += 1

func verify() -> void:
	var lens: Node = load("res://Look/LensEffects.cs").new()
	root.add_child(lens)
	var amounts := [0.0, 0.0015, 0.003]
	for v in 3:
		lens.call("Set", v)
		check(is_equal_approx(float(lens.get("Amount")), amounts[v]) and lens.visible == (v > 0), "LensEffects %d : decalage %s, noeud %s" % [v, amounts[v], "visible" if v > 0 else "cache"])
	check(int(lens.get("layer")) < 1, "LensEffects : calque inferieur a celui du HUD")

	var dof: RefCounted = load("res://Look/DepthOfFieldView.cs").new()
	var a := CameraAttributesPractical.new()
	dof.call("Configure", a, 0, true, true, 30.0)
	check(not a.dof_blur_far_enabled and not a.dof_blur_near_enabled, "DepthOfField 0 : coupee")
	dof.call("Configure", a, 1, true, false, 30.0)
	check(a.dof_blur_far_enabled and not a.dof_blur_near_enabled and is_equal_approx(a.dof_blur_far_distance, 35.0)
		and is_equal_approx(a.dof_blur_far_transition, 20.0) and is_equal_approx(a.dof_blur_amount, 0.08), "DepthOfField 1 ralenti : arriere-plan a distance + 5 m")
	dof.call("Configure", a, 1, false, true, 30.0)
	check(not a.dof_blur_far_enabled and not a.dof_blur_near_enabled, "DepthOfField 1 vue interieure hors ralenti : coupee")
	dof.call("Configure", a, 2, false, true, 30.0)
	check(a.dof_blur_near_enabled and not a.dof_blur_far_enabled and is_equal_approx(a.dof_blur_near_distance, 0.9)
		and is_equal_approx(a.dof_blur_near_transition, 0.4) and is_equal_approx(a.dof_blur_amount, 0.05), "DepthOfField 2 vue interieure : premier plan")
	dof.call("Configure", a, 2, false, false, 30.0)
	check(not a.dof_blur_far_enabled and not a.dof_blur_near_enabled, "DepthOfField 2 poursuite hors ralenti : coupee")

	var fog: RefCounted = load("res://Look/FogQuality.cs").new()
	var sizes := [64, 96, 128, 160]
	for v in 4:
		fog.call("ApplyQuality", v)
		check(int(fog.call("Size", v)) == sizes[v], "VolumetricFogQuality %d : volume %d x %d" % [v, sizes[v], sizes[v]])
	var env := Environment.new()
	env.volumetric_fog_anisotropy = 0.3
	var sun := DirectionalLight3D.new()
	fog.call("ApplyShafts", env, sun, 0, true)
	check(is_equal_approx(sun.light_volumetric_fog_energy, 0.0), "LightShafts 0 : energie 0")
	fog.call("ApplyShafts", env, sun, 1, true)
	check(is_equal_approx(sun.light_volumetric_fog_energy, 1.6) and is_equal_approx(env.volumetric_fog_anisotropy, 0.6), "LightShafts 1 : energie 1.6, anisotropie 0.6")
	fog.call("ApplyShafts", env, sun, 1, false)
	check(is_equal_approx(sun.light_volumetric_fog_energy, 0.0), "LightShafts 1 avec brouillard coupe : energie 0")

	var haze: MeshInstance3D = load("res://Vehicle/ExhaustHaze.cs").new()
	root.add_child(haze)
	haze.call("Set", 0)
	haze.call("Present", 1.0, 5000.0, 30.0)
	check(not haze.visible, "ExhaustHaze 0 : quad cache")
	haze.call("Set", 1)
	check(haze.visible and haze.mesh is QuadMesh and haze.mesh.size.is_equal_approx(Vector2(0.35, 0.6)) and haze.mesh.size.is_equal_approx(Vector2(0.35, 0.6)), "ExhaustHaze 1 : quad 0.35 x 0.6 visible")
	check(is_equal_approx(float(haze.get("Strength")), 1.0), "ExhaustHaze : k = 1 plein gaz")
	haze.call("Present", 0.0, 5000.0, 30.0)
	check(is_equal_approx(float(haze.get("Strength")), 0.25) and haze.visible, "ExhaustHaze : k = 0.25 au ralenti de l'accelerateur")
	haze.call("Present", 1.0, 5000.0, 0.0)
	check(not haze.visible, "ExhaustHaze : v = 0 m/s, cache")
	haze.call("Present", 1.0, 0.0, 30.0)
	check(not haze.visible, "ExhaustHaze : regime 0, cache")
	check(is_equal_approx(haze.position.z, 0.1), "ExhaustHaze : origine 0.1 m derriere le noeud")

	var grade: RefCounted = load("res://Look/LookGrade.cs").new()
	var genv := Environment.new()
	genv.adjustment_saturation = 1.3
	for v in 3:
		grade.call("Apply", genv, v)
		var lut := genv.adjustment_color_correction
		if v == 0:
			check(lut == null, "ColorLut 0 : sans table")
		else:
			check(lut is Texture3D and genv.adjustment_enabled and lut.get_width() == 16 and lut.get_height() == 16 and lut.get_depth() == 16
				and is_equal_approx(genv.adjustment_saturation, 1.3), "ColorLut %d : table 16x16x16 posee, adjustment_* conserves" % v)
	grade.call("Apply", genv, 1)
	var first := genv.adjustment_color_correction
	grade.call("Apply", genv, 2)
	check(genv.adjustment_color_correction != first, "ColorLut 1 et 2 : tables differentes")

	verify_decided()
	verify_grass()
	quit(1 if failures > 0 else 0)

func verify_grass() -> void:
	var shader := load("res://Track/GrassBlades.gdshader") as Shader
	check(shader != null, "GrassVariation : shader des brins chargé")
	if shader != null:
		var names := []
		for u in shader.get_shader_uniform_list():
			names.append(u["name"])
		check(names.has("grass_varied"), "GrassVariation : uniforme grass_varied déclaré")
		var material := ShaderMaterial.new()
		material.shader = shader
		for choice in [0.0, 1.0]:
			material.set_shader_parameter("grass_varied", choice)
			check(is_equal_approx(float(material.get_shader_parameter("grass_varied")), choice), "GrassVariation : valeur %s relue" % choice)
	var source := FileAccess.get_file_as_string("res://Look/GrassVariation.cs")
	check(source.contains("grass_varied"), "GrassVariation : Look/GrassVariation.cs pose grass_varied")

func verify_decided() -> void:
	var applier: RefCounted = load("res://Assembly/RenderDecidedApply.cs").new()
	var vp := SubViewport.new()
	root.add_child(vp)
	var sun := DirectionalLight3D.new()
	root.add_child(sun)
	Engine.max_fps = 0
	applier.call("Apply", vp, sun, 67, 2, 120, 2, 150, true)
	check(is_equal_approx(vp.scaling_3d_scale, 0.67) and vp.scaling_3d_mode == Viewport.SCALING_3D_MODE_FSR2 and Engine.max_fps == 120
		and sun.directional_shadow_mode == DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS and is_equal_approx(sun.directional_shadow_max_distance, 150.0), "ApplyDecided 67, FSR 2, 120, 2 cascades, 150 m")
	applier.call("Apply", vp, sun, 50, 1, 60, 1, 80, true)
	check(is_equal_approx(vp.scaling_3d_scale, 0.5) and vp.scaling_3d_mode == Viewport.SCALING_3D_MODE_FSR and Engine.max_fps == 60
		and sun.directional_shadow_mode == DirectionalLight3D.SHADOW_ORTHOGONAL and is_equal_approx(sun.directional_shadow_max_distance, 80.0), "ApplyDecided 50, FSR 1, 60, 1 cascade, 80 m")
	applier.call("Apply", vp, sun, 50, 1, 30, 4, 80, false)
	check(Engine.max_fps == 60, "ApplyDecided sans plafond : Engine.MaxFps inchange")
	Engine.max_fps = 0
