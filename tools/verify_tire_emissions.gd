extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Verifie le rendu des emissions de pneus (Porsche par defaut, ou `--vehicle <id>`) : quatre roues equipees, aucune particule
# a l'arret ni en roulage sur bitume sec (compteurs constants), fumee a l'avant seulement pendant un blocage scripte (compteurs
# croissants des roues avant), aucune emission a la premiere image apres un reset. Les compteurs sont injectes par
# PresentTireEmissions, comme une image presentee ; la conversion elle-meme est testee en headless.

const TARMAC_DRY := 0

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--tire-emissions" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/tire-emissions-test/"):
		fail("Attendu : --headless --script verify_tire_emissions.gd -- --tire-emissions dossier_userdata_isolé")
		return

	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le sélecteur ne se charge pas.")
		return
	await scene_changed
	var vehicles := menu.get_node("%Vehicles") as ItemList
	var chosen := {}
	for index in vehicles.item_count:
		chosen[vehicles.get_item_text(index)] = index
	if not chosen.has(Verify.display_name(vehicle_id)):
		fail("Le véhicule %s est absent du sélecteur." % vehicle_id)
		return
	vehicles.select(chosen[Verify.display_name(vehicle_id)])
	menu.get_node("%StartButton").pressed.emit()
	await process_frame
	await process_frame
	var car := current_scene.get_node_or_null("Vehicle")
	if car == null:
		fail("Le véhicule est introuvable.")
		return

	# 1. Quatre roues équipées.
	if int(car.call("TireEmissionWheelCount")) != 4:
		fail("Les quatre roues doivent porter leurs émetteurs : %d." % int(car.call("TireEmissionWheelCount")))
		return

	# 2. À l'arrêt : le solveur publie des compteurs constants, rien ne sort.
	for i in 10:
		await process_frame
	for wheel in 4:
		if int(car.call("TireEmissionParticles", wheel)) != 0:
			fail("Particules à l'arrêt sur la roue %d." % wheel)
			return

	# Le reste se déroule sans attendre une image : aucune publication réelle ne s'intercale.
	var zero := Vector4.ZERO
	car.call("ResetPresentationForVerification")
	car.call("PresentTireEmissions", zero, zero, TARMAC_DRY)
	# 3. Roulage sur bitume sec : compteurs inchangés d'une image à l'autre.
	for i in 5:
		car.call("PresentTireEmissions", zero, zero, TARMAC_DRY)
	for wheel in 4:
		if int(car.call("TireEmissionParticles", wheel)) != 0:
			fail("Particules en roulage sur bitume sec sur la roue %d." % wheel)
			return

	# 4. Blocage des roues avant : la gomme du train avant augmente, pas celle de l'arrière.
	var smoke := Vector4.ZERO
	for i in 10:
		smoke.x += 0.001
		smoke.y += 0.001
		car.call("PresentTireEmissions", smoke, zero, TARMAC_DRY)
	var front_left := int(car.call("TireEmissionParticles", 0))
	var front_right := int(car.call("TireEmissionParticles", 1))
	if front_left <= 0 or front_right <= 0:
		fail("Le blocage doit émettre de la fumée à l'avant : %d / %d." % [front_left, front_right])
		return
	if int(car.call("TireEmissionParticles", 2)) != 0 or int(car.call("TireEmissionParticles", 3)) != 0:
		fail("L'arrière ne bloque pas : il ne doit rien émettre.")
		return

	# 5. Un reset ne laisse rien partir à la première image, même si les compteurs sont déjà élevés.
	car.call("ResetPresentationForVerification")
	car.call("PresentTireEmissions", Vector4(5.0, 5.0, 5.0, 5.0), Vector4(5.0, 5.0, 5.0, 5.0), TARMAC_DRY)
	for wheel in 4:
		if int(car.call("TireEmissionParticles", wheel)) != 0:
			fail("Émission à la première image après un reset sur la roue %d." % wheel)
			return

	# 6. Gerbes d'eau (plan 40) : la vue existe et ne dessine aucune brume au sec.
	var spray: Dictionary = current_scene.call("SprayState")
	if not bool(spray["exists"]) or int(spray["visible_puffs"]) != 0:
		fail("SprayView doit exister et ne dessiner aucune brume au sec : %s." % str(spray))
		return

	print("PASS  [%s] émissions de pneus : 4 roues, rien à l'arrêt ni en roulage sec, fumée avant au blocage (%d / %d particules), rien après reset" % [
		vehicle_id, front_left, front_right])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
