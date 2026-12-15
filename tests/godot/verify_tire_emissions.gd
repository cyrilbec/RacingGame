extends SceneTree

const Verify := preload("../../tools/godot/verify_vehicle.gd")

# Verifie le rendu des emissions de pneus (Porsche par defaut, ou `--vehicle <id>`) : quatre roues equipees, aucune particule
# a l'arret ni en roulage sur bitume sec (aucune particule comptee), fumee a l'avant seulement pendant un blocage scripte (particules
# comptees sur les roues avant). Les nombres de particules sont injectes par PresentTireEmissions, comme une image presentee ; la
# conversion des compteurs en particules (budgets, reset) est faite par l'hote et testee en headless.

const TARMAC_DRY := 0

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--tire-emissions" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/tire-emissions-test/"):
		fail("Attendu : --headless --script verify_tire_emissions.gd -- --tire-emissions dossier_userdata_isolé")
		return

	var error := Verify.start(root, {"session.vehicle": vehicle_id})
	if error != "":
		fail(error)
		return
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

	# 2. À l'arrêt : l'hôte ne compte aucune particule, rien ne sort.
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
	# 3. Roulage sur bitume sec : aucune particule comptée.
	for i in 5:
		car.call("PresentTireEmissions", zero, zero, TARMAC_DRY)
	for wheel in 4:
		if int(car.call("TireEmissionParticles", wheel)) != 0:
			fail("Particules en roulage sur bitume sec sur la roue %d." % wheel)
			return

	# 4. Blocage des roues avant : l'hôte compte de la fumée au train avant, pas à l'arrière.
	var smoke := Vector4(1.0, 1.0, 0.0, 0.0)
	for i in 10:
		car.call("PresentTireEmissions", smoke, zero, TARMAC_DRY)
	var front_left := int(car.call("TireEmissionParticles", 0))
	var front_right := int(car.call("TireEmissionParticles", 1))
	if front_left <= 0 or front_right <= 0:
		fail("Le blocage doit émettre de la fumée à l'avant : %d / %d." % [front_left, front_right])
		return
	if int(car.call("TireEmissionParticles", 2)) != 0 or int(car.call("TireEmissionParticles", 3)) != 0:
		fail("L'arrière ne bloque pas : il ne doit rien émettre.")
		return

	# 5. Gerbes d'eau : la vue existe et ne dessine aucune brume au sec.
	var spray: Dictionary = current_scene.call("SprayState")
	if not bool(spray["exists"]) or int(spray["visible_puffs"]) != 0:
		fail("SprayView doit exister et ne dessiner aucune brume au sec : %s." % str(spray))
		return

	print("PASS  [%s] émissions de pneus : 4 roues, rien à l'arrêt ni en roulage sec, fumée avant au blocage (%d / %d particules)" % [
		vehicle_id, front_left, front_right])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
