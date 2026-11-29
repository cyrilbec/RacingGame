extends SceneTree

# Launch with --headless and an isolated APPDATA. The second process verifies the saved value.
func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if args.size() not in [2, 3] or args[0] not in ["write", "read"] or DisplayServer.get_name() != "headless":
		fail("Attendu : --headless --script verify_ffb_ui.gd -- write|read dossier_userdata_isolé [véhicule]")
		return
	if user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/ffb-ui-test/"):
		fail("Dossier utilisateur du test inattendu : " + user_data)
		return

	var vehicle := args[2] if args.size() == 3 else "2024_porsche_992_gt3_r"

	if args[0] == "write" and not await enable_simulated_output():
		return

	var scene: Node3D = load("res://Main.tscn").instantiate()
	scene.set("VehiclePackagePath", "res://vehicles/%s/vehicle.json" % vehicle)
	scene.set("StagePackageId", "imola_2024")
	if change_scene_to_node(scene) != OK:
		fail("La spéciale n’a pas démarré.")
		return
	await scene_changed
	var panel := scene.get_node_or_null("ForceFeedbackPanel")
	if panel == null:
		fail("La scène ne contient pas le hub FFB.")
		return
	var hub := panel.get_node("FfbHub") as Control
	var wheel := panel.get_node("WheelSettings") as Control
	var simulation_frequency := wheel.find_child("SimulationFrequency", true, false) as OptionButton
	var feedback_frequency := wheel.find_child("ForceFeedbackFrequency", true, false) as OptionButton
	if simulation_frequency == null or feedback_frequency == null:
		fail("Les sélecteurs de fréquence sont absents.")
		return
	if args[0] == "write":
		if simulation_frequency.get_selected_id() != 1000 or feedback_frequency.get_selected_id() != 360:
			fail("Fréquences par défaut attendues : 1 000 et 360 Hz.")
			return
		# Réglages JSON (plan 19) : simulation-settings.json, propriétés frequencyHz (physique) et forceFeedbackHz.
		var settings_file := FileAccess.open("user://simulation-settings.json", FileAccess.WRITE)
		settings_file.store_string(JSON.stringify({"frequencyHz": 800}))
		settings_file.close()
		var index := feedback_frequency.get_item_index(500)
		feedback_frequency.select(index)
		feedback_frequency.item_selected.emit(index)
		var saved = JSON.parse_string(FileAccess.get_file_as_string("user://simulation-settings.json"))
		if not saved is Dictionary or saved.get("frequencyHz") != 800 or saved.get("forceFeedbackHz") != 500:
			fail("La sauvegarde FFB doit conserver la configuration physique.")
			return
	elif simulation_frequency.get_selected_id() != 800 or feedback_frequency.get_selected_id() != 500:
		fail("Les fréquences enregistrées doivent être restaurées.")
		return
	var hub_gain := hub.find_child("GlobalGain", true, false) as Slider
	var wheel_gain := wheel.find_child("GlobalGain", true, false) as Slider
	var status := hub.find_child("OutputStatus", true, false) as Label
	var command := hub.find_child("SentCommand", true, false) as Label
	await create_timer(0.2).timeout
	tap(KEY_F7)
	await create_timer(0.08).timeout
	if not hub.visible or wheel.visible:
		fail("F7 doit afficher le hub seul.")
		return
	var expected_gain := 100 if args[0] == "write" else 63
	if hub_gain.value != expected_gain or wheel_gain.value != expected_gain:
		fail("Force globale initiale attendue : %d %%" % expected_gain)
		return
	if args[0] == "read":
		print("PASS  Force globale conservée au redémarrage (63 %).")
		call_deferred("quit")
		return

	key(KEY_LEFT)
	await create_timer(0.55).timeout
	var percent := command.text.trim_prefix("Consigne simulée").strip_edges().trim_suffix("%").strip_edges().replace(",", ".")
	if not status.text.begins_with("Sortie simulée") or not percent.is_valid_float() or is_zero_approx(percent.to_float()):
		fail("La chaîne simulée doit publier des consignes pendant la conduite. " + status.text)
		return
	hub_gain.value = 0
	await create_timer(0.12).timeout
	if wheel_gain.value != 0 or not status.text.begins_with("Force globale à 0 %") or command.text.contains("%"):
		fail("0 % doit synchroniser les deux vues et interrompre la sortie.")
		return
	tap(KEY_F8)
	await create_timer(0.08).timeout
	if hub.visible or not wheel.visible:
		fail("F8 doit afficher les réglages seuls.")
		return
	var titles := ["Poids de la direction", "Efforts latéraux", "Charge et route", "Freinage et motricité",
		"Mécanique de direction", "Détails", "Lissage"]
	var mixed := wheel.find_children("*", "HSlider", true, false)
	if mixed.size() != titles.size() + 1:
		fail("F8 doit proposer la force globale et %d curseurs de mélange (trouvés : %d)." % [titles.size(), mixed.size()])
		return
	for title in titles:
		var found := false
		for label in wheel.find_children("*", "Label", true, false):
			if (label as Label).text.begins_with(title):
				found = true
		if not found:
			fail("Curseur F8 absent : " + title)
			return
	for removed in ["Saturation de l", "Décrochage", "ABS", "Inertie virtuelle", "Frottement", "Bande basse"]:
		for label in wheel.find_children("*", "Label", true, false):
			if (label as Label).text.begins_with(removed):
				fail("Curseur F8 supprimé encore présent : " + removed)
				return
	wheel_gain.value = 63
	tap(KEY_F7)
	await create_timer(0.32).timeout
	if not hub.visible or hub_gain.value != 63 or not status.text.begins_with("Sortie simulée"):
		fail("Le nouveau gain doit s’appliquer dans la session courante.")
		return
	key(KEY_LEFT, false)
	tap(KEY_ESCAPE)
	await process_frame
	if wheel.visible or hub.visible:
		fail("Échap doit masquer le panneau.")
		return
	print("PASS  ", vehicle, " · hub et réglages, curseurs de mélange physiques, sortie simulée, gain en direct, zéro et fermeture.")
	call_deferred("quit")

