extends SceneTree

# Figements sur un tour (banc, propre a la machine) : rejoue un .rgreplay avec affichage, mesure chaque image et regroupe les images
# lentes en episodes situes sur le trace (progression, position). Lance par tools/godot/hitch-lap.ps1 (dossier utilisateur isole).
# Arguments : -- --hitch-lap <replay> [--threshold ms] [--fail ms] [--warmup s] [--max-seconds s] [--off Noeud1,Noeud2]
# --off coupe des noeuds de la scene de course par nom (process et affichage) pour isoler une cause : GrassBlades, RoadScatter,
# VegetationField, TracksideField, RoadReflectionProbes...

const Verify := preload("verify_vehicle.gd")

func _initialize() -> void:
	call_deferred("run")

func arg(raw: PackedStringArray, name: String, fallback: String) -> String:
	var i := raw.find(name)
	return raw[i + 1] if i >= 0 and i + 1 < raw.size() else fallback

func run() -> void:
	var raw := OS.get_cmdline_user_args()
	var path := arg(raw, "--hitch-lap", "")
	if path == "" or DisplayServer.get_name() == "headless":
		fail("Attendu (avec affichage) : -- --hitch-lap <replay> [--threshold ms] [--fail ms] [--warmup s] [--off a,b]")
		return
	var threshold := float(arg(raw, "--threshold", "50"))
	var fail_ms := float(arg(raw, "--fail", "250"))
	var warmup := float(arg(raw, "--warmup", "15"))

	# La requete de session (`--session`, ecrite par hitch-lap.ps1) porte le rejeu.
	var previous := current_scene
	Verify.enter_race(root)
	for i in 240:
		await process_frame
		if current_scene != null and current_scene != previous and current_scene.get_node_or_null("ReplayController") != null:
			break
	var game := current_scene
	if game == null or game == previous or game.get_node_or_null("ReplayController") == null:
		fail("La scene de rejeu ne demarre pas.")
		return
	var controller := game.get_node("ReplayController")
	var car := game.get_node("Vehicle") as Node3D
	print("INFO  %s sur %s, verdict %s %s" % [controller.get("VehicleId"), controller.get("StageId"), controller.get("Verdict"), controller.get("VerdictMessage")])

	# Chargement en pause : sondes, vegetation et paves du depart se construisent hors mesure.
	controller.call("TogglePause")
	await create_timer(warmup).timeout
	var off := arg(raw, "--off", "")
	if off != "":
		for name in off.split(","):
			var node := game.find_child(name, true, false)
			if node == null:
				print("INFO  noeud absent : " + name)
				continue
			node.process_mode = Node.PROCESS_MODE_DISABLED
			node.visible = false
			print("INFO  coupe : " + name)
	var route := arg(raw, "--fly", "")
	if route != "":
		await fly(game, car, route, float(arg(raw, "--step", "0.8")))
		return
	controller.call("TogglePause")
	# --uncapped : ni synchro ni plafond, le temps d'image est le coût réel (sinon arrondi à la période de l'écran).
	if raw.has("--uncapped"):
		DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
		Engine.max_fps = 0

	var frames := PackedFloat32Array()
	var profile_ms := PackedFloat64Array()
	var profile_gpu := PackedFloat64Array()
	var profile_n := PackedInt32Array()
	profile_ms.resize(50)
	profile_gpu.resize(50)
	# Fil principal (_process et _physics_process de tous les nœuds) et rendu côté CPU (préparation de l'image, vues).
	var profile_process := PackedFloat64Array()
	var profile_render := PackedFloat64Array()
	profile_process.resize(50)
	profile_render.resize(50)
	profile_n.resize(50)
	# Temps GPU mesuré par le moteur (vue principale et sous-vues : rétroviseurs, écrans), insensible à la synchro et au fil principal.
	var viewports: Array[RID] = [root.get_viewport_rid()]
	for sub in root.find_children("*", "SubViewport", true, false):
		viewports.append((sub as SubViewport).get_viewport_rid())
	for rid in viewports:
		RenderingServer.viewport_set_measure_render_time(rid, true)
	var episodes := []
	var current := {}
	# Repère de hitch-lap.ps1 -Trace : le rejeu part, la trace peut s'attacher au processus du jeu.
	print("FIL   debut, pid %d" % OS.get_process_id())
	var last := Time.get_ticks_usec()
	var start := last
	var limit_s := float(arg(raw, "--max-seconds", "900"))
	# Allocations managées en course, comptées après --alloc-after s de roulage (le départ remplit encore des pavés) : fil principal
	# (exact) et tous fils, collections du ramasse-miettes. Échec si le fil principal dépasse --alloc-budget Ko/s (budget nul : aussi
	# à la moindre collection).
	var alloc_after := float(arg(raw, "--alloc-after", "5"))
	var alloc_budget := float(arg(raw, "--alloc-budget", "0"))
	var alloc_from_us := 0
	var alloc_main := 0
	var alloc_total := 0
	var alloc_gc := 0
	while not controller.get("HasEnded") and (Time.get_ticks_usec() - start) / 1e6 < limit_s:
		await process_frame
		if alloc_from_us == 0 and (Time.get_ticks_usec() - start) / 1e6 >= alloc_after:
			alloc_from_us = Time.get_ticks_usec()
			alloc_main = game.call("MainThreadAllocatedBytesForVerification")
			alloc_total = game.call("TotalAllocatedBytesForVerification")
			alloc_gc = game.call("CollectionsForVerification")
		var now := Time.get_ticks_usec()
		var ms := (now - last) / 1000.0
		last = now
		frames.append(ms)
		# Profil du tour : temps d'image moyen par tranche de 2 % de progression (chute durable, pas seulement les figements).
		var bucket := clampi(int(float(controller.get("StageProgress")) * 50.0), 0, 49)
		profile_ms[bucket] += ms
		for rid in viewports:
			profile_gpu[bucket] += RenderingServer.viewport_get_measured_render_time_gpu(rid)
			profile_render[bucket] += RenderingServer.viewport_get_measured_render_time_cpu(rid)
		profile_render[bucket] += RenderingServer.get_frame_setup_time_cpu()
		profile_process[bucket] += (Performance.get_monitor(Performance.TIME_PROCESS) + Performance.get_monitor(Performance.TIME_PHYSICS_PROCESS)) * 1000.0
		profile_n[bucket] += 1
		if ms <= threshold:
			if not current.is_empty():
				episodes.append(current)
				current = {}
			continue
		var p := car.global_position
		if current.is_empty():
			current = {"from": controller.get("StageProgress"), "x": p.x, "z": p.z, "frames": 0, "worst": 0.0, "total": 0.0}
		current["to"] = controller.get("StageProgress")
		current["frames"] += 1
		current["worst"] = maxf(current["worst"], ms)
		current["total"] += ms
	if not current.is_empty():
		episodes.append(current)
	if not controller.get("HasEnded"):
		print("INFO  rejeu non termine apres %.0f s : mesure partielle" % limit_s)
	if frames.is_empty():
		fail("Aucune image mesuree.")
		return

	var worst := 0.0
	for episode in episodes:
		worst = maxf(worst, episode["worst"])
		print("FIGEMENT  progression %.3f a %.3f  pos (%.0f ; %.0f)  images %d  pire %.0f ms  cumul %.0f ms" % [
			episode["from"], episode["to"], episode["x"], episode["z"], episode["frames"], episode["worst"], episode["total"]])
	for i in 50:
		if profile_n[i] > 0:
			print("PROFIL  progression %.2f  images %d  moyenne %.2f ms  gpu %.2f ms  process %.2f ms  rendu cpu %.2f ms" % [i / 50.0, profile_n[i],
				profile_ms[i] / profile_n[i], profile_gpu[i] / profile_n[i], profile_process[i] / profile_n[i], profile_render[i] / profile_n[i]])
	var sorted := frames.duplicate()
	sorted.sort()
	var total := 0.0
	for ms in frames:
		total += ms
	print("PERF  images %d  moyenne %.2f ms  p99 %.2f ms  pire %.1f ms  episodes > %.0f ms : %d  memoire video %.0f Mo" % [
		frames.size(), total / frames.size(), sorted[int(sorted.size() * 0.99)], sorted[sorted.size() - 1], threshold, episodes.size(),
		Performance.get_monitor(Performance.RENDER_VIDEO_MEM_USED) / 1048576.0])
	var alloc_failure := ""
	if alloc_from_us > 0:
		var seconds := maxf(0.001, (Time.get_ticks_usec() - alloc_from_us) / 1e6)
		var main_kb := (int(game.call("MainThreadAllocatedBytesForVerification")) - alloc_main) / 1024.0
		var total_kb := (int(game.call("TotalAllocatedBytesForVerification")) - alloc_total) / 1024.0
		var collections := int(game.call("CollectionsForVerification")) - alloc_gc
		print("ALLOC  %.0f s de course  fil principal %.1f Ko (%.2f Ko/s)  tous fils %.1f Ko (%.2f Ko/s)  collections %d" % [
			seconds, main_kb, main_kb / seconds, total_kb, total_kb / seconds, collections])
		if main_kb / seconds > alloc_budget or (alloc_budget <= 0.0 and collections > 0):
			alloc_failure = "fil principal %.2f Ko/s alloues en course (budget %.2f Ko/s)" % [main_kb / seconds, alloc_budget]
	if worst > fail_ms:
		fail("Image de %.0f ms (plafond %.0f ms) : voir les lignes FIGEMENT." % [worst, fail_ms])
		return
	if alloc_failure != "":
		fail("Allocations : " + alloc_failure + " (sites : hitch-lap.ps1 -Trace puis nettrace_spikes.cs).")
		return
	print("PASS  aucune image au-dela de %.0f ms" % fail_ms)
	quit()

