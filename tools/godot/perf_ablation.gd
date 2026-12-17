extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Mesure le cout de chaque poste de rendu : lance une partie (Porsche, depart arrete), plein ecran, sans synchro verticale ni limite d'images,
# mesure la vue de poursuite puis la vue cockpit (reference), puis coupe ou allege un poste a la fois et le retablit.
# Avec affichage : --script perf_ablation.gd -- --perf-ablation <dossier> [--stage <id>] [--state sec|mouille] [--quality <q>] [--baseline] [--only <a|b>]
# `--quality` est lu par le jeu au demarrage (RenderQualitySettings) ; `--baseline` s'arrete apres les deux mesures de reference ;
# `--only` ne garde que les essais dont le libelle contient un des fragments.
# `--mirror-reference` force tous les miroirs à chaque image, avec les effets de la vue principale (référence pour leurs ablations).
# `--shadow-casters` remplace les essais par les projeteurs d'ombre : triangles des objets qui projettent une ombre, groupés par chemin
# dans la scène (lignes OMBRE, puis les plus gros nœuds), puis ombres coupées d'un groupe à la fois en vue cockpit.
# Une ligne PERF par mesure : duree d'image reelle (moyenne et 99e centile), temps GPU et CPU de rendu (fenetre + sous-viewports),
# appels de dessin, primitives, temps de _Process, et gain par rapport a la reference cockpit. Ecrit <dossier>/<stage>-<etat>-<qualite>.txt.

const VEHICLE := "2024_porsche_992_gt3_r"
const WARMUP := 40
const FRAMES := 150

var _lines := PackedStringArray()
var _per_frame := Callable()
var _reference_ms := 0.0
var _mesh_triangles := {}
var _family_suffix := RegEx.create_from_string("(_SUB\\d+|_LOD\\d+|_\\d+)+$")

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
	# `--set nom=valeur|nom=valeur` : réglages graphiques fins imposés (render.set.<nom>), par exemple godot_scenery_detail=25.
	for pair in arg(raw, "--set", "").split("|", false):
		var parts := pair.split("=")
		if parts.size() == 2:
			options["render.set." + parts[0].strip_edges()] = int(parts[1])
	var probe_modes := raw.has("--probe-modes")
	if probe_modes:
		options["render.set.godot_body_reflection_refresh"] = 0 # la sonde est pilotée par le script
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
	if arg(raw, "--set", "") != "":
		log_line("INFO  réglages imposés : " + arg(raw, "--set", ""))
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

	var shadow_casters := raw.has("--shadow-casters")
	var main_thread := raw.has("--main-thread")
	if probe_modes:
		await measure_probe_modes(car)
	elif shadow_casters:
		await measure_shadow_casters(game, cam, arg(raw, "--only", "").to_lower().split("|", false))
	elif raw.has("--grass-jump"):
		await measure_grass_jump(game)
	elif main_thread:
		await measure_main_thread(float(arg(raw, "--seconds", "20")))
	elif not raw.has("--baseline"):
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
	var suffix := ("-miroirs-reference" if mirror_reference else "") + ("-ombres" if shadow_casters else "") + ("-fil" if main_thread else "") \
		+ ("-sonde" if probe_modes else "") + ("-herbe" if raw.has("--grass-jump") else "")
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
			if child is SubViewport:
				mirrors.append(child)
	if not mirrors.is_empty():
		var set_mirrors := func(mode: int) -> void:
			for mirror in mirrors:
				mirror.render_target_update_mode = mode
		# Coupés à chaque image juste avant le dessin : le code du jeu les remet à Once selon son planning, quel que soit leur mode.
		var cut_mirrors := func() -> void:
			for mirror in mirrors:
				mirror.render_target_update_mode = SubViewport.UPDATE_DISABLED
		tests.append(["rétroviseurs coupés (%d)" % mirrors.size(),
			func() -> void:
				cut_mirrors.call()
				RenderingServer.frame_pre_draw.connect(cut_mirrors),
			func() -> void:
				RenderingServer.frame_pre_draw.disconnect(cut_mirrors)
				set_mirrors.call(SubViewport.UPDATE_ALWAYS)])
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
		tests.append(["sonde masquée"] + toggle(body_probe, "visible", false))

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
func measure(label: String, compare: bool, quiet := false) -> Dictionary:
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
	var result := {"ms": ms, "gpu": (gpu_main + gpu_sub) / FRAMES, "cpu": (cpu_main + cpu_sub) / FRAMES, "tri": primitives / FRAMES,
		"draws": draws / FRAMES}
	if quiet:
		return result
	log_line("PERF  %-36s %6.2f ms %6.1f i/s  p99 %6.2f  gpu %5.2f + %5.2f  cpu %5.2f + %5.2f  dessins %5d  tri %5d k  process %5.2f%s" % [
		label, ms, 1000.0 / ms, p99, gpu_main / FRAMES, gpu_sub / FRAMES, cpu_main / FRAMES, cpu_sub / FRAMES,
		roundi(draws / FRAMES), roundi(primitives / FRAMES / 1000.0), process / FRAMES * 1000.0, gain])
	var viewports := PackedStringArray()
	for sub: SubViewport in per_sub:
		if is_instance_valid(sub):
			viewports.append("sous-viewport %s %s : gpu %.2f ms" % [sub.name, sub.size, float(per_sub[sub]) / FRAMES])
	result["viewports"] = viewports
	return result

