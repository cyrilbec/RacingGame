extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Captures de rendu de la piste, avec affichage :
# -- --capture <dossier> --stage <id> --state sec|mouille --quality <q> [--debug <mode>] [--tour <n>]
# Vues de capture_track_views.json ; circuit sans vues, ou --tour <n> : n vues reparties sur le tour et trois vues hautes.
# Ecrit <stage>-<etat>-<vue>.png et ajoute une ligne "<stage> <etat> <qualite> gpu_ms=<x>" a gpu.txt (temps GPU moyen en vue depart).
# Vue avec "gpu": true : ligne supplementaire "<stage> <etat> <qualite> gpu_ms=<x> vue=<nom>", mesuree en 3440x1440.

const WIDTH := 1920
const HEIGHT := 1080
const GPU_WIDTH := 3440 # vues "gpu": true : temps GPU mesure a cette resolution
const GPU_HEIGHT := 1440
# Images attendues apres un saut de camera : le fondu trame des niveaux d'arbres (0,3 s a 60 i/s) doit etre fini.
const SETTLE_FRAMES := 30
const VEHICLE := "2024_porsche_992_gt3_r"

func _initialize() -> void:
	call_deferred("run")

func arg(raw: PackedStringArray, name: String, fallback: String) -> String:
	for i in raw.size() - 1:
		if raw[i] == name:
			return raw[i + 1]
	return fallback

