extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Capacite (L) et charge par defaut (L) attendues dans le curseur d'essence : reservoir / densite 0,735 kg/L, demi-plein.
const EXPECTED_FUEL := {
	"2024_porsche_992_gt3_r": [117.0, 59.0],
	"mercedes_amg_gt3": [120.0, 60.0],
}

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--fuel-menu":
		fail("Attendu : --headless --script verify_fuel_menu.gd -- --fuel-menu dossier_userdata_isolé")
		return
	if user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/fuel-menu-test/"):
		fail("Dossier utilisateur de test inattendu : " + user_data)
		return

	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if not check(change_scene_to_node(menu) == OK, "Le menu principal ne se charge pas."):
		return
	await scene_changed
	var vehicles := menu.get_node_or_null("%Vehicles") as ItemList
	var slider := menu.get_node_or_null("%FuelSlider") as HSlider
	var value := menu.get_node_or_null("%FuelValue") as Label
	var driver := menu.get_node_or_null("%DriverMass") as SpinBox
	var stages := menu.get_node_or_null("%Stages") as OptionButton
	var rubber := menu.get_node_or_null("%RubberLevel") as OptionButton
	if not check(vehicles != null and slider != null and value != null and driver != null and stages != null and rubber != null,
			"Un contrôle du menu (essence, pilote ou état de piste) manque."):
		return
	if not check(rubber.item_count == 3 and rubber.get_item_text(0) == "Neuve"
			and rubber.get_item_text(1) == "Essais" and rubber.get_item_text(2) == "Course",
			"L'état de piste doit proposer Neuve, Essais et Course."):
		return

	# La piste sans carte doit désactiver le choix. Toute piste avec carte permet les trois niveaux.
	var mapped_stage := -1
	for stage_index in stages.item_count:
		stages.select(stage_index)
		stages.item_selected.emit(stage_index)
		if rubber.disabled:
			if not check(menu.get("SelectedRubberLevel") == 0.0,
					"Un circuit sans carte doit conserver le niveau Neuve."):
				return
			continue
		mapped_stage = stage_index
		break
	if mapped_stage >= 0:
		for level_index in 3:
			rubber.select(level_index)
			rubber.item_selected.emit(level_index)
			if not check(is_equal_approx(menu.get("SelectedRubberLevel"), level_index * 0.5),
					"Le niveau de piste sélectionné n'est pas transmis (%d)." % level_index):
				return

	# Poids du pilote : 80 kg par défaut, de 40 à 150 kg.
	if not check(driver.value == 80.0 and driver.min_value == 40.0 and driver.max_value == 150.0,
			"Le poids du pilote doit valoir 80 kg avec des bornes de 40 à 150 kg."):
		return

	var car := Verify.index_in(vehicles, vehicle_id)
	if not check(car >= 0 and EXPECTED_FUEL.has(vehicle_id), "%s introuvable dans la liste ou sans attente d'essence." % vehicle_id):
		return
	var capacity: float = EXPECTED_FUEL[vehicle_id][0]
	var default_load: float = EXPECTED_FUEL[vehicle_id][1]

	select_vehicle(vehicles, car)
	if not check(slider.max_value == capacity and slider.value == default_load and slider.editable,
			"%s : %s L maximum et %s L par défaut attendus (%s, %s)." % [vehicle_id, capacity, default_load, slider.max_value, slider.value]):
		return
	if not check(value.text.begins_with("%d L" % int(default_load)) and value.text.contains(" kg"),
			"%s : texte inattendu « %s »." % [vehicle_id, value.text]):
		return

	# Les choix sont retrouvés au retour dans le menu pendant la session.
	driver.value = 95.0
	slider.value = 30.0
	var again: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if not check(change_scene_to_node(again) == OK, "Le menu ne se recharge pas."):
		return
	await scene_changed
	vehicles = again.get_node("%Vehicles") as ItemList
	slider = again.get_node("%FuelSlider") as HSlider
	driver = again.get_node("%DriverMass") as SpinBox
	stages = again.get_node("%Stages") as OptionButton
	rubber = again.get_node("%RubberLevel") as OptionButton
	if mapped_stage >= 0:
		stages.select(mapped_stage)
		stages.item_selected.emit(mapped_stage)
		if not check(is_equal_approx(again.get("SelectedRubberLevel"), 1.0),
				"Le niveau Course doit être persistant pour le circuit sélectionné."):
			return
	select_vehicle(vehicles, Verify.index_in(vehicles, vehicle_id))
	if not check(slider.value == 30.0, vehicle_id + " : le choix de 30 L doit être mémorisé (%s)." % slider.value):
		return
	if not check(driver.value == 95.0, "Le poids du pilote doit être mémorisé (%s)." % driver.value):
		return
	if mapped_stage >= 0:
		again.get_node("%StartButton").pressed.emit()
		await scene_changed
		if not check(current_scene != null and current_scene.get("RubberLevel") == 1.0,
				"Le niveau Course doit être transmis à la scène de conduite."):
			return
	print("PASS  [%s] menu : essence, poids du pilote et état de piste mémorisés" % vehicle_id)
	quit()

func find_vehicle(vehicles: ItemList, fragment: String) -> int:
	for index in vehicles.item_count:
		if vehicles.get_item_text(index).contains(fragment):
			return index
	return -1

func select_vehicle(vehicles: ItemList, index: int) -> void:
	vehicles.select(index)
	vehicles.item_selected.emit(index)

func check(condition: bool, message: String) -> bool:
	if condition:
		return true
	fail(message)
	return false

func fail(message: String) -> void:
	push_error(message)
	quit(1)
