extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Verifie la camera libre (ChaseCamera.Free.cs) sur la Porsche (ou `--vehicle <id>`) : entree sans saut, orbite a 180 degres, tangage negatif
# (dessous) borne, repere voiture stable quand la voiture roule, sortie qui retablit la vue precedente, souris liberee.

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--free-camera" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/free-camera-test/"):
		fail("Attendu : --headless --script verify_free_camera.gd -- --free-camera dossier_userdata_isolé")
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
	for i in 120:
		await process_frame
	var cam := current_scene.get_node_or_null("ChaseCamera") as Camera3D
	if cam == null:
		fail("ChaseCamera introuvable.")
		return

	# Entree sans saut.
	var before := cam.global_transform
	var fov_before := cam.fov
	var view_before := int(cam.get("ViewIndex"))
	cam.call("ToggleFreeCamera")
	await process_frame
	await process_frame
	if not bool(cam.get("FreeCameraActive")):
		fail("La caméra libre ne s'active pas.")
		return
	var jump := cam.global_position.distance_to(before.origin)
	var turn := (-cam.global_transform.basis.z).distance_to(-before.basis.z)
	if jump > 0.01 or turn > 0.01 or absf(cam.fov - fov_before) > 0.05:
		fail("Saut à l'entrée : %.4f m, %.4f de visée, FOV %.2f -> %.2f" % [jump, turn, fov_before, cam.fov])
		return

	# Orbite a 180 degres : la camera passe derriere la voiture (vue arriere), distance constante.
	var pivot: Vector3 = cam.get("FreeCameraPivot")
	var rel0 := cam.global_position - pivot
	cam.call("DebugFreeLook", 180.0, 0.0)
	cam.call("DebugFreeSnap")
	await process_frame
	pivot = cam.get("FreeCameraPivot")
	var rel1 := cam.global_position - pivot
	var flat0 := Vector2(rel0.x, rel0.z)
	var flat1 := Vector2(rel1.x, rel1.z)
	if flat0.length() < 0.5 or flat0.normalized().dot(flat1.normalized()) > -0.95 or absf(rel0.length() - rel1.length()) > 0.01:
		fail("Orbite à 180° incorrecte : avant %s, après %s" % [rel0, rel1])
		return

	# Tangage negatif : sous la voiture, borne a -89 degres.
	var elevation := float(cam.get("FreeCameraElevationDegrees"))
	cam.call("DebugFreeLook", 0.0, -80.0 - elevation)
	cam.call("DebugFreeSnap")
	await process_frame
	pivot = cam.get("FreeCameraPivot")
	var ground := float(cam.call("DebugGroundHeight", cam.global_position))
	if is_nan(ground):
		fail("Aucun échantillon de piste sous la caméra au départ : le test ne vérifie rien.")
		return
	if cam.global_position.y < ground + 0.145:
		fail("La caméra passe sous la piste (y=%.3f, piste=%.3f)." % [cam.global_position.y, ground])
		return
	cam.call("DebugFreeLook", 0.0, -500.0)
	cam.call("DebugFreeSnap")
	if absf(float(cam.get("FreeCameraElevationDegrees")) + 89.0) > 0.1:
		fail("Le tangage doit rester borné à -89° : %.2f" % float(cam.get("FreeCameraElevationDegrees")))
		return
	# Jamais sous la piste (garde 0,15 m), orbite puis vol vers le bas, voiture a l'arret puis en mouvement (poses reelles decalees).
	var car_pose := cam.get("FreeCameraCarPose") as Transform3D
	for fly in [false, true]:
		cam.call("DebugFreeMode", fly)
		for step in 40:
			var moved := car_pose
			moved.origin += -car_pose.basis.z * (1.5 * step)
			if fly and step % 4 == 0:
				cam.call("DebugFreeFly", Vector3(0, -1, 0.2), 0.5, 5)
			cam.call("DebugFreePresent", moved, 1.0 / 60.0)
			var below := float(cam.call("DebugGroundHeight", cam.global_position))
			if not is_nan(below) and cam.global_position.y < below + 0.145:
				fail("Sous la piste (vol=%s, pas %d) : y=%.3f, piste=%.3f" % [fly, step, cam.global_position.y, below])
				return
	cam.call("DebugFreeMode", false)
	cam.call("DebugFreeLook", 0.0, 120.0)
	cam.call("DebugFreeSnap")
	cam.call("DebugFreeZoom", 3.0)
	cam.call("DebugFreeSnap")

	# Repere voiture : poses de voiture synthetiques (la voiture roule et tourne), meme frame. Les poses sont placees bien
	# au-dessus de la piste reelle de ces points (30 m) : la garde au sol de la camera libre releve la camera sous la surface,
	# ce qui fausserait le repere mesure (le sol est a ~15 m en (100, 50) sur ce circuit, pas a 0). Ici on mesure le suivi, pas la garde.
	var pose_a := Transform3D(Basis(Vector3.UP, 0.7), Vector3(100, 0, 50))
	var pose_b := Transform3D(Basis(Vector3.UP, 2.0).rotated(Vector3.RIGHT, 0.08), Vector3(-300, 1, 200))
	pose_a.origin.y = float(cam.call("DebugGroundHeight", pose_a.origin)) + 30.0
	pose_b.origin.y = float(cam.call("DebugGroundHeight", pose_b.origin)) + 30.0
	if is_nan(pose_a.origin.y) or is_nan(pose_b.origin.y):
		fail("Aucun échantillon de piste sous les poses synthétiques : le test ne vérifie rien.")
		return
	for fly in [false, true]:
		cam.call("DebugFreeMode", fly)
		cam.call("DebugFreePresent", pose_a, 1.0 / 60.0)
		var rel_a := pose_a.affine_inverse() * cam.global_position
		var pivot_a: Vector3 = cam.get("FreeCameraPivot")
		var dist_a := cam.global_position.distance_to(pivot_a)
		cam.call("DebugFreePresent", pose_b, 1.0 / 60.0)
		var rel_b := pose_b.affine_inverse() * cam.global_position
		var pivot_b: Vector3 = cam.get("FreeCameraPivot")
		var dist_b := cam.global_position.distance_to(pivot_b)
		if rel_a.distance_to(rel_b) > 0.01 or absf(dist_a - dist_b) > 0.01:
			fail("Repère voiture instable (vol=%s) : %s -> %s, distance %.3f -> %.3f" % [fly, rel_a, rel_b, dist_a, dist_b])
			return
	cam.call("DebugFreeMode", false)

	# Souris : aucune capture permanente ; capture seulement pendant le glisser, rendue au relachement.
	var press := InputEventMouseButton.new()
	press.button_index = MOUSE_BUTTON_RIGHT
	press.pressed = true
	Input.parse_input_event(press)
	await process_frame
	var dragging := bool(cam.get("FreeCameraDragging"))
	var release := InputEventMouseButton.new()
	release.button_index = MOUSE_BUTTON_RIGHT
	release.pressed = false
	Input.parse_input_event(release)
	await process_frame
	if not dragging or bool(cam.get("FreeCameraDragging")) or Input.mouse_mode != Input.MOUSE_MODE_VISIBLE:
		fail("Glisser souris : actif=%s, encore actif=%s, mode=%d" % [dragging, cam.get("FreeCameraDragging"), Input.mouse_mode])
		return

	# Sortie : meme vue qu'avant, souris libre, FOV restitue.
	cam.call("ToggleFreeCamera")
	await process_frame
	await process_frame
	var back := cam.global_position.distance_to(before.origin)
	if bool(cam.get("FreeCameraActive")) or int(cam.get("ViewIndex")) != view_before or back > 0.03 \
			or absf(cam.fov - fov_before) > 0.05 or Input.mouse_mode != Input.MOUSE_MODE_VISIBLE:
		fail("Sortie incorrecte : vue %d -> %d, écart %.4f m, FOV %.2f -> %.2f, souris %d" % [
			view_before, int(cam.get("ViewIndex")), back, fov_before, cam.fov, Input.mouse_mode])
		return
	print("PASS  caméra libre : entrée sans saut (%.1f mm), orbite 180°, jamais sous la piste, tangage borné à -89°, repère voiture stable, sortie à la vue %d, souris libérée" % [
		jump * 1000.0, view_before])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
