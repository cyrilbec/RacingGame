extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Verifie le rendu de la pluie et du pare-brise (Porsche par defaut, ou `--vehicle <id>`), avec affichage : vue interieure sous I 60,
# particules proportionnelles a l'intensite et inclinees par l'air relatif, aucune quand l'intensite est nulle ; eau du pare-brise :
# gouttes de la carte de hauteur = gouttes simulees, secteurs balayes (modele) plus secs que la vitre hors zone une fois les balais
# en vitesse rapide, surcout GPU du calque <= 1,0 ms ; captures dans artifacts/pluie/ ; temps GPU de l'image avec et sans pluie (information).

const INTENSITY := 0.6
const RAIN_MM_PER_H := 28.93  # 0,2 + 79,8 * 0,6^2
const OVERLAY_BUDGET_MS := 1.0

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() == "headless" or args.size() != 2 or args[0] != "--rain-render" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/rain-render-test/"):
		fail("Attendu : (avec affichage) --script verify_rain_render.gd -- --rain-render dossier_userdata_isolé")
		return
	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le sélecteur ne se charge pas.")
		return
	await scene_changed
	var vehicles := menu.get_node("%Vehicles") as ItemList
	var index := Verify.index_in(vehicles, vehicle_id)
	if index < 0:
		fail("Le véhicule %s est absent du sélecteur." % vehicle_id)
		return
	vehicles.select(index)
	menu.get_node("%StartButton").pressed.emit()
	for i in 20:
		await process_frame
	var game := current_scene
	var car := game.get_node_or_null("Vehicle")
	var cam := game.get_node_or_null("ChaseCamera")
	if car == null or cam == null:
		fail("Véhicule ou caméra introuvable.")
		return
	var guard := 0
	while int(cam.get("ViewIndex")) != 2 and guard < 4:
		cam.call("ToggleView")
		await process_frame
		await process_frame
		guard += 1
	if int(cam.get("ViewIndex")) != 2:
		fail("La vue intérieure est indisponible.")
		return
	var output := ProjectSettings.globalize_path("res://../../artifacts/pluie")
	DirAccess.make_dir_recursive_absolute(output)

	# Sans pluie : aucune particule.
	game.call("SetRainForVerification", 0.0)
	for i in 5:
		await process_frame
	var dry: Dictionary = game.call("RainState")
	if bool(dry["raining"]):
		fail("Des particules existent sans pluie : %s" % [dry])
		return
	var frame_dry := await gpu_ms(120)

	# Pluie I 60 : nombre proportionnel, trainees inclinees.
	game.call("SetRainForVerification", INTENSITY)
	for i in 10:
		await process_frame
	var wet: Dictionary = game.call("RainState")
	var expected := int(round(float(wet["max"]) * INTENSITY))
	if not bool(wet["raining"]) or absi(int(wet["particles"]) - expected) > 1:
		fail("Particules attendues %d : %s" % [expected, wet])
		return
	var direction: Vector3 = wet["direction"]
	if direction.y > -0.9:
		fail("Les traînées doivent tomber presque verticalement à l'arrêt : %s" % [direction])
		return
	var frame_wet := await gpu_ms(120)
	game.call("SetRainForVerification", 1.0)
	for i in 5:
		await process_frame
	var frame_max := await gpu_ms(120)
	var full: Dictionary = game.call("RainState")
	if absi(int(full["particles"]) - int(full["max"])) > 1:
		fail("Toutes les particules attendues à I 100 : %s" % [full])
		return
	game.call("SetRainForVerification", INTENSITY)
	for i in 5:
		await process_frame

	# Pare-brise, balais arrêtés : toute la vitre est mouillée.
	var stopped: Dictionary = car.call("DriveWindscreen", 0, RAIN_MM_PER_H, 40.0)
	if stopped.is_empty():
		fail("Le véhicule n'a pas d'eau sur le pare-brise (visual.nodes.windshield).")
		return
	if not coherent(stopped, "balais arrêtés") or float(stopped["model_swept"]) < 0.4 or not bool(stopped["overlay"]):
		fail("Balais arrêtés : couverture insuffisante ou incohérente : %s" % [stopped])
		return
	if int(stopped["drops"]) <= 0:
		fail("Balais arrêtés : aucune goutte simulée : %s" % [stopped])
		return
	# Surcout GPU du calque (carte de hauteur comprise), vitre mouillee, balais arretes.
	var sub := car.call("WindscreenViewportRid") as RID
	var with_overlay := await gpu_ms(120, sub)
	car.call("SetWindscreenOverlay", false)
	var without_overlay := await gpu_ms(120, RID())
	car.call("SetWindscreenOverlay", true)
	var overhead := with_overlay - without_overlay
	if overhead > OVERLAY_BUDGET_MS:
		fail("Surcoût GPU du calque %.3f ms > %.1f ms (avec %.3f, sans %.3f)" % [overhead, OVERLAY_BUDGET_MS, with_overlay, without_overlay])
		return
	if not await capture(output.path_join("pare-brise-arrete.png")):
		return
	# Balais en vitesse rapide : les secteurs balayés se vident, la vitre hors zone reste mouillée.
	var fast: Dictionary = car.call("DriveWindscreen", 3, RAIN_MM_PER_H, 8.0)
	if not coherent(fast, "balais rapides") or float(fast["model_swept"]) > 0.5 * float(stopped["model_swept"]) \
			or float(fast["model_unswept"]) < 0.4:
		fail("Balais rapides : secteurs balayés non effacés ou vitre hors zone vidée : %s" % [fast])
		return
	if not await capture(output.path_join("pare-brise-rapide.png")):
		return
	# Vue extérieure : particules visibles, aucune goutte sur l'objectif.
	while int(cam.get("ViewIndex")) != 0 and guard < 8:
		cam.call("ToggleView")
		await process_frame
		await process_frame
		guard += 1
	for i in 5:
		await process_frame
	if not await capture(output.path_join("pluie-exterieur.png")):
		return
	game.call("SetRainForVerification", 0.0)
	print("INFO  Pare-brise : couverture balayée %.2f (arrêtés) puis %.2f (rapides), hors zone %.2f / %.2f" % [
		float(stopped["model_swept"]), float(fast["model_swept"]), float(stopped["model_unswept"]), float(fast["model_unswept"])])
	print("INFO  Pare-brise simulé : %d gouttes, surcoût GPU %.3f ms" % [int(stopped["drops"]), overhead])
	print("INFO  Temps GPU de l'image : sec %.2f ms, I 60 (%d particules) %.2f ms, I 100 (%d) %.2f ms" % [
		frame_dry, int(wet["particles"]), frame_wet, int(full["particles"]), frame_max])
	print("PASS  Pluie et pare-brise : particules, gouttes simulées et captures dans %s" % output)
	quit(0)

