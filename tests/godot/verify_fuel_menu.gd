extends SceneTree

const Verify := preload("../../tools/godot/verify_vehicle.gd")

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--fuel-menu":
		fail("Attendu : --headless --script verify_fuel_menu.gd -- --fuel-menu dossier_userdata_isolé")
		return
	if user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/fuel-menu-test/"):
		fail("Dossier utilisateur de test inattendu : " + user_data)
		return

	var error := Verify.start(root, {
		"session.vehicle": vehicle_id,
		"session.stage": "sebring",
		"session.fuel": 30.0,
		"session.driverMass": 95.0,
		"session.rubber": "race",
		"session.compound": "wet",
		"weather.preset": "Random",
		"weather.seed": 4242,
		"weather.scale": "2",
		"weather.water": "3",
	})
	if not check(error == "", error):
		return
	await process_frame
	await process_frame
	var game := current_scene
	if not check(game != null and game.get("StagePackageId") == "sebring", "La partie ne démarre pas sur Sebring."):
		return
	# Carburant embarqué : 30 L à 0,735 kg/L ; poids du pilote ; état de piste « Course » (carte de piste de Sebring).
	var fuel = game.get("FuelLoadKg")
	# Masse volumique du carburant du package (essence 0,735 kg/L, éthanol de l'IndyCar 0,790 kg/L).
	var density := float(Verify.manifest(vehicle_id).get("physics", {}).get("fuel", {}).get("densityKgPerLiter", 0.735))
	if not check(fuel != null and absf(float(fuel) - 30.0 * density) < 0.01,
			"%s : carburant embarqué inattendu (%s kg, 30 L à %s kg/L attendus)." % [vehicle_id, fuel, density]):
		return
	var driver = game.get("DriverMassKg")
	if not check(driver != null and is_equal_approx(float(driver), 95.0), "Le poids du pilote embarqué doit valoir 95 kg (%s)." % [driver]):
		return
	if not check(is_equal_approx(float(game.get("RubberLevel")), 1.0), "Le niveau Course doit être transmis à la scène de conduite."):
		return
	print("PASS  [%s] partie : carburant embarqué, poids du pilote et état de piste transmis" % vehicle_id)
	quit()

func check(condition: bool, message: String) -> bool:
	if condition:
		return true
	fail(message)
	return false

func fail(message: String) -> void:
	push_error(message)
	quit(1)