# Projeteurs d'ombre : triangles par groupe (chemin sous la scène sur deux niveaux, trois pour le groupe le plus lourd), 15 plus gros
# nœuds, puis ombres coupées par premier niveau de la scène et par famille d'au moins 2 % des triangles (10 au plus), enfin tout le
# soleil en vue cockpit puis en vue de poursuite (sans rétroviseur). Seuls comptent les nœuds dont la portée de visibilité contient la
# caméra. Chaque coupure est comparée à une référence mesurée juste avant : la dérive du GPU au fil du passage ne fausse pas l'écart.
func measure_shadow_casters(game: Node, cam: Camera3D, only: PackedStringArray) -> void:
	var all: Array = []
	collect_shadow_casters(game, all)
	var eye := cam.global_position
	var casters := all.filter(func(g: GeometryInstance3D) -> bool: return in_visibility_range(g, eye))
	var counts := {}
	var total := 0
	for geometry: GeometryInstance3D in casters:
		counts[geometry] = triangle_count(geometry)
		total += counts[geometry]
	log_line("INFO  projeteurs d'ombre : %d nœuds à portée (%d hors portée de visibilité), %d k triangles (maillages complets, une fois par nœud, sans cascades)" % [
		casters.size(), all.size() - casters.size(), total / 1000])
	var tested: Array = []
	var top := group_casters(game, casters, counts, func(path: PackedStringArray) -> String: return path[0])
	for key: String in sorted_keys(top):
		log_group(key, top[key], total)
		if int(top[key]["triangles"]) * 50 >= total:
			tested.append([key] + shadow_off(top[key]["nodes"]))
	var families := group_casters(game, casters, counts, family_key)
	var keys := sorted_keys(families)
	for i in mini(25, keys.size()):
		log_group("  " + keys[i], families[keys[i]], total)
		if int(families[keys[i]]["triangles"]) * 50 >= total and i < 10:
			tested.append([keys[i]] + shadow_off(families[keys[i]]["nodes"]))
	var heaviest := casters.duplicate()
	heaviest.sort_custom(func(a: Node, b: Node) -> bool: return int(counts[a]) > int(counts[b]))
	for i in mini(15, heaviest.size()):
		log_line("NOEUD %8d k tri  %s" % [int(counts[heaviest[i]]) / 1000, game.get_path_to(heaviest[i])])
	# Matériaux (nom de ressource, clé des règles `shadows` de materials_look.json) : triangles des surfaces de MeshInstance3D.
	var materials := material_casters(casters)
	var names := sorted_keys(materials)
	for i in mini(20, names.size()):
		log_line("MATIERE %-54s %6d nœuds %8d k tri %5.1f %%" % [names[i], (materials[names[i]]["nodes"] as Array).size(),
			int(materials[names[i]]["triangles"]) / 1000, 100.0 * int(materials[names[i]]["triangles"]) / maxi(total, 1)])
		if int(materials[names[i]]["triangles"]) * 50 >= total and i < 6:
			tested.append(["matériau " + names[i]] + shadow_off(materials[names[i]]["nodes"]))
	var sun := game.find_child("Sun", true, false) as DirectionalLight3D
	if sun != null:
		tested.append(["toutes les ombres du soleil"] + toggle(sun, "shadow_enabled", false))
	for entry: Array in tested:
		if kept(entry[0], only):
			await shadow_cut(entry)
	if sun != null and kept("toutes les ombres du soleil (vue poursuite)", only) and await select_view(cam, 0):
		await shadow_cut(["toutes les ombres du soleil (vue poursuite)"] + toggle(sun, "shadow_enabled", false))

