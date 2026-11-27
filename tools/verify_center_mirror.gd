extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Verifie le retroviseur central (Porsche par defaut, ou `--vehicle <id>` en dernier argument) (visual.centerMirrorMode) : type attendu (mirror = vrai reflet,
# camera = ecran de camera de recul), maillages de retroviseur resolus (central + portes) et rendu actif en vue
# interieure. Avec un chemin PNG en 3e argument et un affichage reel (sans --headless), enregistre aussi une capture
# de la vue interieure (artifacts/center-mirror/).
# Usage : tools/verify.ps1 (mode --center-mirror, dossier userdata isole, "mirror") ou, a la main avec une fenetre :
# godot --path src/RacingGame.Client --script tools/verify_center_mirror.gd -- --center-mirror ignore <mirror|camera> [capture.png]

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	var headless := DisplayServer.get_name() == "headless"
	if args.size() < 3 or args[0] != "--center-mirror" or not ["mirror", "camera"].has(args[2]) \
			or (headless and (user_data != args[1].replace("\\", "/").simplify_path() \
			or not user_data.contains("/center-mirror-test/"))):
		fail("Attendu : -- --center-mirror dossier_userdata_isolé <mirror|camera> [capture.png]")
		return
	var expected: String = args[2]
	var capture: String = args[3] if args.size() > 3 else ""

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
	for i in 90:
		await process_frame
	var car := current_scene.get_node_or_null("Vehicle")
	var cam := current_scene.get_node_or_null("ChaseCamera") as Camera3D
	if car == null or cam == null:
		fail("Véhicule ou caméra introuvable.")
		return

	var kind: String = car.call("CenterMirrorKind")
	if kind != expected:
		fail("Type du rétroviseur central : %s (attendu %s)." % [kind, expected])
		return
	for i in 3:
		if int(cam.get("ViewIndex")) == 2:
			break
		cam.call("ToggleView")
		await process_frame
	if int(cam.get("ViewIndex")) != 2:
		fail("La vue intérieure est indisponible.")
		return
	for i in 30:
		await process_frame
	var state: Dictionary = car.call("MirrorState")
	if int(state["count"]) < 3 or not bool(state["doors"]):
		fail("Rétroviseurs résolus insuffisants (central + portes attendus) : %s" % [state])
		return
	if not bool(state["active"]):
		fail("Les rétroviseurs ne sont pas rendus en vue intérieure : %s" % [state])
		return
	if capture != "" and DisplayServer.get_name() != "headless":
		cam.set("InteriorFovDegrees", 85.0)  # champ large : le retroviseur central est en haut de la vue
		for i in 20:
			await process_frame
		DirAccess.make_dir_recursive_absolute(capture.get_base_dir())
		var error := root.get_viewport().get_texture().get_image().save_png(capture)
		if error != OK:
			fail("Capture impossible (%d) : %s" % [error, capture])
			return
		print("Capture : %s" % capture)
		# Images brutes des SubViewports de retroviseur (vue de la camera reflechie ou de la camera arriere), a cote de la capture.
		var rig := car.get_node_or_null("Mirrors")
		if rig != null:
			for view in rig.get_children():
				if view is SubViewport:
					(view as SubViewport).get_texture().get_image().save_png(capture.get_basename() + "_" + String(view.name) + ".png")
	print("PASS  [%s] retroviseur central : %s, %d maillages de retroviseur, rendu actif en vue interieure" % [vehicle_id, expected, int(state["count"])])
	quit(0)

func fail(message: String) -> void:
	push_error("FAIL  " + message)
	print("FAIL  " + message)
	quit(1)
