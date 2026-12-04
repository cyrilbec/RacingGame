extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Runs the normal controls screen against separate scriptable peripherals.
func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--controls-simulator":
		fail("Attendu : --headless --script verify_controls_simulator.gd -- --controls-simulator dossier_userdata_isolé")
		return
	if user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/controls-simulator-test/"):
		fail("Attendu : --headless --script verify_controls_simulator.gd -- --controls-simulator dossier_userdata_isolé")
		return

	var simulator := root.get_node_or_null("ControlsHost/ControlsSimulation")
	if not check(simulator != null, "Le backend simulé est absent."):
		return
	var error := Verify.start(root, {})
	if not check(error == "", "La partie ne démarre pas : " + error):
		return
	await scene_changed
	root.find_child("OptionsButton", true, false).pressed.emit()
	await process_frame
	var screen := root.find_child("ControlsScreen", true, false)
	if not check(screen != null, "L’écran Commandes est absent."):
		return
	button(screen, "Nouveau").pressed.emit()
	if not check(field(screen, "ControlsGlobalGain").value == 0, "Un nouveau profil matériel démarre à 0 %."):
		return
	simulator.call("SetAxis", "pedals", 1, 55000.0)
	simulator.call("SetAxis", "handbrake", 0, 4000.0)
	await create_timer(0.15).timeout
	if not await bind_axis(screen, simulator, "Direction", "base", 0, [-24000.0, 3000.0, 28500.0]):
		return
	simulator.call("SetAxis", "base", 0, 3000.0)
	if not await bind_axis(screen, simulator, "Accélérer", "pedals", 0, [0.0, 62000.0]):
		return
	simulator.call("SetAxis", "pedals", 0, 0.0)
	if not await bind_axis(screen, simulator, "Freiner", "pedals", 1, [55000.0, 4300.0]):
		return
	simulator.call("SetAxis", "pedals", 1, 55000.0)
	if not await bind_axis(screen, simulator, "Embrayage", "pedals", 2, [0.0, 61000.0]):
		return
	simulator.call("SetAxis", "pedals", 2, 0.0)
	if not await bind_axis(screen, simulator, "Frein à main", "handbrake", 0, [4000.0, 42000.0]):
		return
	simulator.call("SetAxis", "handbrake", 0, 24000.0)
	await create_timer(0.12).timeout
	var actions := field(screen, "ControlActions") as ItemList
	var handbrake_text := actions.get_item_text(actions.get_selected_items()[0])
	if not check(handbrake_text.contains("52 %"), "Le frein à main doit afficher une valeur intermédiaire. " + handbrake_text):
		return
	simulator.call("SetAxis", "handbrake", 0, 4000.0)
	select_option(screen, "ClutchMode", 1)
	select_option(screen, "TransmissionMode", 1)
	if not await bind_button(screen, simulator, "Monter un rapport", "rim", 0, false):
		return
	if not await bind_button(screen, simulator, "Descendre un rapport", "rim", 1, false):
		return
	field(screen, "ControlsTabs").current_tab = 3
	await create_timer(0.12).timeout
	var requested := field(screen, "PreviewRequestedGear") as Label
	simulator.call("SetButton", "rim", 0, true)
	await create_timer(0.35).timeout
	if not check(requested.text.ends_with("· 1"), "Une palette maintenue doit produire une seule demande."):
		return
	simulator.call("SetButton", "rim", 0, false)
	field(screen, "ControlsTabs").current_tab = 0
	select_option(screen, "TransmissionMode", 2)
	if not await bind_button(screen, simulator, "Rapport 1", "shifter", 1, true):
		return
	if not await bind_button(screen, simulator, "Rapport 2", "shifter", 2, true):
		return
	if not await bind_button(screen, simulator, "Marche arrière", "shifter", 7, true):
		return
	if not await bind_button(screen, simulator, "Point mort", "rim", 2, false):
		return
	if not await bind_button(screen, simulator, "Démarrer le moteur", "rim", 3, false):
		return

	field(screen, "ControlsTabs").current_tab = 3
	await create_timer(0.1).timeout
	simulator.call("SetButton", "shifter", 1, true)
	await create_timer(0.15).timeout
	if not check(requested.text.ends_with("· 1"), "Le cran maintenu doit demander le rapport 1."):
		return
	simulator.call("SetButton", "shifter", 2, true)
	await create_timer(0.15).timeout
	if not check(requested.text.ends_with("· N") and field(screen, "PreviewGate").text.contains("Plusieurs crans"),
			"Deux crans simultanés doivent demander le point mort."):
		return
	simulator.call("SetButton", "shifter", 1, false)
	simulator.call("SetButton", "shifter", 2, false)
	if not await verify_device_selection(screen, simulator):
		return
	field(screen, "ControlsTabs").current_tab = 2
	select_option(screen, "FfbMode", 1)
	field(screen, "StartFeedbackTest").pressed.emit()
	await create_timer(0.2).timeout
	if not check(field(screen, "FeedbackStatus").text == "Essai simulé en cours.",
			"L’essai volontaire doit démarrer avec un gain de conduite de 0 %."):
		return
	field(screen, "StopFeedbackTest").pressed.emit()
	await create_timer(0.15).timeout
	if not check(not field(screen, "StartFeedbackTest").disabled, "Arrêter doit terminer l’essai."):
		return
	field(screen, "ApplyControls").pressed.emit()
	if not check(field(screen, "ControlsStatus").text.contains("appliqué et enregistré"),
			"Le profil simulé doit être sauvegardé. " + field(screen, "ControlsStatus").text):
		return
	field(screen, "CancelControls").pressed.emit()
	await process_frame
	simulator.call("SetAxis", "pedals", 1, 4300.0)
	var stage: Node3D = load("res://Main.tscn").instantiate()
	stage.set("VehiclePackagePath", "res://vehicles/2024_porsche_992_gt3_r/vehicle.json")
	stage.set("StagePackageId", "imola_2024")
	if not check(change_scene_to_node(stage) == OK, "La spéciale ne se charge pas."):
		return
	await scene_changed
	if not await wait_for_gear(stage, "N"):
		fail("La spéciale doit stabiliser le point mort avant une demande en H.")
		return
	# Une pédale tenue à sa valeur d’acquisition (ici le frein à 4300, posé avant le chargement) reste au repos
	# tant que sa valeur brute n’a pas varié (ControlsHost.GatePedals) : elle ne doit pas freiner la voiture.
	if not check(hud_pedal(stage, "FREIN") == 0, "Une pédale jamais bougée depuis l’acquisition doit rester au repos."):
		return
	# Le conducteur enfonce ensuite le frein : le mouvement arme la pédale, qui est lue normalement.
	simulator.call("SetAxis", "pedals", 1, 55000.0)
	await create_timer(0.1).timeout
	simulator.call("SetAxis", "pedals", 1, 4300.0)
	await create_timer(0.1).timeout
	if not check(hud_pedal(stage, "FREIN") == 100, "Le frein enfoncé après avoir bougé doit être pris en compte."):
		return
	# La boîte à crabots de la Porsche engage sans embrayage. Le refus « débrayez ou accordez le régime »
	# ne concerne que les boîtes synchronisées : GearChangeScenarios.DelayedEngagement le couvre en headless.
	simulator.call("SetButton", "shifter", 1, true)
	if not await wait_for_gear(stage, "1"):
		fail("Le rapport 1 doit être engagé en spéciale (%s)." % hud_text(stage))
		return
	simulator.call("SetAxis", "pedals", 2, 0.0)
	await create_timer(0.7).timeout
	var stopped_rpm := hud_rpm(stage)
	if not check(stopped_rpm >= 0 and stopped_rpm < 25, "Le moteur doit caler avec le frein et l’embrayage relâché."):
		return
	simulator.call("SetAxis", "pedals", 2, 61000.0)
	await create_timer(0.1).timeout
	simulator.call("SetButton", "rim", 3, true)
	await create_timer(0.1).timeout
	simulator.call("SetButton", "rim", 3, false)
	await create_timer(0.45).timeout
	if not check(hud_rpm(stage) > 700 and stage_gear(stage, "1"), "Le démarreur doit relancer le moteur sans réinitialiser la spéciale."):
		return
	simulator.call("SetAxis", "pedals", 1, 55000.0)
	simulator.call("SetConnected", "shifter", false)
	await create_timer(0.25).timeout
	if not check(stage_gear(stage, "N"), "Déconnecter la boîte doit engager le point mort."):
		return
	simulator.call("SetConnected", "shifter", true)
	simulator.call("SetButton", "shifter", 2, true)
	await create_timer(0.25).timeout
	if not check(stage_gear(stage, "N"), "Une position à la reconnexion doit attendre la confirmation."):
		return

	escape_key(true)
	escape_key(false)
	await create_timer(0.08).timeout
	screen = stage.get_node_or_null("ControlsScreen")
	if not check(screen != null, "La spéciale doit permettre de confirmer la boîte."):
		return
	field(screen, "ControlsTabs").current_tab = 3
	await create_timer(0.15).timeout
	var confirm := button(screen, "Confirmer la position de la boîte en H")
	if not check(confirm != null and confirm.is_visible_in_tree(), "La demande de confirmation doit être visible."):
		return
	confirm.pressed.emit()
	field(screen, "CancelControls").pressed.emit()
	await create_timer(0.5).timeout
	if not check(stage_gear(stage, "2"), "La position confirmée doit engager le rapport 2."):
		return
	print("PASS  Commandes simulées · cinq périphériques, calibrations, palettes, crans en H, FFB et reconnexion")
	quit()