func kept(label: String, only: PackedStringArray) -> bool:
	if only.is_empty():
		return true
	for fragment in only:
		if label.to_lower().contains(fragment):
			return true
	return false

# Projeteurs par matériau de surface : {nom: {nodes, triangles}} ; un nœud compte dans chacun de ses matériaux.
func material_casters(casters: Array) -> Dictionary:
	var materials := {}
	for geometry: GeometryInstance3D in casters:
		var instance := geometry as MeshInstance3D
		if instance == null or not (instance.mesh is ArrayMesh):
			continue
		var mesh := instance.mesh as ArrayMesh
		for s in mesh.get_surface_count():
			var material := instance.get_active_material(s)
			var name := material.resource_name if material != null and material.resource_name != "" else "(sans nom)"
			if not materials.has(name):
				materials[name] = {"nodes": [], "triangles": 0}
			if not (materials[name]["nodes"] as Array).has(instance):
				materials[name]["nodes"].append(instance)
			var indices := mesh.surface_get_array_index_len(s)
			materials[name]["triangles"] = int(materials[name]["triangles"]) + (indices if indices > 0 else mesh.surface_get_array_len(s)) / 3
	return materials

func shadow_cut(entry: Array) -> void:
	var base := await measure("", false, true)
	(entry[1] as Callable).call()
	var cut := await measure("", false, true)
	(entry[2] as Callable).call()
	log_line("COUPE %-56s tri %+7d k  gpu %+6.2f ms  cpu %+6.2f ms  dessins %+5d  (référence %d k tri, gpu %.2f ms)" % [
		entry[0], roundi((cut["tri"] - base["tri"]) / 1000.0), cut["gpu"] - base["gpu"], cut["cpu"] - base["cpu"],
		roundi(cut["draws"] - base["draws"]), roundi(base["tri"] / 1000.0), base["gpu"]])

# Portée de visibilité (distance de la caméra au centre de la boîte englobante) : un nœud hors portée n'est ni dessiné ni ombré.
func in_visibility_range(geometry: GeometryInstance3D, eye: Vector3) -> bool:
	var distance := eye.distance_to(geometry.global_transform * geometry.get_aabb().get_center())
	if geometry.visibility_range_end > 0.0 and distance > geometry.visibility_range_end + geometry.visibility_range_end_margin:
		return false
	return distance >= geometry.visibility_range_begin - geometry.visibility_range_begin_margin

# Famille d'un nœud : chemin parent sur deux niveaux, puis nom sans suffixes numériques (`SEBRING_6_0038` → `SEBRING`, `tyre_pile_5_3_LOD0` → `tyre_pile`).
func family_key(path: PackedStringArray) -> String:
	var parent := "/".join(path.slice(0, mini(2, path.size() - 1)))
	return (parent + "/" if parent != "" else "") + _family_suffix.sub(path[path.size() - 1], "")

func collect_shadow_casters(node: Node, into: Array) -> void:
	for child in node.get_children():
		var geometry := child as GeometryInstance3D
		if geometry != null and geometry.is_visible_in_tree() and geometry.cast_shadow != GeometryInstance3D.SHADOW_CASTING_SETTING_OFF:
			into.append(geometry)
		collect_shadow_casters(child, into)

# Groupes de projeteurs par clé calculée sur leur chemin sous la scène : {clé: {nodes, triangles}}.
func group_casters(game: Node, casters: Array, counts: Dictionary, key_of: Callable) -> Dictionary:
	var groups := {}
	for geometry: Node in casters:
		var key: String = key_of.call(str(game.get_path_to(geometry)).split("/"))
		if not groups.has(key):
			groups[key] = {"nodes": [], "triangles": 0}
		groups[key]["nodes"].append(geometry)
		groups[key]["triangles"] = int(groups[key]["triangles"]) + int(counts[geometry])
	return groups

