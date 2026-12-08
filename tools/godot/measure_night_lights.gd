extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Mesure le temps GPU du jeu de jour puis de nuit (plan 89, prompt 12), meme circuit, memes adversaires, meme meteo.
# Une mesure par lancement (le moment est une option « au prochain demarrage ») ; avec affichage, dossier utilisateur isole :
#   --script measure_night_lights.gd -- --night-gpu dossier_userdata_isole --stage <id> --moment jour|nuit --night-opponents <n> --rain 0|1 [--quality Haut]
# Jour : 12 h 00 ; nuit : 23 h 00, le 24 decembre 2026 (pleine lune). Pluie forte : Constante, intensite 90, sol detrempe.
# Fenetre 3440x1440 (ecran de reference), interface masquee, voiture de depart, camera de poursuite du jeu.
# Temps GPU = fenetre principale (viewport_get_measured_render_time_gpu), 180 images apres 60 de chauffe.
# Sortie : ligne INFO, artifacts/nuit-lune/gpu.txt (ajout), PASS.

const WIDTH := 3440
const HEIGHT := 1440
const FRAMES := 180
const WARMUP := 60
const SETTLE := 240
const VEHICLE := "2024_porsche_992_gt3_r"
const DAY_MINUTES := 720
const NIGHT_MINUTES := 1380

func _initialize() -> void:
	call_deferred("run")

func arg(raw: PackedStringArray, name: String, fallback: String) -> String:
	for i in raw.size() - 1:
		if raw[i] == name:
			return raw[i + 1]
	return fallback

func arg_list(raw: PackedStringArray, name: String) -> PackedStringArray:
	var found := PackedStringArray()
	for i in raw.size() - 1:
		if raw[i] == name:
			found.append(raw[i + 1])
	return found

func run() -> void:
	var raw := OS.get_cmdline_user_args()
	var user_data := Verify.user_data_dir()
	var stage := arg(raw, "--stage", "")
	var moment := arg(raw, "--moment", "")
	var opponents := int(arg(raw, "--night-opponents", "0"))
	var rain := arg(raw, "--rain", "0") == "1"
	var quality := arg(raw, "--quality", "Haut")
	if DisplayServer.get_name() == "headless" or arg(raw, "--night-gpu", "") == "" or stage == "" or not (moment == "jour" or moment == "nuit") \
			or user_data != arg(raw, "--night-gpu", "").replace("\\", "/").simplify_path() or not user_data.contains("/night-gpu-test/"):
		fail("Attendu (avec affichage) : -- --night-gpu dossier_userdata_isolé (contenant /night-gpu-test/) --stage <id> --moment jour|nuit --night-opponents <n> --rain 0|1")
		return
	var options := {
		"session.vehicle": VEHICLE, "session.stage": stage, "session.opponents": opponents,
		"render.display": "Windowed", "render.quality": {"Bas": "Low", "Moyen": "Medium", "Haut": "High", "Ultra": "Ultra"}.get(quality, "High"),
		# Numero de jour de DateOnly : jours depuis 0001-01-01 ; 719162 = 1970-01-01.
		"time.mode": "Date", "time.date": int(Time.get_unix_time_from_datetime_dict({"year": 2026, "month": 12, "day": 24, "hour": 0, "minute": 0, "second": 0}) / 86400.0) + 719162,
		"time.local": NIGHT_MINUTES if moment == "nuit" else DAY_MINUTES,
	}
	# Reglages supplementaires (decomposition du cout) : --set id=valeur, repetable.
	for i in raw.size() - 1:
		if raw[i] == "--set" and raw[i + 1].contains("="):
			options[raw[i + 1].get_slice("=", 0)] = raw[i + 1].get_slice("=", 1)
	if rain:
		options["weather.preset"] = "Constant"
		options["weather.intensity"] = 90
		options["weather.water"] = "4"
	else:
		options["weather.preset"] = "Dry"
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	for i in 90:
		await process_frame
	var game := current_scene
	if game == null or game.get_node_or_null("ChaseCamera") == null:
		fail("Le circuit ne démarre pas.")
		return
	hide_interface(game)
	if rain:
		game.call("SetRainForVerification", 0.9)
	# Vue « depart » de capture_track_views.json (comme le client Unreal) : sur la route a la station de depart, 1,10 m, cap droit devant.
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
	var extras := arg_list(raw, "--set")
	var line := "%s %s adversaires=%d pluie=%s %s %dx%d gpu_ms=%.3f%s" % [stage, moment, opponents, "forte" if rain else "non", quality, size.x, size.y, ms, (" " + " ".join(extras)) if not extras.is_empty() else ""]
	print("INFO  " + line)
	var directory := ProjectSettings.globalize_path("res://../../../artifacts/nuit-lune")
	DirAccess.make_dir_recursive_absolute(directory)
	var path := directory.path_join("gpu.txt")
	var file := FileAccess.open(path, FileAccess.READ_WRITE if FileAccess.file_exists(path) else FileAccess.WRITE)
	if file != null:
		file.seek_end()
		file.store_string(line + "\n")
		file.close()
	print("PASS  Mesure GPU de nuit")
	quit(0)

# Masque tout calque et tout controle de la scene de jeu (HUD).
func hide_interface(node: Node) -> void:
	for child in node.get_children():
		if child is CanvasLayer or child is Control:
			child.set("visible", false)
		else:
			hide_interface(child)

# Temps GPU moyen (ms) de la fenetre principale.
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
