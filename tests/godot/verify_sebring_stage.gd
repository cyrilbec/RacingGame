extends SceneTree

const Verify := preload("../../tools/godot/verify_vehicle.gd")

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := Verify.user_data_dir()
	if args.size() < 2 or args[0] not in ["--sebring", "--porsche"] \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/sebring-stage-test/"):
		fail("Attendu : --sebring ou --porsche et un dossier utilisateur Sebring isolé.")
		return
	var porsche := args[0] == "--porsche"

	var options := {"session.stage": "sebring"}
	if porsche:
		options["session.vehicle"] = Verify.REFERENCE
		# Le mouvement de tete est calcule par l'hote (FrameView.Driver) : SetViewMotionScale est ecrase a chaque image, on le coupe par l'option.
		options["view.motion"] = 0
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	key(KEY_DOWN, true)
	await process_frame
	await process_frame
	var game := current_scene
	if game == null or game.get("StagePackageId") != "sebring":
		fail("Le sélecteur ne lance pas le package Sebring.")
		return
	var track := game.find_child("SEBRING_6_1470", true, false) as MeshInstance3D
	var curb := game.find_child("SEBRING_6_0038", true, false) as MeshInstance3D
	if track == null or curb == null or _albedo(track.get_active_material(0)) == null:
		fail("Les maillages Sebring ou la texture de piste manquent.")
		return
	# Route et vibreurs cuits passent aux shaders de route (StageMaterials.ApplyRoad), qui déclarent leur filtre ;
	# les autres restent des matériaux standard, filtrés par StageMaterials.ApplyAnisotropicFiltering.
	for mesh in [track, curb]:
		var material: Material = mesh.get_active_material(0)
		if not _anisotropic(material):
			fail("%s doit être filtré en anisotrope (matériau : %s)." % [mesh.name, material.get_class() if material else "aucun"])
			return
	var car := game.get_node_or_null("Vehicle") as Node3D
	var hud := game.get_node_or_null("MinimalHud")
	if car == null or hud == null:
		fail("Le client Sebring doit afficher le véhicule et le chrono.")
		return
	var spins: Array[Node3D] = []
	var brake_lamp: StandardMaterial3D
	if porsche:
		var aero := hud.find_child("ActiveAero", true, false) as Label
		if aero == null or aero.visible:
			fail("Le HUD doit masquer l’aéro active sur la GT3 à aileron passif.")
			return
		if game.get("VehiclePackagePath") != "res://vehicles/2024_porsche_992_gt3_r/vehicle.json":
			fail("Le sélecteur doit lancer le package Porsche.")
			return
		for wheel in ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"]:
			var steering := car.get_node_or_null(wheel + "/Steering") as Node3D
			var spin := steering.get_node_or_null("Spin") as Node3D if steering != null else null
			if spin == null or spin.find_children("*", "MeshInstance3D", true, false).size() != 3 \
					or steering.get_node_or_null(wheel + "Caliper") == null:
				fail("%s doit entraîner son pneu, sa jante et son disque. L’étrier suit le braquage." % wheel)
				return
			spins.append(spin)
		var strip := car.find_child("RearBrakeStrip", true, false) as MeshInstance3D
		if strip != null:
			brake_lamp = strip.get_surface_override_material(0) as StandardMaterial3D
		if brake_lamp == null or brake_lamp.resource_name != "BrakeLamps" \
				or brake_lamp.emission_texture == null:
			fail("Le bandeau arrière doit utiliser le matériau stop texturé.")
			return
	if DisplayServer.get_name() != "headless":
		# Warm up the draw before resetting the realtime simulation at the grid.
		await RenderingServer.frame_post_draw
		key(KEY_DOWN, true)
		game.call("QueueReset")
	var spawn_deadline := Time.get_ticks_msec() + 2000
	while not has_label(hud, "SPÉCIALE  Rejoindre le départ") and Time.get_ticks_msec() < spawn_deadline:
		await process_frame
	var spawn := car.global_position
	if spawn.distance_to(Vector3(5.54, -1.12, -136.63)) > 1.0:
		fail("Le véhicule doit apparaître sur la grille en amont de la ligne (%s)." % spawn)
		return
	if not has_label(hud, "SPÉCIALE  Rejoindre le départ"):
		fail("Le chrono a démarré avant que le véhicule franchisse la ligne.")
		return
	if args.size() == 3 and DisplayServer.get_name() != "headless":
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(args[2])
		root.grab_focus()
		await process_frame
		if not root.has_focus():
			# A rendered test launched from CI can receive synthetic input
			# without being granted foreground ownership by Windows.
			root.focus_entered.emit()

	key(KEY_DOWN, false)
	key(KEY_UP, true)
	for tick in 160:
		await create_timer(0.05).timeout
		if has_label(hud, "CHRONO  "):
			key(KEY_UP, false)
			if porsche:
				await verify_porsche(spins, brake_lamp)
				return
			print("PASS  Sebring : sélection, modèle texturé, spawn et départ du chrono en roulant")
			quit()
			return
	fail("Le HUD Sebring doit déclencher le chrono en roulant sur la ligne (%s)." % car.global_position)

