extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Mesure le temps GPU du ciel qui avance (plan 90, prompt 07) : Road Atlanta, de 19 h 30 a 21 h 30 a la vitesse choisie.
# Une mesure par lancement (options « au prochain demarrage »), avec affichage, dossier utilisateur isole :
#   --script measure_sky_step_cost.gd -- --sky-gpu dossier_userdata_isole --rate 1|60 --realtime 0|1 [--stage <id>] [--quality Haut] [--seconds 120]
# --realtime 1 : « Ciel en temps reel » (F+21) actif ; 0 : coupe. Ref. de surcout : meme heure de depart a x1 (--rate 1).
# Fenetre 3440x1440, interface masquee, camera de poursuite du jeu, aucun adversaire, temps sec.
# Sortie : ligne INFO (gpu_ms moyen et pire image), artifacts/ciel-pas/gpu.txt (ajout), PASS.
# Mesure NON lancee a l'ecriture : la valeur « pire image » englobe les images ou un pas du ciel est publie ; a comparer au pire image de --realtime 0.

const WIDTH := 3440
const HEIGHT := 1440
const WARMUP := 60
const SETTLE := 240
const VEHICLE := "2024_porsche_992_gt3_r"
const START_MINUTES := 1170 # 19 h 30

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
	var stage := arg(raw, "--stage", "road_atlanta")
	var rate := arg(raw, "--rate", "60")
	var realtime := arg(raw, "--realtime", "1")
	var quality := arg(raw, "--quality", "Haut")
	var seconds := float(arg(raw, "--seconds", "120"))
	if DisplayServer.get_name() == "headless" or arg(raw, "--sky-gpu", "") == "" \
			or user_data != arg(raw, "--sky-gpu", "").replace("\\", "/").simplify_path() or not user_data.contains("/sky-gpu-test/"):
		fail("Attendu (avec affichage) : -- --sky-gpu dossier_userdata_isolé (contenant /sky-gpu-test/) --rate 1|60 --realtime 0|1")
		return
	var options := {
		"session.vehicle": VEHICLE, "session.stage": stage, "session.opponents": 0,
		"render.display": "Windowed", "render.quality": {"Bas": "Low", "Moyen": "Medium", "Haut": "High", "Ultra": "Ultra"}.get(quality, "High"),
		"time.mode": "Date", "time.date": int(Time.get_unix_time_from_datetime_dict({"year": 2026, "month": 12, "day": 24, "hour": 0, "minute": 0, "second": 0}) / 86400.0) + 719162,
		"time.local": START_MINUTES, "time.rate": rate,
		"render.set.sky_realtime": realtime,
		"weather.preset": "Dry",
	}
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
	DisplayServer.window_set_flag(DisplayServer.WINDOW_FLAG_BORDERLESS, true)
	DisplayServer.window_set_position(Vector2i.ZERO)
	DisplayServer.window_set_size(Vector2i(WIDTH, HEIGHT))
	for i in SETTLE:
		await process_frame
	var size := root.size
	if size != Vector2i(WIDTH, HEIGHT):
		fail("Resolution %dx%d au lieu de %dx%d." % [size.x, size.y, WIDTH, HEIGHT])
		return
	var stats := await gpu_stats(seconds)
	var line := "%s x%s realtime=%s %s %dx%d %.0fs images=%d gpu_ms_moy=%.3f gpu_ms_pire=%.3f" % [stage, rate, realtime, quality, size.x, size.y, seconds, stats.frames, stats.mean, stats.worst]
	print("INFO  " + line)
	var directory := ProjectSettings.globalize_path("res://../../../artifacts/ciel-pas")
	DirAccess.make_dir_recursive_absolute(directory)
	var path := directory.path_join("gpu.txt")
	var file := FileAccess.open(path, FileAccess.READ_WRITE if FileAccess.file_exists(path) else FileAccess.WRITE)
	if file != null:
		file.seek_end()
		file.store_string(line + "\n")
		file.close()
	print("PASS  Mesure GPU du ciel qui avance")
	quit(0)

func hide_interface(node: Node) -> void:
	for child in node.get_children():
		if child is CanvasLayer or child is Control:
			child.set("visible", false)
		else:
			hide_interface(child)

# Moyenne et pire image du temps GPU (ms) de la fenetre principale sur la duree reelle demandee, apres chauffe.
func gpu_stats(seconds: float) -> Dictionary:
	var main := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(main, true)
	for i in WARMUP:
		await process_frame
	var total := 0.0
	var worst := 0.0
	var frames := 0
	var start := Time.get_ticks_msec()
	while (Time.get_ticks_msec() - start) / 1000.0 < seconds:
		await process_frame
		var ms := RenderingServer.viewport_get_measured_render_time_gpu(main)
		total += ms
		worst = maxf(worst, ms)
		frames += 1
	RenderingServer.viewport_set_measure_render_time(main, false)
	return {"mean": total / maxi(frames, 1), "worst": worst, "frames": frames}

func fail(message: String) -> void:
	push_error(message)
	quit(1)
