extends SceneTree

# Run write/read in separate Godot processes with the same isolated APPDATA.
func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if args.size() != 2 or args[0] not in ["write", "read"] or DisplayServer.get_name() != "headless":
		fail("Attendu : --headless --script verify_controls_ui.gd -- write|read dossier_userdata_isolé")
		return
	if user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/controls-ui-test/"):
		fail("Dossier utilisateur de test inattendu : " + user_data)
		return

	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le menu principal ne se charge pas.")
		return
	await scene_changed
	var options := menu.get_node_or_null("%ControlsButton") as Button
	if not check(options != null, "Le bouton Options · Commandes est absent du menu."):
		return
	options.pressed.emit()
	await process_frame
	var screen := menu.get_node_or_null("ControlsScreen")
	if not check(screen != null, "L’écran Commandes ne s’ouvre pas depuis le menu."):
		return
	var initial_focus: Control = get_root().gui_get_focus_owner()
	joy_axis(JOY_AXIS_LEFT_Y, 1.0)
	joy_axis(JOY_AXIS_LEFT_Y, 0.0)
	await process_frame
	if not check(get_root().gui_get_focus_owner() == initial_focus,
			"Un mouvement d’axe ne doit pas déplacer le focus dans l’écran Commandes."):
		return
	var fov := field(screen, "InteriorFov") as SpinBox
	if not check(fov != null and fov.min_value == 10.0 and fov.max_value == 100.0 and fov.step == 1.0,
			"Le champ FOV intérieur doit exister, borné à 10–100° par pas de 1°."):
		return
	if not check(field(screen, "ResetFov") is Button and field(screen, "ResetSeat") is Button,
			"Les boutons de réinitialisation du FOV et du siège (véhicule courant) doivent exister."):
		return
	if args[0] == "read":
		if not check(is_equal_approx(fov.value, 49.0), "Le FOV intérieur doit valoir 49° par défaut."):
			return
		if not check(field(screen, "ControlsProfileName").text == "Clavier séquentiel UI",
				"Le profil appliqué ne réapparaît pas au redémarrage."):
			return
		if not choose_action(screen, "Monter un rapport"):
			return
		if not check(screen_contains(screen, "Clavier · E"), "L’affectation ne réapparaît pas au redémarrage."):
			return
		if not check(field(screen, "InputHudEnabled").button_pressed, "La préférence du HUD doit réapparaître au redémarrage."):
			return
		if not choose_action(screen, "Afficher/masquer les commandes"):
			return
		if not check(screen_contains(screen, "Clavier · F6"), "Le raccourci HUD doit réapparaître au redémarrage."):
			return
		if not choose_action(screen, "Aéro active"):
			return
		if not check(screen_contains(screen, "Clavier · K"), "La commande aéro doit réapparaître au redémarrage."):
			return
		print("PASS  Commandes · profil et affectation persistés")
		quit()
		return

	var saved_name: String = field(screen, "ControlsProfileName").text
	field(screen, "ControlsProfileName").text = "Brouillon abandonné"
	field(screen, "ControlsProfileName").text_changed.emit("Brouillon abandonné")
	field(screen, "CancelControls").pressed.emit()
	await process_frame
	options.pressed.emit()
	await process_frame
	screen = menu.get_node_or_null("ControlsScreen")
	if not check(field(screen, "ControlsProfileName").text == saved_name, "Annuler doit revenir au profil actif."):
		return
	field(screen, "ControlsProfileName").text = "Clavier séquentiel UI"
	field(screen, "ControlsProfileName").text_changed.emit("Clavier séquentiel UI")
	field(screen, "InputHudEnabled").button_pressed = true
	field(screen, "InputHudEnabled").toggled.emit(true)
	var transmission := field(screen, "TransmissionMode") as OptionButton
	transmission.select(1)
	transmission.item_selected.emit(1)
	if not choose_action(screen, "Monter un rapport"):
		return
	field(screen, "BindPrimary").pressed.emit()
	await process_frame
	if not check(screen_contains(screen, "Mesure du repos"), "La mesure de repos doit précéder la capture."):
		return
	key(KEY_ESCAPE, true)
	key(KEY_ESCAPE, false)
	await create_timer(0.08).timeout
	if not check(screen.get_node_or_null("Commandes/CaptureOverlay") == null, "Échap doit annuler la capture seule."):
		return
	field(screen, "BindPrimary").pressed.emit()
	await create_timer(0.7).timeout
	key(KEY_E, true)
	await create_timer(0.1).timeout
	key(KEY_E, false)
	await create_timer(0.4).timeout
	if not check(screen_contains(screen, "Clavier · E"), "La touche E doit être affectée à Monter un rapport."):
		return
	if not choose_action(screen, "Afficher/masquer les commandes"):
		return
	field(screen, "BindPrimary").pressed.emit()
	await create_timer(0.7).timeout
	key(KEY_F6, true)
	await create_timer(0.1).timeout
	key(KEY_F6, false)
	await create_timer(0.4).timeout
	if not check(screen_contains(screen, "Clavier · F6"), "F6 doit être affecté au basculement du HUD."):
		return
	if not choose_action(screen, "Aéro active"):
		return
	field(screen, "BindPrimary").pressed.emit()
	await create_timer(0.7).timeout
	key(KEY_K, true)
	await create_timer(0.1).timeout
	key(KEY_K, false)
	await create_timer(0.4).timeout
	if not check(screen_contains(screen, "Clavier · K"), "K doit être affecté à l’aéro active."):
		return

	field(screen, "ControlsTabs").current_tab = 3
	await create_timer(0.15).timeout
	var request := field(screen, "PreviewRequestedGear") as Label
	key(KEY_E, true)
	await create_timer(0.35).timeout
	if not check(request.text.ends_with("· 1"), "Une palette ou touche tenue doit produire une seule demande."):
		return
	key(KEY_E, false)
	await create_timer(0.15).timeout
	key(KEY_E, true)
	await create_timer(0.15).timeout
	key(KEY_E, false)
	if not check(request.text.ends_with("· 2"), "Un nouvel appui doit produire la demande suivante."):
		return
	var apply := field(screen, "ApplyControls") as Button
	if not check(not apply.disabled, "Le profil numérique valide doit être applicable."):
		return
	apply.pressed.emit()
	if not check(screen_contains(screen, "appliqué et enregistré"), "L’interface doit confirmer la sauvegarde."):
		return

	field(screen, "CancelControls").pressed.emit()
	await process_frame
	var stage: Node3D = load("res://Main.tscn").instantiate()
	stage.set("VehiclePackagePath", "res://vehicles/2024_porsche_992_gt3_r/vehicle.json")
	stage.set("StagePackageId", "imola_2024")
	if change_scene_to_node(stage) != OK:
		fail("La spéciale ne se charge pas.")
		return
	await scene_changed
	var aero := field(stage.get_node("MinimalHud"), "ActiveAero") as Label
	if not check(aero != null, "Le HUD doit fournir un témoin d’aéro active."):
		return
	# La Porsche n'a pas d'aéro active : le témoin doit rester masqué une fois le HUD alimenté.
	await create_timer(0.5).timeout
	if not check(not aero.visible, "Le HUD ne doit pas afficher d’aéro active pour une voiture qui n’en a pas (%s)." % aero.text):
		return
	key(KEY_ESCAPE, true)
	key(KEY_ESCAPE, false)
	await create_timer(0.08).timeout
	var stage_screen := stage.get_node_or_null("ControlsScreen")
	if not check(stage_screen != null, "Échap doit ouvrir les commandes en spéciale."):
		return
	if not check(field(stage_screen, "ControlsProfileName").text == "Clavier séquentiel UI",
			"La spéciale doit partager le profil appliqué dans le menu."):
		return
	key(KEY_ESCAPE, true)
	key(KEY_ESCAPE, false)
	await create_timer(0.08).timeout
	if not check(stage.get_node_or_null("ControlsScreen") == null or not stage_screen.get_node("Commandes").visible,
			"Échap doit fermer les commandes en spéciale."):
		return
	print("PASS  Commandes · menu, annulation, capture clavier, aperçu séquentiel, application et accès en spéciale")
	quit()

func choose_action(screen: Node, label: String) -> bool:
	var actions := field(screen, "ControlActions") as ItemList
	for index in actions.item_count:
		if actions.get_item_text(index).begins_with(label):
			actions.select(index)
			actions.item_selected.emit(index)
			return true
	return check(false, "Action absente : " + label)

func field(root: Node, field_name: String):
	return root.find_child(field_name, true, false)

func screen_contains(root: Node, value: String) -> bool:
	for label in root.find_children("*", "Label", true, false):
		if String(label.text).contains(value):
			return true
	return false

func key(code: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func joy_axis(axis: JoyAxis, value: float) -> void:
	var event := InputEventJoypadMotion.new()
	event.device = 0
	event.axis = axis
	event.axis_value = value
	Input.parse_input_event(event)
	Input.flush_buffered_events()

func check(condition: bool, message: String) -> bool:
	if not condition:
		fail(message)
	return condition

func fail(message: String) -> void:
	push_error(message)
	quit(1)