func sorted_keys(groups: Dictionary) -> Array:
	var keys := groups.keys()
	keys.sort_custom(func(a: String, b: String) -> bool: return int(groups[a]["triangles"]) > int(groups[b]["triangles"]))
	return keys

func log_group(label: String, group: Dictionary, total: int) -> void:
	var triangles := int(group["triangles"])
	log_line("OMBRE %-58s %6d nœuds %8d k tri %5.1f %%" % [label, (group["nodes"] as Array).size(), triangles / 1000,
		100.0 * triangles / maxi(total, 1)])

# Coupe puis rétablit les ombres d'un ensemble de nœuds : [appliquer, rétablir].
func shadow_off(nodes: Array) -> Array:
	var previous: Array = []
	for node: GeometryInstance3D in nodes:
		previous.append(node.cast_shadow)
	var apply := func() -> void:
		for node: Variant in nodes:
			if is_instance_valid(node):
				(node as GeometryInstance3D).cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	var restore := func() -> void:
		for i in nodes.size():
			if is_instance_valid(nodes[i]):
				(nodes[i] as GeometryInstance3D).cast_shadow = previous[i]
	return [apply, restore]

# Triangles d'un nœud : maillage complet (index, sinon sommets), multiplié par les instances visibles d'un MultiMesh.
func triangle_count(geometry: GeometryInstance3D) -> int:
	if geometry is MeshInstance3D:
		return mesh_triangles((geometry as MeshInstance3D).mesh)
	if geometry is MultiMeshInstance3D:
		var multimesh := (geometry as MultiMeshInstance3D).multimesh
		if multimesh == null:
			return 0
		var instances := multimesh.visible_instance_count if multimesh.visible_instance_count >= 0 else multimesh.instance_count
		return mesh_triangles(multimesh.mesh) * instances
	return 0

func mesh_triangles(mesh: Mesh) -> int:
	if mesh == null:
		return 0
	if _mesh_triangles.has(mesh):
		return _mesh_triangles[mesh]
	var triangles := 0
	if mesh is ArrayMesh:
		var array_mesh := mesh as ArrayMesh
		for s in array_mesh.get_surface_count():
			var indices := array_mesh.surface_get_array_index_len(s)
			triangles += (indices if indices > 0 else array_mesh.surface_get_array_len(s)) / 3
	else:
		triangles = mesh.get_faces().size() / 3
	_mesh_triangles[mesh] = triangles
	return triangles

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

# Fil principal, en vue cockpit : chaque itération du moteur découpée par ses signaux. physique = du premier pas physique à
# process_frame ; process = de process_frame au début du rendu (_Process des nœuds, dont RacingGameRoot) ; rendu = travail CPU du
# serveur de rendu, attente du GPU comprise s'il est en retard ; reste = de la fin du rendu à l'itération suivante (présentation,
# entrées, audio). Ligne « FIL   début » avec le PID, pour qu'un échantillonneur (dotnet-trace) s'attache pendant la fenêtre.
var _mt_start := 0
var _mt_process := 0
var _mt_pre := 0
var _mt_post := 0
var _mt_steps := 0
var _mt_open := false
var _mt_rows: Array[PackedFloat64Array] = []

