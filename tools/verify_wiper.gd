extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Verifie (Porsche par defaut, ou `--vehicle <id>` en dernier argument) que la voiture declare ses essuie-glaces (visual.wipers, marqueur WiperPivot) et que le balai bouge sous le vent et les accelerations :
# immobile a l'arret, plaque sur la vitre a haute vitesse et au freinage, devie par un vent de travers ; puis le moteur : Off immobile, Low balaie son amplitude dans la vitre,
# retour au repos en Off, un balayage depuis Off. Verifie aussi la peluche du retroviseur
# (visual.keychain) : presente, reagit a ForceKeychain, absente quand l'option est desactivee ou que le marqueur manque.

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--wiper" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/wiper-test/"):
		fail("Attendu : --headless --script verify_wiper.gd -- --wiper dossier_userdata_isolé")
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
	if car == null or not bool(car.call("HasWiper")):
		fail("L'essuie-glace de %s n'est pas résolu (visual.wipers ou marqueur WiperPivot introuvable)." % vehicle_id)
		return

	var level := Vector3(0, 8.7, 0)
	var rest: Dictionary = car.call("ForceWiper", Vector3.ZERO, level, 2.0)
	if float(rest["tip"]) > 0.001:
		fail("Le balai bouge à l'arrêt : %s" % [rest])
		return
	var fast: Dictionary = car.call("ForceWiper", Vector3(0, 0, 83.0), level, 5.0)  # 300 km/h
	if float(fast["lift"]) != 0.0:
		fail("Le balai décolle de la vitre à 300 km/h : %s" % [fast])
		return
	var braking: Dictionary = car.call("ForceWiper", Vector3(0, 0, 70.0), Vector3(0, -5.2, 30.0), 3.0)  # freinage de 3 g à 250 km/h
	if float(braking["lift"]) != 0.0:
		fail("Le balai décolle de la vitre au freinage : %s" % [braking])
		return
	var slide: Dictionary = car.call("ForceWiper", Vector3(-6, 0, 60.0), level, 4.0)
	if float(slide["yaw"]) > -0.01:
		fail("Le vent de travers doit dévier le balai : %s" % [slide])
		return
	# Essuie-glaces commandés : moteur, tringlerie et amplitude dans la vitre (visual.wipers).
	var blades := int(car.call("WiperBladeCount"))
	var declared: int = (Verify.manifest(vehicle_id).get("visual", {}).get("wipers", {}).get("blades", []) as Array).size()
	if blades < 1 or blades != declared:
		fail("visual.wipers déclare %d balai(s), %d résolu(s)." % [declared, blades])
		return
	var idle: Dictionary = car.call("SimulateWipers", 0, 3.0, false, 0.0)
	for i in blades:
		if float((idle["max_tip"] as Array)[i]) > 0.001 or float((idle["max_angle"] as Array)[i]) != 0.0:
			fail("Mode Off au repos : le balai %d bouge : %s" % [i, idle])
			return
	var low: Dictionary = car.call("SimulateWipers", 2, 4.0, false, 3.0)  # Low 4 s, puis Off
	for i in blades:
		var limit := float((low["limit"] as Array)[i])
		var reached := float((low["max_angle"] as Array)[i])
		if reached < limit * 0.98 or reached > limit * 1.001:
			fail("Le balai %d doit balayer son amplitude (%.3f rad) : atteint %.3f rad." % [i, limit, reached])
			return
		if float((low["max_tip"] as Array)[i]) < 0.15:
			fail("Le balai %d ne se déplace pas visiblement en Low : %s" % [i, low])
			return
		if absf(float((low["final_angle"] as Array)[i])) > 1e-4:
			fail("Repassé en Off, le balai %d doit revenir au repos : %s" % [i, low])
			return
	if not bool(low["parked"]):
		fail("Repassé en Off, le moteur doit s'arrêter au parking : %s" % [low])
		return
	var once: Dictionary = car.call("SimulateWipers", 0, 0.5, true, 3.0)  # un balayage depuis Off
	if float((once["max_angle"] as Array)[0]) < float((once["limit"] as Array)[0]) * 0.98 or not bool(once["parked"]):
		fail("Un balayage depuis Off doit parcourir l'amplitude puis se garer : %s" % [once])
		return
	if not bool(car.call("HasHarness")):
		fail("Le harnais de %s n'est pas résolu (visual.nodes.harness introuvable)." % vehicle_id)
		return
	# Harnais et filet de vitre : nœuds nus du modèle (maillage sans enfants) résolus eux aussi.
	if Verify.manifest(vehicle_id).get("visual", {}).get("nodes", {}).has("windowNet") and not bool(car.call("HasWindowNet")):
		fail("Le filet de vitre de %s n'est pas résolu (visual.nodes.windowNet introuvable)." % vehicle_id)
		return
	var brake: Vector3 = car.call("ForceDriver", Vector3(0, 9.81, 14.7), 2.0)
	if brake.z > -0.02 or brake.z < -0.12:
		fail("Au freinage la tête doit avancer de 2 à 12 cm : %s" % [brake])
		return
	car.call("SetViewMotionScale", 0.0)
	var off: Vector3 = car.call("ForceDriver", Vector3(0, 9.81, 14.7), 2.0)
	car.call("SetViewMotionScale", 1.0)
	if off.length() > 1e-6:
		fail("Intensité 0 : la tête doit rester fixe : %s" % [off])
		return
	if not bool(car.call("HasKeychain")):
		fail("La peluche de %s n'est pas résolue (marqueur Keychain ou visual.keychain.model introuvable)." % vehicle_id)
		return
	if car.find_child("KeychainRoot", true, false) == null:
		fail("La peluche est déclarée mais son nœud est absent.")
		return
	var hang: Dictionary = car.call("ForceKeychain", Vector3(0, 9.81, 0), 3.0)
	var corner: Dictionary = car.call("ForceKeychain", Vector3(-14.7, 9.81, 0), 12.0)
	var brake_tilt: Dictionary = car.call("ForceKeychain", Vector3(0, 9.81, 9.81), 12.0)
	var hang_position: Vector3 = hang["position"]
	var corner_position: Vector3 = corner["position"]
	var brake_position: Vector3 = brake_tilt["position"]
	# Les seuils sont proportionnels à la longueur du fil (0,09 m par défaut, KeychainPendulumSettings.LengthMeters).
	var length := float(hang["distance"])
	if length < 0.05 or length > 0.30:
		fail("Longueur du fil de la peluche hors plage : %s" % [hang])
		return
	if hang_position.x != 0.0 and absf(hang_position.x) > 1e-3 or hang_position.y > -0.9 * length:
		fail("La peluche doit pendre à la verticale à l'arrêt : %s" % [hang])
		return
	if corner_position.x < 0.67 * length or brake_position.z > -0.53 * length or float(corner["distance"]) > length + 1e-4:
		fail("La peluche doit pencher vers l'extérieur du virage et vers l'avant au freinage : %s / %s" % [corner, brake_tilt])
		return
	car.call("RebuildKeychain", false)
	if bool(car.call("HasKeychain")) or car.find_child("KeychainRoot", true, false) != null:
		fail("visual.keychain.enabled = false : aucun nœud ne doit rester.")
		return
	car.call("RebuildKeychain", true)
	if not bool(car.call("HasKeychain")):
		fail("La peluche doit revenir quand l'option est réactivée.")
		return
	car.call("RebuildKeychain", false)
	var marker := car.find_child("Keychain", true, false)
	if marker == null:
		fail("Le marqueur Keychain de %s est introuvable." % vehicle_id)
		return
	marker.get_parent().remove_child(marker)
	marker.free()
	car.call("RebuildKeychain", true)
	if bool(car.call("HasKeychain")):
		fail("Un modèle sans marqueur Keychain ne doit pas avoir de peluche.")
		return
	print("PASS  [%s] essuie-glace résolu, immobile à l'arrêt, plaqué à 300 km/h et au freinage, dévié en dérapage (%.1f°)" % [
		vehicle_id, rad_to_deg(float(slide["yaw"]))])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
