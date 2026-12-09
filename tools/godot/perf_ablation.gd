extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Mesure le cout de chaque poste de rendu : lance une partie (Porsche, depart arrete), plein ecran, sans synchro verticale ni limite d'images,
# mesure la vue de poursuite puis la vue cockpit (reference), puis coupe ou allege un poste a la fois et le retablit.
# Avec affichage : --script perf_ablation.gd -- --perf-ablation <dossier> [--stage <id>] [--state sec|mouille] [--quality <q>] [--baseline] [--only <a|b>]
# `--quality` est lu par le jeu au demarrage (RenderQualitySettings) ; `--baseline` s'arrete apres les deux mesures de reference ;
# `--only` ne garde que les essais dont le libelle contient un des fragments.
# `--mirror-reference` force tous les miroirs à chaque image, avec les effets de la vue principale (référence pour leurs ablations).
# Une ligne PERF par mesure : duree d'image reelle (moyenne et 99e centile), temps GPU et CPU de rendu (fenetre + sous-viewports),
# appels de dessin, primitives, temps de _Process, et gain par rapport a la reference cockpit. Ecrit <dossier>/<stage>-<etat>-<qualite>.txt.

const VEHICLE := "2024_porsche_992_gt3_r"
const WARMUP := 40
const FRAMES := 150

var _lines := PackedStringArray()
var _per_frame := Callable()
var _reference_ms := 0.0

func _initialize() -> void:
	call_deferred("run")

func arg(raw: PackedStringArray, name: String, fallback: String) -> String:
	for i in raw.size() - 1:
		if raw[i] == name:
			return raw[i + 1]
	return fallback

func run() -> void:
	var raw := OS.get_cmdline_user_args()
	var output := arg(raw, "--perf-ablation", "")
	var stage := arg(raw, "--stage", "sebring")
	var state := arg(raw, "--state", "sec")
	var quality := arg(raw, "--quality", "Haut")
	if output == "" or DisplayServer.get_name() == "headless":
		fail("Attendu (avec affichage) : -- --perf-ablation <dossier> [--stage <id>] [--state sec|mouille] [--quality <q>] [--baseline]")
		return
	DirAccess.make_dir_recursive_absolute(output)
	# Trace de ce qui interrompt une mesure : fermeture de la fenêtre (Alt+F4, autre processus) ou perte du focus.
	root.close_requested.connect(func() -> void: print("INFO  Fermeture de la fenêtre demandée à %d ms" % Time.get_ticks_msec()))
	root.focus_exited.connect(func() -> void: print("INFO  Focus perdu à %d ms" % Time.get_ticks_msec()))
	root.focus_entered.connect(func() -> void: print("INFO  Focus repris à %d ms" % Time.get_ticks_msec()))
	DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN)
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0

	var options := {"session.vehicle": VEHICLE, "session.stage": stage}
	var mirror_reference := raw.has("--mirror-reference")
	if mirror_reference:
		options["render.set.godot_mirror_refresh"] = 1
		for effect in ["ssao", "ssil", "ssr", "sdfgi", "glow", "volumetric_fog"]:
			options["render.set.godot_mirror_" + effect] = 2
	var birds := arg(raw, "--birds", "")
	if birds != "":
		options["wildlife.birds"] = birds
	if state == "mouille":
		options["weather.preset"] = "Constant"
		options["weather.intensity"] = 30
		options["weather.water"] = "4"
	else:
		options["weather.preset"] = "Dry"
	var start_ms := Time.get_ticks_msec()
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	await process_frame
	var load_ms := Time.get_ticks_msec() - start_ms
	for i in 120:
		await process_frame
	var game := current_scene
	var cam := game.get_node_or_null("ChaseCamera") as Camera3D
	var car := game.get_node_or_null("Vehicle")
	if cam == null or car == null:
		fail("Véhicule ou caméra introuvable.")
		return
	if state == "mouille":
		game.call("SetRainForVerification", 0.6)
	# Compilation des shaders, sondes de reflet de piste et pavés d'herbe : laisse la scène se stabiliser.
	await create_timer(6.0).timeout
	# Le jeu repose son mode de fenêtre au démarrage de la partie : la synchro verticale est recoupée ici, puis relue.
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	for i in 10:
		await process_frame

	log_line("INFO  %s %s %s, fenêtre %s, écran %d Hz, synchro verticale %d, limite %d i/s" % [stage, state, quality, root.size,
		roundi(DisplayServer.screen_get_refresh_rate()), DisplayServer.window_get_vsync_mode(), Engine.max_fps])
	log_birds(game)
	log_line("INFO  rétroviseurs : " + ("référence, comme la vue principale et à chaque image" if mirror_reference else "défauts du launcher"))
	log_line("INFO  chargement %d ms, mémoire textures %d Mio, mémoire vidéo %d Mio" % [load_ms,
		int(Performance.get_monitor(Performance.RENDER_TEXTURE_MEM_USED)) >> 20, int(Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)) >> 20])
	if not await select_view(cam, 0):
		fail("La vue de poursuite est indisponible.")
		return
	await measure("base vue poursuite", false)
	if not await select_view(cam, 2):
		fail("La vue intérieure est indisponible.")
		return
	var base := await measure("base vue cockpit", false)
	_reference_ms = base["ms"]
	for line: String in base["viewports"]:
		log_line("INFO    " + line)

	if not raw.has("--baseline"):
		var only := arg(raw, "--only", "").to_lower().split("|", false)
		for test: Array in build_tests(game, cam, car, quality):
			var kept := only.is_empty()
			for fragment in only:
				kept = kept or String(test[0]).to_lower().contains(fragment)
			if not kept:
				continue
			(test[1] as Callable).call()
			_per_frame = test[3] if test.size() > 3 else Callable()
			await measure(test[0], true)
			_per_frame = Callable()
			(test[2] as Callable).call()
		# Contrôle de dérive : la référence doit être retrouvée une fois tout rétabli.
		await measure("base vue cockpit (fin)", true)

	log_line("PASS  Mesure des postes de rendu")
	var suffix := "-miroirs-reference" if mirror_reference else ""
	var file := FileAccess.open(output.path_join("%s-%s-%s%s.txt" % [stage, state, quality, suffix]), FileAccess.WRITE)
	if file != null:
		file.store_string("\n".join(_lines) + "\n")
	quit(0)

