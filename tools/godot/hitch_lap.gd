extends SceneTree

# Figements sur un tour (banc, propre a la machine) : rejoue un .rgreplay avec affichage, mesure chaque image et regroupe les images
# lentes en episodes situes sur le trace (progression, position). Lance par tools/godot/hitch-lap.ps1 (dossier utilisateur isole).
# Arguments : -- --hitch-lap <replay> [--threshold ms] [--fail ms] [--warmup s] [--max-seconds s] [--off Noeud1,Noeud2]
# --off coupe des noeuds de la scene de course par nom (process et affichage) pour isoler une cause : GrassBlades, RoadScatter,
# VegetationField, TracksideField, RoadReflectionProbes...

var setup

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

	setup = load("res://Assembly/SessionSetup.cs").new()
	root.add_child(setup)
	var previous := current_scene
	if not setup.StartReplay(path):
		fail("Rejeu refuse : " + str(setup.Status))
		return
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
	controller.call("TogglePause")

	var frames := PackedFloat32Array()
	var episodes := []
	var current := {}
	var last := Time.get_ticks_usec()
	var start := last
	var limit_s := float(arg(raw, "--max-seconds", "900"))
	while not controller.get("HasEnded") and (Time.get_ticks_usec() - start) / 1e6 < limit_s:
		await process_frame
		var now := Time.get_ticks_usec()
		var ms := (now - last) / 1000.0
		last = now
		frames.append(ms)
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
	var sorted := frames.duplicate()
	sorted.sort()
	var total := 0.0
	for ms in frames:
		total += ms
	print("PERF  images %d  moyenne %.2f ms  p99 %.2f ms  pire %.1f ms  episodes > %.0f ms : %d" % [
		frames.size(), total / frames.size(), sorted[int(sorted.size() * 0.99)], sorted[sorted.size() - 1], threshold, episodes.size()])
	if worst > fail_ms:
		fail("Image de %.0f ms (plafond %.0f ms) : voir les lignes FIGEMENT." % [worst, fail_ms])
		return
	print("PASS  aucune image au-dela de %.0f ms" % fail_ms)
	quit()

func fail(message: String) -> void:
	print("FAIL  " + message)
	quit(1)