func bind_axis(screen: Node, simulator: Node, action: String, device: String, code: int, values: Array) -> bool:
	if not choose_action(screen, action):
		return false
	field(screen, "BindAxis").pressed.emit()
	await create_timer(0.7).timeout
	# Start with motion from rest. The first measurement then sets the desired endpoint.
	simulator.call("SetAxis", device, code, values[0] if values.size() == 3 else values[1])
	await create_timer(0.5).timeout
	for value in values:
		simulator.call("SetAxis", device, code, value)
		await create_timer(0.23).timeout
		var measure := button(screen, "Mesurer")
		if not check(measure != null and not measure.disabled, "Mesure indisponible pour " + action):
			return false
		measure.pressed.emit()
	await process_frame
	if not check(screen.get_node_or_null("Commandes/CaptureOverlay") == null, "Calibration incomplète pour " + action):
		return false
	return true

func bind_button(screen: Node, simulator: Node, action: String, device: String, code: int, maintained: bool) -> bool:
	if not choose_action(screen, action):
		return false
	field(screen, "BindPrimary").pressed.emit()
	await create_timer(0.7).timeout
	simulator.call("SetButton", device, code, true)
	await create_timer(0.5).timeout
	if maintained:
		var gate := button(screen, "Cran maintenu")
		if not check(gate != null, "Identification du cran indisponible pour " + action):
			return false
		gate.pressed.emit()
	simulator.call("SetButton", device, code, false)
	await process_frame
	return check(screen.get_node_or_null("Commandes/CaptureOverlay") == null, "Affectation incomplète pour " + action)