# Les gouttes de la carte de hauteur sont celles du modele.
func coherent(state: Dictionary, label: String) -> bool:
	if int(state["drops"]) != int(state["instances"]):
		fail("%s : la carte de hauteur ne trace pas les gouttes du modèle : %s" % [label, state])
		return false
	return true

func capture(path: String) -> bool:
	for i in 3:
		await process_frame
	await RenderingServer.frame_post_draw
	if root.get_texture().get_image().save_png(path) != OK:
		fail("Impossible d'enregistrer " + path)
		return false
	return true

# Temps GPU moyen (ms) de la fenetre principale sur `frames` images.
func gpu_ms(frames: int, extra: RID = RID()) -> float:
	var viewport := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(viewport, true)
	if extra.is_valid():
		RenderingServer.viewport_set_measure_render_time(extra, true)
	for i in 10:
		await process_frame
	var total := 0.0
	for i in frames:
		await process_frame
		total += RenderingServer.viewport_get_measured_render_time_gpu(viewport)
		if extra.is_valid():
			total += RenderingServer.viewport_get_measured_render_time_gpu(extra)
	RenderingServer.viewport_set_measure_render_time(viewport, false)
	if extra.is_valid():
		RenderingServer.viewport_set_measure_render_time(extra, false)
	return total / frames

func fail(message: String) -> void:
	push_error(message)
	quit(1)