# Le profil livré n'a pas de sortie FFB (mode désactivé, gain 0 %) : le test active la sortie simulée à 100 %
# par l'écran Commandes, comme un joueur, avant d'ouvrir la spéciale.
func enable_simulated_output() -> bool:
	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le menu principal ne se charge pas.")
		return false
	await scene_changed
	var options := menu.get_node_or_null("%ControlsButton") as Button
	if options == null:
		fail("Le bouton Options · Commandes est absent du menu.")
		return false
	options.pressed.emit()
	await process_frame
	var screen := menu.get_node_or_null("ControlsScreen")
	var mode := screen.find_child("FfbMode", true, false) as OptionButton if screen != null else null
	var gain := screen.find_child("ControlsGlobalGain", true, false) as Slider if screen != null else null
	var apply := screen.find_child("ApplyControls", true, false) as Button if screen != null else null
	if mode == null or gain == null or apply == null:
		fail("L’écran Commandes ne fournit pas le mode FFB, le gain global ou le bouton Appliquer.")
		return false
	if mode.selected != 0 or gain.value != 0:
		fail("Le profil livré doit avoir une sortie FFB désactivée à 0 % (mode %d, gain %d)." % [mode.selected, gain.value])
		return false
	mode.select(1)
	mode.item_selected.emit(1)
	gain.value = 100
	await process_frame
	if apply.disabled:
		fail("Le profil avec sortie simulée doit être applicable.")
		return false
	apply.pressed.emit()
	await process_frame
	var cancel := screen.find_child("CancelControls", true, false) as Button
	cancel.pressed.emit()
	await process_frame
	return true

func key(code: Key, pressed := true) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)

func tap(code: Key) -> void:
	key(code)
	key(code, false)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