func measure_main_thread(seconds: float) -> void:
	var main := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(main, true)
	var subs: Array[SubViewport] = []
	collect_subviewports(root, subs)
	for sub in subs:
		RenderingServer.viewport_set_measure_render_time(sub.get_viewport_rid(), true)
	physics_frame.connect(_on_mt_physics)
	process_frame.connect(_on_mt_process)
	RenderingServer.frame_pre_draw.connect(_on_mt_pre_draw)
	RenderingServer.frame_post_draw.connect(_on_mt_post_draw)
	log_line("FIL   début, pid %d, %.0f s" % [OS.get_process_id(), seconds])
	var gpu := 0.0
	var cpu := 0.0
	var setup := 0.0
	var samples := 0
	var end := Time.get_ticks_msec() + int(seconds * 1000.0)
	while Time.get_ticks_msec() < end:
		await process_frame
		setup += RenderingServer.get_frame_setup_time_cpu()
		cpu += RenderingServer.viewport_get_measured_render_time_cpu(main)
		gpu += RenderingServer.viewport_get_measured_render_time_gpu(main)
		for sub in subs:
			if is_instance_valid(sub) and sub.render_target_update_mode != SubViewport.UPDATE_DISABLED:
				gpu += RenderingServer.viewport_get_measured_render_time_gpu(sub.get_viewport_rid())
				cpu += RenderingServer.viewport_get_measured_render_time_cpu(sub.get_viewport_rid())
		samples += 1
	physics_frame.disconnect(_on_mt_physics)
	process_frame.disconnect(_on_mt_process)
	RenderingServer.frame_pre_draw.disconnect(_on_mt_pre_draw)
	RenderingServer.frame_post_draw.disconnect(_on_mt_post_draw)
	log_line("FIL   fin, %d images ; moyennes : gpu %.2f ms et cpu %.2f ms (fenêtre et sous-viewports), préparation de la scène %.2f ms" % [
		_mt_rows.size(), gpu / maxi(samples, 1), cpu / maxi(samples, 1), setup / maxi(samples, 1)])
	if _mt_rows.is_empty():
		return
	var names := ["physique", "process", "rendu", "reste", "image"]
	var totals := PackedFloat64Array()
	for row in _mt_rows:
		totals.append(row[4])
	var sorted := totals.duplicate()
	sorted.sort()
	var median := sorted[sorted.size() / 2]
	for column in names.size():
		var values := PackedFloat64Array()
		for row in _mt_rows:
			values.append(row[column] / 1000.0)
		values.sort()
		var sum := 0.0
		for value in values:
			sum += value
		log_line("FIL   %-9s moyenne %6.2f ms  médiane %6.2f  p99 %6.2f  max %6.2f" % [names[column], sum / values.size(),
			values[values.size() / 2], values[mini(values.size() - 1, int(values.size() * 0.99))], values[values.size() - 1]])
	var steps := 0.0
	for row in _mt_rows:
		steps += row[5]
	var slow := 0
	for row in _mt_rows:
		if row[4] > 16667.0:
			slow += 1
	log_line("FIL   images > 16,7 ms : %d sur %d" % [slow, _mt_rows.size()])
	log_line("FIL   pas physiques par image %.2f" % (steps / _mt_rows.size()))
	# Pics : images de plus de 1,5 fois la médiane, moyenne de chaque segment sur ces images et les 8 pires en détail.
	var spikes: Array[PackedFloat64Array] = []
	for row in _mt_rows:
		if row[4] > median * 1.5:
			spikes.append(row)
	log_line("FIL   pics (> %.2f ms) : %d sur %d images" % [median * 1.5 / 1000.0, spikes.size(), _mt_rows.size()])
	if spikes.is_empty():
		return
	var mean := PackedStringArray()
	for column in names.size():
		var sum := 0.0
		for row in spikes:
			sum += row[column]
		mean.append("%s %.2f" % [names[column], sum / spikes.size() / 1000.0])
	log_line("FIL   pics, moyenne : " + ", ".join(mean))
	spikes.sort_custom(func(a: PackedFloat64Array, b: PackedFloat64Array) -> bool: return a[4] > b[4])
	for row in spikes.slice(0, 8):
		log_line("FIL   pic %6.2f ms : physique %5.2f (%d pas), process %5.2f, rendu %5.2f, reste %5.2f" % [row[4] / 1000.0,
			row[0] / 1000.0, int(row[5]), row[1] / 1000.0, row[2] / 1000.0, row[3] / 1000.0])

# Saut de caméra : l'herbe est oubliée (comme après un replacement), puis reconstruite ; pire _Process et images nécessaires.
func measure_grass_jump(game: Node) -> void:
	var grass := game.find_child("GrassBlades", true, false)
	if grass == null:
		fail("HERBE : nœud GrassBlades introuvable.")
		return
	for i in 60:
		await process_frame
	grass.call("TakeWorstProcessMs")
	grass.call("ForgetCells")
	var frames := 0
	while frames < 600:
		await process_frame
		frames += 1
		if int(grass.get("PendingCells")) == 0:
			break
	var worst: float = grass.call("TakeWorstProcessMs")
	log_line("HERBE saut : pire _Process %.2f ms, %d images pour compléter, %d pavés restants" % [worst, frames, int(grass.get("PendingCells"))])