# --fly <route.json> : session en pause, une camera parcourt la ligne mediane du trace (1,2 m au-dessus, regard vers l'avant) a
# --step metres par image ; temps d'image moyen et pire par tranche de 2 % du tour, independant du rejeu et du pilote.
func fly(game: Node, car: Node3D, route_path: String, step: float) -> void:
	var data = JSON.parse_string(FileAccess.get_file_as_string(route_path))
	if data == null or not data.has("frames"):
		fail("Trace illisible : " + route_path)
		return
	var points := PackedVector3Array()
	var stations := PackedFloat32Array()
	for f in data["frames"]:
		var c = f["center"]
		points.append(Vector3(-float(c["y"]), float(c["z"]), -float(c["x"])))  # ISO 8855 vers Godot (CoordinateConverter)
		stations.append(float(f["station"]))
	var length := stations[stations.size() - 1]
	print("INFO  survol : %d points, %.0f m, depart %s, voiture %s" % [points.size(), length, points[0], car.global_position])
	# Sans synchro ni plafond : le cout reel de chaque image, pas la cadence de l'ecran.
	DisplayServer.window_set_vsync_mode(DisplayServer.VSYNC_DISABLED)
	Engine.max_fps = 0
	# Camera libre : la presentation replace la voiture a chaque image, elle reste sur la grille (ni retroviseurs ni voiture mesures).
	var cam := Camera3D.new()
	var view := game.get_viewport().get_camera_3d()
	if view != null:
		cam.fov = view.fov
		cam.far = view.far
		cam.near = view.near
	game.add_child(cam)
	cam.current = true
	var sum := PackedFloat64Array()
	var worst := PackedFloat32Array()
	var count := PackedInt32Array()
	sum.resize(50)
	worst.resize(50)
	count.resize(50)
	var prims := PackedFloat64Array()
	var shadow_prims := PackedFloat64Array()
	var draws := PackedFloat64Array()
	prims.resize(50)
	shadow_prims.resize(50)
	draws.resize(50)
	var s := 0.0
	var i := 0
	var last := Time.get_ticks_usec()
	var all := PackedFloat32Array()
	while s < length:
		while i < points.size() - 2 and stations[i + 1] < s:
			i += 1
		var t := clampf((s - stations[i]) / maxf(0.001, stations[i + 1] - stations[i]), 0.0, 1.0)
		var p := points[i].lerp(points[i + 1], t)
		var ahead := points[mini(i + 8, points.size() - 1)]
		cam.global_position = p + Vector3.UP * 1.2
		if ahead.distance_to(p) > 0.5:
			cam.look_at(ahead + Vector3.UP * 1.2, Vector3.UP)
		await process_frame
		var now := Time.get_ticks_usec()
		var ms := (now - last) / 1000.0
		last = now
		var b := clampi(int(s / length * 50.0), 0, 49)
		sum[b] += ms
		var vp := game.get_viewport()
		prims[b] += vp.get_render_info(Viewport.RENDER_INFO_TYPE_VISIBLE, Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME) \
			+ vp.get_render_info(Viewport.RENDER_INFO_TYPE_SHADOW, Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME)
		shadow_prims[b] += vp.get_render_info(Viewport.RENDER_INFO_TYPE_SHADOW, Viewport.RENDER_INFO_PRIMITIVES_IN_FRAME)
		draws[b] += vp.get_render_info(Viewport.RENDER_INFO_TYPE_VISIBLE, Viewport.RENDER_INFO_DRAW_CALLS_IN_FRAME)
		count[b] += 1
		worst[b] = maxf(worst[b], ms)
		all.append(ms)
		s += step
	for b in 50:
		if count[b] > 0:
			var k := clampi(int(stations.bsearch(b * length / 50.0)), 0, points.size() - 1)
			print("PROFIL  progression %.2f  station %4.0f m  pos (%.0f ; %.0f)  images %d  moyenne %.2f ms  pire %.1f ms  primitives %.2f M (ombres %.2f M)  dessins %.0f" % [
				b / 50.0, b * length / 50.0, points[k].x, points[k].z, count[b], sum[b] / count[b], worst[b],
				prims[b] / count[b] / 1e6, shadow_prims[b] / count[b] / 1e6, draws[b] / count[b]])
	all.sort()
	print("PERF  survol : images %d  mediane %.2f ms  p99 %.2f ms  pire %.1f ms" % [all.size(), all[all.size() / 2], all[int(all.size() * 0.99)], all[all.size() - 1]])
	print("PASS  survol termine")
	quit()

func fail(message: String) -> void:
	print("FAIL  " + message)
	quit(1)