func choose_action(screen: Node, label: String) -> bool:
	var items := field(screen, "ControlActions") as ItemList
	for index in items.item_count:
		if items.get_item_text(index).begins_with(label):
			items.select(index)
			items.item_selected.emit(index)
			return true
	return check(false, "Action absente : " + label)

func verify_device_selection(screen: Node, simulator: Node) -> bool:
	var devices := field(screen, "ControlDevices") as OptionButton
	var output := field(screen, "FfbDevice") as OptionButton
	var actuator := field(screen, "FfbActuator") as OptionButton
	field(screen, "ControlsTabs").current_tab = 1
	var base_index := -1
	for index in devices.item_count:
		if devices.get_item_text(index) == "Base de direction simulée":
			base_index = index
	if not check(base_index >= 0, "La base détectée doit figurer dans Périphériques."):
		return false
	select_option(screen, "ControlDevices", base_index)
	field(screen, "ControlsTabs").current_tab = 2
	select_option(screen, "FfbMode", 2)
	if not check(not output.disabled and output.item_count == 2, "Seule la base avec actionneur doit être proposée en DirectInput."):
		return false
	select_option(screen, "FfbDevice", 1)
	root.focus_exited.emit()
	await create_timer(0.12).timeout
	var selection_retained := devices.selected >= 0 and devices.get_item_text(devices.selected) == "Base de direction simulée"
	var output_retained := not output.disabled and output.selected == 1 and not actuator.disabled and actuator.selected == 0
	root.focus_entered.emit()
	if not check(selection_retained and output_retained, "Une interruption de lecture ne doit pas vider les listes ni effacer les sélections (périphérique=%s, sortie FFB=%s)." % [selection_retained, output_retained]):
		return false
	simulator.call("SetConnected", "base", false)
	await create_timer(0.12).timeout
	if not check(output.disabled and output.item_count == 1 and output.get_item_text(0).contains("indisponible"), "Une base débranchée doit disparaître des choix tout en conservant sa référence."):
		return false
	simulator.call("SetConnected", "base", true)
	await create_timer(0.12).timeout
	return check(not output.disabled and output.selected == 1 and actuator.selected == 0, "La sélection FFB doit être retrouvée au rebranchement.")