func run() -> void:
	var raw := OS.get_cmdline_user_args()
	var output := arg(raw, "--capture", "")
	var stage := arg(raw, "--stage", "imola_2024")
	var state := arg(raw, "--state", "sec")
	var quality := arg(raw, "--quality", "Haut")
	var debug_mode := arg(raw, "--debug", "")
	var tour := int(arg(raw, "--tour", "0"))
	var only := arg(raw, "--views", "")
	if output == "" or DisplayServer.get_name() == "headless" or not FileAccess.file_exists("res://stages/%s/stage.json" % stage):
		fail("Attendu (avec affichage) : -- --capture <dossier> --stage <id> --state <etat> --quality <q> [--debug <mode>] [--views nom,nom]")
		return
	var views_file := FileAccess.open(ProjectSettings.globalize_path("res://../../../tools/godot/capture_track_views.json"), FileAccess.READ)
	if views_file == null:
		fail("capture_track_views.json introuvable.")
		return
	var views: Array = (JSON.parse_string(views_file.get_as_text()) as Dictionary).get(stage, [])
	if tour > 0 or views.is_empty():
		views = tour_views(tour if tour > 0 else 8)
	if only != "":
		var names := only.split(",")
		views = views.filter(func(v): return names.has(v["name"]))
	DirAccess.make_dir_recursive_absolute(output)
	DisplayServer.window_set_size(Vector2i(WIDTH, HEIGHT))

	var options := {"session.vehicle": VEHICLE, "session.stage": stage}
	if state == "mouille":
		options["weather.preset"] = "Constant"
		options["weather.intensity"] = 30
		options["weather.water"] = "4"
	else:
		options["weather.preset"] = "Dry"
		options["session.rubber"] = "race"
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	for i in 90:
		await process_frame
	var game := current_scene
	var cam := game.get_node_or_null("ChaseCamera") as Camera3D
	if game == null or cam == null:
		fail("Le circuit ne démarre pas.")
		return
	hide_interface(game)
	if state == "mouille":
		game.call("SetRainForVerification", 0.6)
	# Reglages optionnels : appliques seulement si le jeu expose la methode de verification.
	if quality != "Haut":
		if game.has_method("SetQualityForVerification"):
			game.call("SetQualityForVerification", quality)
		else:
			push_warning("RenderQualitySettings absent : --quality %s ignoré." % quality)
	if debug_mode != "":
		if game.has_method("SetRenderDebugForVerification"):
			game.call("SetRenderDebugForVerification", debug_mode)
		else:
			push_warning("SetRenderDebugForVerification absent : --debug %s ignoré." % debug_mode)
	if game.has_method("SetHeatHazeForVerification"):
		# Sec : chaleur forcee a 1 (la meteo par defaut est tiede) ; mouille : chaleur calculee, donc nulle.
		game.call("SetHeatHazeForVerification", 1.0 if state == "sec" else -1.0)
	var wait := 90 if state == "mouille" else 30
	for i in wait:
		await process_frame
	if state == "mouille":
		await create_timer(2.0).timeout

	# Camera dediee (la camera libre de ChaseCamera ne pose que par orbite autour de la voiture, sans position imposee),
	# comme les vues exterieures de capture_car_render.gd ; reglages optique repris de ChaseCamera.
	var external := Camera3D.new()
	external.fov = cam.fov
	external.near = cam.near
	external.far = cam.far
	external.keep_aspect = Camera3D.KEEP_HEIGHT
	# Chaine de post-traitement (ombres de nuages...) : posee sur la camera de jeu, partagee avec la camera de capture.
	if game.has_method("PostCompositorForVerification"):
		external.compositor = game.call("PostCompositorForVerification")
	game.add_child(external)
	external.make_current()
	var range: Vector2 = game.call("StageRangeForVerification")
	var gpu_line := ""
	var lot_lines := ""
	var aerial: Dictionary = {}
	var aerial_ms := 0
	for view in views:
		var station = view["station"]
		var meters: float = range.y if station is String else float(station)
		var pose: Transform3D = game.call("RoadViewForVerification", meters, float(view["offset"]), float(view["height"]),
			float(view["lookAhead"]), float(view["pitchDeg"]))
		if view.has("yawDeg"):  # cap tourne autour de la verticale (positif vers la gauche) : vue d'un objet hors de l'axe de la route
			pose.basis = Basis(Vector3.UP, deg_to_rad(float(view["yawDeg"]))) * pose.basis
		external.global_transform = pose
		if view.has("speed"):
			# Vue en mouvement (flou de mouvement) : camera avancee de speed * dt a chaque image, capture a la derniere des `frames` images.
			var moving_gpu := await capture_moving(game, external, view, meters, output.path_join("%s-%s-%s.png" % [stage, state, view["name"]]))
			if moving_gpu < 0.0:
				return
			print("GPU %s %s %s en mouvement gpu_ms=%.3f" % [stage, state, view["name"], moving_gpu])
			continue
		if not await capture(output.path_join("%s-%s-%s.png" % [stage, state, view["name"]])):
			return
		if view.get("gpu", false):
			# Vue de lot : temps GPU a la resolution de l'ecran de reference, puis retour a la taille de capture.
			DisplayServer.window_set_size(Vector2i(GPU_WIDTH, GPU_HEIGHT))
			for i in 5:
				await process_frame
			var lot_ms := await gpu_ms(60)
			print("GPU %s %s %s %dx%d gpu_ms=%.3f" % [stage, state, view["name"], root.size.x, root.size.y, lot_ms])
			lot_lines += "%s %s %s gpu_ms=%.3f vue=%s\n" % [stage, state, quality, lot_ms, view["name"]]
			DisplayServer.window_set_size(Vector2i(WIDTH, HEIGHT))
			for i in 5:
				await process_frame
		if view["name"] == "aerien":
			aerial = view
			aerial_ms = Time.get_ticks_msec()
		if view["name"] == "depart":
			var vegetation := game.find_child("VegetationField", true, false)
			if vegetation != null:
				var counts: Dictionary = vegetation.call("Stats")
				print("VEGETATION depart lod0=%d lod1=%d lod2=%d imp=%d caches=%d noeuds=%d" % [counts["lod0"], counts["lod1"], counts["lod2"], counts["imp"], counts["caches"], counts["noeuds"]])
			var gpu := await gpu_ms(60)
			gpu_line = "%s %s %s gpu_ms=%.3f\n" % [stage, state, quality, gpu]
	# Seconde image aerienne 20 s apres la premiere : montre la derive des nuages et de leurs ombres.
	if not aerial.is_empty():
		var remaining := 20000 - (Time.get_ticks_msec() - aerial_ms)
		if remaining > 0:
			await create_timer(remaining / 1000.0).timeout
		var station = aerial["station"]
		var meters: float = range.y if station is String else float(station)
		external.global_transform = game.call("RoadViewForVerification", meters, float(aerial["offset"]), float(aerial["height"]),
			float(aerial["lookAhead"]), float(aerial["pitchDeg"]))
		if not await capture(output.path_join("%s-%s-aerien-t20.png" % [stage, state])):
			return
	var file := FileAccess.open(output.path_join("gpu.txt"), FileAccess.READ_WRITE if FileAccess.file_exists(output.path_join("gpu.txt")) else FileAccess.WRITE)
	file.seek_end()
	file.store_string(gpu_line + lot_lines)
	file.close()
	print("CAPTURE OK ", output)
	quit(0)

