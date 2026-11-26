extends SceneTree

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--tires-ui":
		fail("Attendu : --headless --script verify_tires_ui.gd -- --tires-ui dossier_userdata_isolé")
		return
	if user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/tires-ui-test/"):
		fail("Dossier utilisateur de test inattendu : " + user_data)
		return

	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if not check(change_scene_to_node(menu) == OK, "Le menu principal ne se charge pas."):
		return
	await scene_changed
	var start := menu.get_node_or_null("%StartButton") as Button
	if not check(start != null and not start.disabled, "Le départ de la spéciale n’est pas disponible."):
		return
	start.pressed.emit()
	await scene_changed
	await process_frame
	var hud := root.find_child("MinimalHud", true, false)
	if not check(hud != null, "Le HUD de conduite est absent."):
		return
	var tires := hud.get_node_or_null("TireTemperaturePanel")
	if not check(tires != null, "Le panneau de pneus est absent."):
		return
	for corner in ["AVG", "AVD", "ARG", "ARD"]:
		var drawing := tires.find_child("TireDrawing_" + corner, true, false)
		if not check(drawing is Control and drawing.custom_minimum_size.x >= 60.0,
				"Le dessin du pneu " + corner + " manque ou est trop petit pour rester lisible."):
			return
	if not check(tires.find_child("TireOptimalWindows", true, false) != null and
			tires.find_child("TireTemperatureLegend", true, false) != null,
			"Les fenêtres thermiques ou la légende des températures sont absentes."):
		return
	var options := hud.find_child("OptionsButton", true, false) as Button
	if not check(options != null and
			hud.find_child("InputBars", true, false) != null,
			"Les options ou les indicateurs de commandes du HUD ont disparu."):
		return
	options.pressed.emit()
	await process_frame
	if not check(root.find_child("ControlsScreen", true, false) != null,
			"Le bouton Options du HUD n’ouvre plus l’écran Commandes."):
		return
	print("PASS  panneau pneus, quatre roues et éléments HUD conservés")
	quit()

func check(condition: bool, message: String) -> bool:
	if condition:
		return true
	fail(message)
	return false

func fail(message: String) -> void:
	push_error(message)
	quit(1)
