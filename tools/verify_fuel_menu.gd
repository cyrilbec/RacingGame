extends SceneTree

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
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
	if not check(vehicles != null and slider != null and value != null and driver != null,
			"Le curseur d'essence ou le poids du pilote manque au menu."):
		return

	# Poids du pilote : 80 kg par défaut, de 40 à 150 kg.
	if not check(driver.value == 80.0 and driver.min_value == 40.0 and driver.max_value == 150.0,
			"Le poids du pilote doit valoir 80 kg avec des bornes de 40 à 150 kg."):
		return

	var porsche := find_vehicle(vehicles, "Porsche")
	if not check(porsche >= 0, "Porsche introuvable dans la liste."):
		return

	select_vehicle(vehicles, porsche)
	if not check(slider.max_value == 117.0 and slider.value == 59.0 and slider.editable,
			"Porsche : 117 L maximum et 59 L par défaut attendus (%s, %s)." % [slider.max_value, slider.value]):
		return
	if not check(value.text.begins_with("59 L") and value.text.contains(" kg"),
			"Porsche : texte inattendu « %s »." % value.text):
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
	select_vehicle(vehicles, find_vehicle(vehicles, "Porsche"))
	if not check(slider.value == 30.0, "Porsche : le choix de 30 L doit être mémorisé (%s)." % slider.value):
		return
	if not check(driver.value == 95.0, "Le poids du pilote doit être mémorisé (%s)." % driver.value):
		return
	print("PASS  menu : curseur d'essence par véhicule et poids du pilote mémorisés")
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