# Une itération commence au premier pas physique, ou à process_frame s'il n'y en a pas ; l'itération précédente est alors close.
func mt_begin() -> void:
	var now := Time.get_ticks_usec()
	# La connexion se fait en cours d'itération : la première n'a pas de début, elle est ignorée.
	if _mt_start > 0 and _mt_pre > 0 and _mt_post > 0:
		_mt_rows.append(PackedFloat64Array([_mt_process - _mt_start, _mt_pre - _mt_process, _mt_post - _mt_pre, now - _mt_post,
			now - _mt_start, _mt_steps]))
	_mt_start = now
	_mt_steps = 0
	_mt_pre = 0
	_mt_post = 0
	_mt_open = true

func _on_mt_physics() -> void:
	if not _mt_open:
		mt_begin()
	_mt_steps += 1

func _on_mt_process() -> void:
	if not _mt_open:
		mt_begin()
	_mt_process = Time.get_ticks_usec()

func _on_mt_pre_draw() -> void:
	_mt_pre = Time.get_ticks_usec()

func _on_mt_post_draw() -> void:
	_mt_post = Time.get_ticks_usec()
	_mt_open = false

# Techniques de relance de la sonde de carrosserie (option godot_body_reflection_refresh=0 : le client ne la touche plus).
# T0 : toutes les p images, déplacement puis mode ALWAYS, ONCE ensuite. T1 : mode ONCE fixe, déplacement seul. Écritures juste avant le dessin.
func measure_probe_modes(car: Node) -> void:
	var probe := car.find_child("BodyProbe", true, false) as ReflectionProbe
	if probe == null:
		fail("Sonde de carrosserie introuvable.")
		return
	var base := probe.global_position
	var state := {"n": 0, "period": 0, "always": false}
	var hook := func() -> void:
		var period: int = state["period"]
		state["n"] += 1
		if period <= 0:
			return
		if state["n"] % period == 0:
			probe.global_position = base + Vector3(0.01 if (state["n"] / period) % 2 == 0 else -0.01, 0.0, 0.0)
			probe.update_mode = ReflectionProbe.UPDATE_ALWAYS if state["always"] else ReflectionProbe.UPDATE_ONCE
		else:
			probe.update_mode = ReflectionProbe.UPDATE_ONCE
	RenderingServer.frame_pre_draw.connect(hook)
	var results := {}
	for entry: Array in [["T0 p2", 2, true], ["T0 p6", 6, true], ["T1 p2", 2, false], ["T1 p6", 6, false], ["libre", 0, false], ["masquée", -1, false]]:
		state["period"] = maxi(int(entry[1]), 0)
		state["always"] = entry[2]
		probe.visible = int(entry[1]) >= 0
		probe.update_mode = ReflectionProbe.UPDATE_ONCE
		var end := Time.get_ticks_msec() + 3000
		while Time.get_ticks_msec() < end:
			await process_frame
		var deltas := PackedFloat32Array()
		end = Time.get_ticks_msec() + 8000
		var last := Time.get_ticks_usec()
		while Time.get_ticks_msec() < end:
			await process_frame
			var now := Time.get_ticks_usec()
			deltas.append((now - last) / 1000.0)
			last = now
		deltas.sort()
		var sum := 0.0
		for value in deltas:
			sum += value
		var stat := {"mean": sum / deltas.size(), "median": deltas[deltas.size() / 2],
			"p99": deltas[mini(deltas.size() - 1, int(deltas.size() * 0.99))], "max": deltas[deltas.size() - 1]}
		results[entry[0]] = stat
		log_line("SONDE %s : image moyenne %.2f ms, médiane %.2f, p99 %.2f, max %.2f" % [entry[0], stat["mean"], stat["median"], stat["p99"], stat["max"]])
	RenderingServer.frame_pre_draw.disconnect(hook)
	probe.visible = true
	var t1: Dictionary = results["T1 p2"]
	var t0: Dictionary = results["T0 p2"]
	var free: Dictionary = results["libre"]
	var is_t1: bool = t1["mean"] >= free["mean"] + 0.2 and t1["mean"] <= t0["mean"] + 0.05 and t1["p99"] <= t0["p99"]
	log_line("VERDICT sonde : " + ("T1" if is_t1 else "T0"))

func log_line(line: String) -> void:
	print(line)
	_lines.append(line)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