func verify_porsche(spins: Array[Node3D], brake_lamp: StandardMaterial3D) -> void:
	var angles: Array[float] = []
	for spin in spins:
		angles.append(spin.rotation.x)
	if not is_equal_approx(brake_lamp.emission_energy_multiplier, 0.12):
		fail("Le bandeau stop doit rester faible sans freinage.")
		return
	var wheel_pivot := current_scene.get_node("Vehicle").find_child("SteeringWheel", true, false) as Node3D
	if wheel_pivot == null or wheel_pivot.find_children("*", "MeshInstance3D", true, false).size() < 4:
		fail("Le pivot SteeringWheel doit contenir au moins quatre maillages.")
		return
	if wheel_pivot.basis.z.distance_to(Vector3(0, 0.133, 0.991)) > 0.01:
		fail("L’axe du volant doit pointer vers le pilote (%s)." % wheel_pivot.basis.z)
		return
	var rest_basis := wheel_pivot.basis
	key(KEY_LEFT, true)
	key(KEY_DOWN, true)
	var braking := await wait_for_brake_lamp(brake_lamp, 2.8)
	# Steering and wheel rotation are published by the physics runner.
	await create_timer(0.15).timeout
	var relative := rest_basis.inverse() * wheel_pivot.basis
	var wheel_angle := atan2(relative.x.y, relative.x.x)
	if wheel_angle <= 0.01:
		fail("Braquer à gauche doit faire tourner le volant 3D dans le sens positif (%s)." % wheel_angle)
		return
	key(KEY_LEFT, false)
	key(KEY_DOWN, false)
	for index in spins.size():
		var spin := spins[index]
		if is_equal_approx(spin.rotation.x, angles[index]):
			fail("Les quatre roues de la Porsche doivent tourner en roulant.")
			return
		if index < 2 and absf((spin.get_parent() as Node3D).rotation.y) < 0.03:
			fail("Les roues avant de la Porsche doivent braquer.")
			return
	if not braking:
		fail("Le freinage doit intensifier le bandeau stop.")
		return
	if not await wait_for_brake_lamp(brake_lamp, 0.12):
		fail("Le bandeau stop doit retrouver son intensité de repos.")
		return
	if not await verify_interior():
		return
	print("PASS  Porsche 911 GT3 R : sélection, roulage à Sebring, roues, volant, vue intérieure, siège, FOV et feu stop")
	quit()

# Decalage camera - oeil dans le repere de la voiture a cet instant (le repere change a chaque image pendant que la voiture roule).
func eye_offset(car: Node3D, camera: Node3D, eye: Node3D) -> Vector3:
	var inverse := car.global_transform.affine_inverse()
	return inverse * camera.global_position - inverse * eye.global_position

func adjust_seat(controls: Node, car: Node, action: String) -> void:
	controls.call("AdjustSeatNamed", action)
	car.call("SetViewMotionScale", 0.0)

# La camera interieure rejoint sa position par un amortissement apres un changement de vue ou de siege : on attend qu'elle se stabilise.
func settle() -> void:
	for i in 45:
		await process_frame