# Passe à la vue demandée (0 poursuite, 1 capot, 2 intérieure) par le cycle des vues, puis laisse une seconde de stabilisation.
func select_view(cam: Camera3D, index: int) -> bool:
	var guard := 0
	while int(cam.get("ViewIndex")) != index and guard < 4:
		cam.call("ToggleView")
		for i in 4:
			await process_frame
		guard += 1
	await create_timer(1.0).timeout
	return int(cam.get("ViewIndex")) == index

# Liste des essais : [libellé, appliquer, rétablir, (par image)].
func build_tests(game: Node, cam: Camera3D, car: Node, quality: String) -> Array:
	var tests: Array = []
	var world := game.find_child("WorldEnvironment", true, false) as WorldEnvironment
	var env: Environment = world.environment if world != null else null
	var sun := game.find_child("Sun", true, false) as DirectionalLight3D

	# Rétroviseurs : SubViewport enfants du nœud Mirrors, actifs en vue cockpit.
	var mirrors: Array[SubViewport] = []
	var rig := car.find_child("Mirrors", true, false)
	if rig != null:
		for child in rig.get_children():
			if child is SubViewport and (child as SubViewport).render_target_update_mode == SubViewport.UPDATE_ALWAYS:
				mirrors.append(child)
	if not mirrors.is_empty():
		var set_mirrors := func(mode: int) -> void:
			for mirror in mirrors:
				mirror.render_target_update_mode = mode
		tests.append(["rétroviseurs coupés (%d)" % mirrors.size(), set_mirrors.bind(SubViewport.UPDATE_DISABLED), set_mirrors.bind(SubViewport.UPDATE_ALWAYS)])
		tests.append(["rétroviseurs : un par image", set_mirrors.bind(SubViewport.UPDATE_DISABLED), set_mirrors.bind(SubViewport.UPDATE_ALWAYS),
			func(frame: int) -> void: mirrors[frame % mirrors.size()].render_target_update_mode = SubViewport.UPDATE_ONCE])
		if env != null:
			var light := env.duplicate() as Environment
			light.ssao_enabled = false
			light.ssil_enabled = false
			light.ssr_enabled = false
			light.glow_enabled = false
			light.volumetric_fog_enabled = false
			light.sdfgi_enabled = false
			var cameras: Array[Camera3D] = []
			var previous: Array[Environment] = []
			for mirror in mirrors:
				var camera := mirror.get_node_or_null("Camera") as Camera3D
				if camera != null:
					cameras.append(camera)
					previous.append(camera.environment)
			var set_mirror_env := func() -> void:
				for camera in cameras:
					camera.environment = light
			var restore_mirror_env := func() -> void:
				for i in cameras.size():
					cameras[i].environment = previous[i]
			tests.append(["rétroviseurs : environnement allégé", set_mirror_env, restore_mirror_env])
		var set_mirror_far := func(value: float) -> void:
			for mirror in mirrors:
				var camera := mirror.get_node_or_null("Camera") as Camera3D
				if camera != null:
					camera.far = value
		var mirror_camera := mirrors[0].get_node_or_null("Camera") as Camera3D
		if mirror_camera != null:
			tests.append(["rétroviseurs : portée 600 m", set_mirror_far.bind(600.0), set_mirror_far.bind(mirror_camera.far)])

	var body_probe := car.find_child("BodyProbe", true, false) as ReflectionProbe
	if body_probe != null:
		tests.append(["sonde de carrosserie figée"] + toggle(body_probe, "update_mode", ReflectionProbe.UPDATE_ONCE))

	tests.append(["FSR2 échelle 0,77"] + toggle(root, "scaling_3d_scale", 0.77))
	tests.append(["FSR2 échelle 0,67"] + toggle(root, "scaling_3d_scale", 0.67))
	tests.append(["FSR2 retiré (bilinéaire 1,0)"] + toggle(root, "scaling_3d_mode", Viewport.SCALING_3D_MODE_BILINEAR))

	if sun != null:
		tests.append(["ombres du soleil coupées"] + toggle(sun, "shadow_enabled", false))
		tests.append(["ombres : 2 cascades"] + toggle(sun, "directional_shadow_mode", DirectionalLight3D.SHADOW_PARALLEL_2_SPLITS))
		if quality != "Bas":
			tests.append(["ombres : atlas 4096",
				func() -> void: RenderingServer.directional_shadow_atlas_set_size(4096, false),
				func() -> void: RenderingServer.directional_shadow_atlas_set_size(8192, false)])
		tests.append(["ombres : filtre doux bas",
			func() -> void: RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_LOW),
			func() -> void: RenderingServer.directional_soft_shadow_filter_set_quality(RenderingServer.SHADOW_QUALITY_SOFT_HIGH)])

	if env != null:
		for entry: Array in [["SSAO coupé", "ssao_enabled"], ["SSIL coupé", "ssil_enabled"], ["SSR coupé", "ssr_enabled"],
				["brouillard volumétrique coupé", "volumetric_fog_enabled"], ["glow coupé", "glow_enabled"], ["SDFGI coupé", "sdfgi_enabled"]]:
			if bool(env.get(entry[1])):
				tests.append([entry[0]] + toggle(env, entry[1], false))
		var sky_material: ShaderMaterial = (env.sky.sky_material as ShaderMaterial) if env.sky != null else null
		if sky_material != null and int(sky_material.get_shader_parameter("cloud_steps")) > 0:
			var steps: int = sky_material.get_shader_parameter("cloud_steps")
			tests.append(["ciel : nuages retirés",
				func() -> void: sky_material.set_shader_parameter("cloud_steps", 0),
				func() -> void: sky_material.set_shader_parameter("cloud_steps", steps)])
		tests.append(["ciel retiré (fond uni)"] + toggle(env, "background_mode", Environment.BG_COLOR))

	if cam.compositor != null:
		tests.append(["effets du compositeur coupés"] + toggle(cam, "compositor", null))

	for entry: Array in [["herbe masquée", "GrassBlades"], ["arbres masqués", "VegetationField"], ["billes et débris masqués", "RoadScatter"],
			["sondes de piste masquées", "RoadReflectionProbes"], ["finition film masquée", "FilmFinish"]]:
		var node := game.find_child(entry[1], true, false)
		if node != null and node.get("visible") != null:
			tests.append([entry[0]] + toggle(node, "visible", false))

	var interface: Array[Node] = []
	collect_interface(game, interface)
	if not interface.is_empty():
		var set_interface := func(value: bool) -> void:
			for node in interface:
				node.set("visible", value)
		tests.append(["interface masquée", set_interface.bind(false), set_interface.bind(true)])
	return tests

