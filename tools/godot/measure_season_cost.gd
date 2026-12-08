extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Mesure le cout des saisons (plan 91, prompt 11) : gpu_ms, memoire video et temps de chargement de la speciale.
# Une mesure par lancement, avec affichage, dossier utilisateur isole contenant /season-cost-test/ :
#   --script measure_season_cost.gd -- --season-cost dossier_userdata_isole --stage <id> --date 2026-01-15|2026-07-15 --seasons 0|1 [--quality Haut]
# Heure locale 14:00, meteo seche, voiture de depart. Fenetre 3440x1440, interface masquee, vue « depart » (comme measure_night_lights.gd).
# F+22 (render.fx.seasons) actif ou coupe : --seasons 1|0 ; time.season = Date dans les deux cas.
# Sortie : ligne INFO, artifacts/saisons-cout/cout.txt (ajout), PASS.

const WIDTH := 3440
const HEIGHT := 1440
const FRAMES := 180
const WARMUP := 60
const SETTLE := 240
const VEHICLE := "2024_porsche_992_gt3_r"
const LOCAL_MINUTES := 840

func _initialize() -> void:
	call_deferred("run")

func arg(raw: PackedStringArray, name: String, fallback: String) -> String:
	for i in raw.size() - 1:
		if raw[i] == name:
			return raw[i + 1]
	return fallback

func run() -> void:
	var raw := OS.get_cmdline_user_args()
	var user_data := Verify.user_data_dir()
	var stage := arg(raw, "--stage", "")
	var date := arg(raw, "--date", "")
	var seasons := arg(raw, "--seasons", "")
	var quality := arg(raw, "--quality", "Haut")
	var parts := date.split("-")
	if DisplayServer.get_name() == "headless" or arg(raw, "--season-cost", "") == "" or stage == "" or parts.size() != 3 or not (seasons == "0" or seasons == "1") \
			or user_data != arg(raw, "--season-cost", "").replace("\\", "/").simplify_path() or not user_data.contains("/season-cost-test/"):
		fail("Attendu (avec affichage) : -- --season-cost dossier_userdata_isolé (contenant /season-cost-test/) --stage <id> --date AAAA-MM-JJ --seasons 0|1")
		return
	var day := int(Time.get_unix_time_from_datetime_dict({"year": int(parts[0]), "month": int(parts[1]), "day": int(parts[2]), "hour": 0, "minute": 0, "second": 0}) / 86400.0) + 719162
	var options := {
		"session.vehicle": VEHICLE, "session.stage": stage, "session.opponents": 0,
		"render.display": "Windowed", "render.quality": {"Bas": "Low", "Moyen": "Medium", "Haut": "High", "Ultra": "Ultra"}.get(quality, "High"),
		"time.mode": "Date", "time.date": day, "time.local": LOCAL_MINUTES, "time.season": "Date",
		"render.fx.seasons": seasons == "1", "weather.preset": "Dry",
	}
	var started := Time.get_ticks_msec()
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	var game := current_scene
	var waited := 0
	while (game == null or game.get_node_or_null("ChaseCamera") == null) and waited < 3600:
		await process_frame
		waited += 1
		game = current_scene
	if game == null or game.get_node_or_null("ChaseCamera") == null:
		fail("Le circuit ne démarre pas.")
		return
	var load_s := (Time.get_ticks_msec() - started) / 1000.0
	for i in 90:
		await process_frame
	hide_interface(game)
	var cam := game.get_node("ChaseCamera") as Camera3D
	var external := Camera3D.new()
	external.fov = cam.fov
	external.near = cam.near
	external.far = cam.far
	external.keep_aspect = Camera3D.KEEP_HEIGHT
	if game.has_method("PostCompositorForVerification"):
		external.compositor = game.call("PostCompositorForVerification")
	game.add_child(external)
	external.make_current()
	var range: Vector2 = game.call("StageRangeForVerification")
	external.global_transform = game.call("RoadViewForVerification", range.y, 0.0, 1.1, 40.0, 0.0)
	DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_BORDERLESS, true)
	DisplayServer.window_set_position(Vector2i.ZERO)
	DisplayServer.window_set_size(Vector2i(WIDTH, HEIGHT))
	for i in SETTLE:
		await process_frame
	var size := root.size
	if size != Vector2i(WIDTH, HEIGHT):
		fail("Resolution %dx%d au lieu de %dx%d." % [size.x, size.y, WIDTH, HEIGHT])
		return
	var ms := await gpu_ms()
	var video_mb := int(Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED)) >> 20
	var line := "%s %s F+22=%s %s %dx%d gpu_ms=%.3f video_mem_mo=%d chargement_s=%.2f" % [stage, date, "actif" if seasons == "1" else "coupe", quality, size.x, size.y, ms, video_mb, load_s]
	print("INFO  " + line)
	var directory := ProjectSettings.globalize_path("res://../../../artifacts/saisons-cout")
	DirAccess.make_dir_recursive_absolute(directory)
	var path := directory.path_join("cout.txt")
	var file := FileAccess.open(path, FileAccess.READ_WRITE if FileAccess.file_exists(path) else FileAccess.WRITE)
	if file != null:
		file.seek_end()
		file.store_string(line + "\n")
		file.close()
	print("PASS  Mesure du cout des saisons")
	quit(0)

func hide_interface(node: Node) -> void:
	for child in node.get_children():
		if child is CanvasLayer or child is Control:
			child.set("visible", false)
		else:
			hide_interface(child)

func gpu_ms() -> float:
	var main := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(main, true)
	var total := 0.0
	for i in WARMUP + FRAMES:
		await process_frame
		if i >= WARMUP:
			total += RenderingServer.viewport_get_measured_render_time_gpu(main)
	RenderingServer.viewport_set_measure_render_time(main, false)
	return total / FRAMES

func fail(message: String) -> void:
	push_error(message)
	quit(1)