func verify_interior() -> bool:
	var game := current_scene
	var camera := game.get_node("ChaseCamera") as Camera3D
	var car := game.get_node("Vehicle") as Node3D
	var eye := car.find_child("DriverEye", true, false) as Node3D
	var controls := root.get_node("ControlsHost")
	# La voiture roule : le mouvement de tête du pilote (accélérations) décale la caméra de l'œil de quelques millimètres.
	# Il est couvert par les scénarios headless ; ici on le coupe pour mesurer les réglages de siège à la position exacte.
	# Chaque changement de réglage de véhicule réapplique l'intensité enregistrée : on la recoupe après chacun (voir adjust_seat).
	car.call("SetViewMotionScale", 0.0)
	if camera.keep_aspect != Camera3D.KEEP_HEIGHT:
		fail("La caméra doit garder KEEP_HEIGHT (FOV vertical).")
		return false
	if camera.get("ViewIndex") != 0:
		fail("La vue initiale doit être la poursuite.")
		return false
	camera.call("ToggleView")
	await settle()
	if camera.get("ViewIndex") != 1 or not is_equal_approx(camera.fov, 72.0):
		fail("La deuxième vue doit être le capot à 72°.")
		return false
	var hood_local := car.global_transform.affine_inverse() * camera.global_position
	camera.call("ToggleView")
	await settle()
	var fov_before := camera.fov
	if camera.get("ViewIndex") != 2 or not is_equal_approx(camera.fov, 49.0):
		fail("La troisième vue doit être intérieure à 49° (%s)." % camera.fov)
		return false
	if camera.global_position.distance_to(eye.global_position) > 0.05:
		fail("La caméra intérieure doit se trouver sur DriverEye.")
		return false
	# Seat adjustments move the interior camera along the car axes.
	var inverse := car.global_transform.affine_inverse()
	adjust_seat(controls, car, "SeatForward")
	await settle()
	var offset := eye_offset(car, camera, eye)
	if absf(offset.z + 0.01) > 0.003:
		fail("SeatForward doit avancer la caméra de 1 cm (%s)." % offset)
		return false
	adjust_seat(controls, car, "SeatUp")
	await settle()
	offset = eye_offset(car, camera, eye)
	if absf(offset.y - 0.005) > 0.003:
		fail("SeatUp doit monter la caméra de 0,5 cm (%s)." % offset)
		return false
	adjust_seat(controls, car, "SeatReset")
	await settle()
	if camera.global_position.distance_to(eye.global_position) > 0.005:
		fail("SeatReset doit ramener la caméra sur DriverEye (%s)." % (eye_offset(car, camera, eye)))
		return false
	# FOV keys default to the numeric keypad and apply to the interior view only.
	key(KEY_KP_ADD, true)
	key(KEY_KP_ADD, false)
	await settle()
	if not is_equal_approx(camera.fov, fov_before + 1.0):
		fail("FovIncrease doit ajouter 1° (%s)." % camera.fov)
		return false
	# Vehicle settings persist per vehicle: check what the store wrote (read back at the next start), then change profile.
	adjust_seat(controls, car, "SeatForward")
	var saved_fov: float = camera.fov
	var stored := Verify.saved_settings(controls, Verify.REFERENCE)
	car.call("SetViewMotionScale", 0.0)
	await settle()
	offset = eye_offset(car, camera, eye)
	if absf(float(stored.get("interiorFovDegrees", 0.0)) - saved_fov) > 0.001 			or absf(absf(float(stored.get("seat", {}).get("forwardMeters", 0.0))) - 0.01) > 0.001:
		fail("FOV et siège doivent être enregistrés pour le véhicule (%s)." % [stored])
		return false
	var apply_error = controls.call("DuplicateActiveProfileNamed", "Autre profil")
	car.call("SetViewMotionScale", 0.0)
	await settle()
	offset = eye_offset(car, camera, eye)
	if (apply_error != null and str(apply_error) != "") or not is_equal_approx(camera.fov, saved_fov) or absf(offset.z + 0.01) > 0.003:
		fail("Changer de profil ne doit modifier ni le FOV ni le siège (%s, %s, %s)." % [apply_error, camera.fov, offset])
		return false
	adjust_seat(controls, car, "SeatReset")
	camera.call("ToggleView")
	await settle()
	if camera.get("ViewIndex") != 0 or camera.fov < 72.0 - 0.01:
		fail("Le cycle doit revenir à la poursuite, hors FOV intérieur (%s)." % camera.fov)
		return false
	camera.call("ToggleView")
	await settle()
	adjust_seat(controls, car, "SeatForward")
	await settle()
	if (car.global_transform.affine_inverse() * camera.global_position).distance_to(hood_local) > 0.001 			or not is_equal_approx(camera.fov, 72.0):
		fail("La vue capot ne doit changer ni de position ni de FOV avec les réglages intérieurs.")
		return false
	adjust_seat(controls, car, "SeatReset")
	camera.call("ToggleView")
	camera.call("ToggleView")
	return true

func wait_for_brake_lamp(lamp: StandardMaterial3D, energy: float) -> bool:
	var deadline := Time.get_ticks_msec() + 2000
	while Time.get_ticks_msec() < deadline:
		if is_equal_approx(lamp.emission_energy_multiplier, energy):
			return true
		await process_frame
	return false

func key(code: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)

func _albedo(material: Material) -> Texture2D:
	if material is BaseMaterial3D:
		return material.albedo_texture
	if material is ShaderMaterial:
		return material.get_shader_parameter("albedo_tex") as Texture2D
	return null

func _anisotropic(material: Material) -> bool:
	if material is BaseMaterial3D:
		return material.texture_filter == BaseMaterial3D.TEXTURE_FILTER_LINEAR_WITH_MIPMAPS_ANISOTROPIC
	if material is ShaderMaterial and material.shader != null:
		return material.shader.code.contains("filter_linear_mipmap_anisotropic")
	return false

func has_label(node: Node, prefix: String) -> bool:
	if node is Label and node.text.begins_with(prefix):
		return true
	for child in node.get_children():
		if has_label(child, prefix):
			return true
	return false

func fail(message: String) -> void:
	push_error(message)
	quit(1)