# [appliquer, rétablir] pour une propriété : pose `value`, puis rend la valeur lue à la construction.
func toggle(object: Object, property: String, value: Variant) -> Array:
	var before: Variant = object.get(property)
	return [func() -> void: object.set(property, value), func() -> void: object.set(property, before)]

# Calques et contrôles visibles de la scène de jeu (HUD), sans descendre dedans.
func collect_interface(node: Node, into: Array[Node]) -> void:
	for child in node.get_children():
		if child is CanvasLayer or child is Control:
			if bool(child.get("visible")):
				into.append(child)
		else:
			collect_interface(child, into)

func collect_subviewports(node: Node, into: Array[SubViewport]) -> void:
	for child in node.get_children():
		if child is SubViewport:
			into.append(child)
		collect_subviewports(child, into)

# Mesure FRAMES images après WARMUP : durée réelle, temps de rendu GPU et CPU (fenêtre, puis somme des sous-viewports actifs), moniteurs.
func measure(label: String, compare: bool) -> Dictionary:
	var subs: Array[SubViewport] = []
	collect_subviewports(root, subs)
	var main := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(main, true)
	for sub in subs:
		RenderingServer.viewport_set_measure_render_time(sub.get_viewport_rid(), true)
	for i in WARMUP:
		if _per_frame.is_valid():
			_per_frame.call(i)
		await process_frame
	var gpu_main := 0.0
	var cpu_main := 0.0
	var gpu_sub := 0.0
	var cpu_sub := 0.0
	var draws := 0.0
	var primitives := 0.0
	var process := 0.0
	var per_sub := {}
	var deltas := PackedFloat32Array()
	var start := Time.get_ticks_usec()
	var last := start
	for i in FRAMES:
		if _per_frame.is_valid():
			_per_frame.call(WARMUP + i)
		var active: Array[SubViewport] = []
		for sub in subs:
			if is_instance_valid(sub) and sub.render_target_update_mode != SubViewport.UPDATE_DISABLED:
				active.append(sub)
		await process_frame
		var now := Time.get_ticks_usec()
		deltas.append((now - last) / 1000.0)
		last = now
		gpu_main += RenderingServer.viewport_get_measured_render_time_gpu(main)
		cpu_main += RenderingServer.viewport_get_measured_render_time_cpu(main)
		for sub in active:
			if not is_instance_valid(sub):
				continue
			var gpu := RenderingServer.viewport_get_measured_render_time_gpu(sub.get_viewport_rid())
			gpu_sub += gpu
			cpu_sub += RenderingServer.viewport_get_measured_render_time_cpu(sub.get_viewport_rid())
			per_sub[sub] = float(per_sub.get(sub, 0.0)) + gpu
		draws += Performance.get_monitor(Performance.RENDER_TOTAL_DRAW_CALLS_IN_FRAME)
		primitives += Performance.get_monitor(Performance.RENDER_TOTAL_PRIMITIVES_IN_FRAME)
		process += Performance.get_monitor(Performance.TIME_PROCESS)
	var ms := (last - start) / 1000.0 / FRAMES
	deltas.sort()
	var p99 := deltas[mini(deltas.size() - 1, int(deltas.size() * 0.99))]
	var gain := "  gain %+6.2f ms" % (_reference_ms - ms) if compare else ""
	log_line("PERF  %-36s %6.2f ms %6.1f i/s  p99 %6.2f  gpu %5.2f + %5.2f  cpu %5.2f + %5.2f  dessins %5d  tri %5d k  process %5.2f%s" % [
		label, ms, 1000.0 / ms, p99, gpu_main / FRAMES, gpu_sub / FRAMES, cpu_main / FRAMES, cpu_sub / FRAMES,
		roundi(draws / FRAMES), roundi(primitives / FRAMES / 1000.0), process / FRAMES * 1000.0, gain])
	var viewports := PackedStringArray()
	for sub: SubViewport in per_sub:
		if is_instance_valid(sub):
			viewports.append("sous-viewport %s %s : gpu %.2f ms" % [sub.name, sub.size, float(per_sub[sub]) / FRAMES])
	return {"ms": ms, "viewports": viewports}

# Oiseaux (plan 64) : presence du champ, groupes et instances visibles (0 groupe et 0 noeud quand la densite est Aucun).
func log_birds(game: Node) -> void:
	var field := game.find_child("BirdField", true, false)
	if field == null:
		log_line("INFO  oiseaux : aucun noeud BirdField")
		return
	var visible_total := 0
	for node in field.get_children():
		visible_total += (node as MultiMeshInstance3D).multimesh.visible_instance_count
	log_line("INFO  oiseaux : %d groupes, %d instances visibles" % [field.get_child_count(), visible_total])

func log_line(line: String) -> void:
	print(line)
	_lines.append(line)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