# Tour d'inspection d'un circuit : `count` vues a hauteur de pilote reparties sur la route, puis trois vues hautes.
func tour_views(count: int) -> Array:
	var views: Array = [{"name": "depart", "station": "StartStation", "offset": 0, "height": 1.1, "lookAhead": 40, "pitchDeg": 0}]
	for i in count:
		views.append({"name": "tour%02d" % (i + 1), "station": (i + 0.5) / count, "offset": 0, "height": 1.6, "lookAhead": 45, "pitchDeg": -3})
	for i in 3:
		views.append({"name": "haut%d" % (i + 1), "station": 0.17 + 0.33 * i, "offset": 0, "height": 60, "lookAhead": 90, "pitchDeg": -45})
	return views

# Masque tout calque et tout controle de la scene de jeu (HUD).
func hide_interface(node: Node) -> void:
	for child in node.get_children():
		if child is CanvasLayer or child is Control:
			child.set("visible", false)
		else:
			hide_interface(child)

func capture(path: String) -> bool:
	for i in SETTLE_FRAMES:
		await process_frame
	await RenderingServer.frame_post_draw
	return save_image(path)

func save_image(path: String) -> bool:
	var image := root.get_texture().get_image()
	if image.get_width() != WIDTH or image.get_height() != HEIGHT:
		image.resize(WIDTH, HEIGHT, Image.INTERPOLATE_LANCZOS)
	if image.save_png(path) != OK:
		fail("Impossible d'enregistrer " + path)
		return false
	return true

# Avance la camera le long de la route de speed (m/s) * dt a chaque image ; capture a la derniere des view["frames"] images (en mouvement),
# puis mesure le temps GPU moyen sur 60 images encore en mouvement. Retourne le temps GPU (ms), ou -1 en cas d'echec.
func capture_moving(game: Node, external: Camera3D, view: Dictionary, start: float, path: String) -> float:
	var meters := start
	var last := Time.get_ticks_usec()
	for i in int(view["frames"]):
		var now := Time.get_ticks_usec()
		meters += float(view["speed"]) * (now - last) / 1e6
		last = now
		external.global_transform = game.call("RoadViewForVerification", meters, float(view["offset"]), float(view["height"]),
			float(view["lookAhead"]), float(view["pitchDeg"]))
		if i < int(view["frames"]) - 1:
			await process_frame
	await RenderingServer.frame_post_draw
	if not save_image(path):
		return -1.0
	var viewport := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(viewport, true)
	var total := 0.0
	for i in 70:
		var now := Time.get_ticks_usec()
		meters += float(view["speed"]) * (now - last) / 1e6
		last = now
		external.global_transform = game.call("RoadViewForVerification", meters, float(view["offset"]), float(view["height"]),
			float(view["lookAhead"]), float(view["pitchDeg"]))
		await process_frame
		if i >= 10:
			total += RenderingServer.viewport_get_measured_render_time_gpu(viewport)
	RenderingServer.viewport_set_measure_render_time(viewport, false)
	return total / 60.0

# Temps GPU moyen (ms) de la fenetre principale sur `frames` images.
func gpu_ms(frames: int) -> float:
	var viewport := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(viewport, true)
	for i in 10:
		await process_frame
	var total := 0.0
	for i in frames:
		await process_frame
		total += RenderingServer.viewport_get_measured_render_time_gpu(viewport)
	RenderingServer.viewport_set_measure_render_time(viewport, false)
	return total / frames

func fail(message: String) -> void:
	push_error(message)
	quit(1)