func select_option(screen: Node, field_name: String, index: int) -> void:
	var option := field(screen, field_name) as OptionButton
	option.select(index)
	option.item_selected.emit(index)

func stage_gear(stage: Node, gear: String) -> bool:
	return hud_has_text(stage, "GEAR  " + gear)

func hud_has_text(stage: Node, expected: String) -> bool:
	for label in stage.get_node("MinimalHud").find_children("*", "Label", true, false):
		if label.text.begins_with(expected):
			return true
	return false

func wait_for_gear(stage: Node, gear: String) -> bool:
	var deadline := Time.get_ticks_msec() + 2000
	while not stage_gear(stage, gear) and Time.get_ticks_msec() < deadline:
		await process_frame
	return stage_gear(stage, gear)

func hud_text(stage: Node) -> String:
	var lines: PackedStringArray = []
	for label in stage.get_node("MinimalHud").find_children("*", "Label", true, false):
		if label.visible and not label.text.is_empty():
			lines.append(label.text)
	return " | ".join(lines)

func hud_rpm(stage: Node) -> int:
	for label in stage.get_node("MinimalHud").find_children("*", "Label", true, false):
		if label.text.begins_with("RPM  "):
			return label.text.trim_prefix("RPM  ").to_int()
	return -1

## Remplissage (0 à 100) de la jauge de pédale du HUD identifiée par son libellé (GAZ, FREIN, EMBR., MAIN).
func hud_pedal(stage: Node, name: String) -> int:
	for label in stage.get_node("MinimalHud").find_children("*", "Label", true, false):
		if label.text == name and label.get_parent().get_child(0) is ProgressBar:
			return int(label.get_parent().get_child(0).value)
	return -1

func escape_key(pressed: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = KEY_ESCAPE
	event.keycode = KEY_ESCAPE
	event.pressed = pressed
	Input.parse_input_event(event)

func button(parent: Node, label: String) -> Button:
	for candidate in parent.find_children("*", "Button", true, false):
		if candidate.text == label:
			return candidate as Button
	return null

func field(parent: Node, field_name: String):
	return parent.find_child(field_name, true, false)

func check(condition: bool, message: String) -> bool:
	if not condition:
		fail(message)
	return condition

func fail(message: String) -> void:
	push_error(message)
	quit(1)
