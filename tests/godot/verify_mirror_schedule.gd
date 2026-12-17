extends SceneTree

const Verify := preload("../../tools/godot/verify_vehicle.gd")

# Verifie que les retroviseurs sont redessines au rythme du planning de l'hote (plan 130) : un miroir par image due.
# Usage : -- --mirror-schedule dossier_userdata_isole <cadence 1..3> <sonde> [<contenu>]
# En vue interieure (Sebring, Porsche), apres 30 images, releve MirrorState (frames, redraws), attend 120 images et verifie
# que redraws = ceil(frames / cadence) plus ou moins 1 sur l'intervalle.

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var user_data := Verify.user_data_dir()
	var headless := DisplayServer.get_name() == "headless"
	if args.size() < 4 or args[0] != "--mirror-schedule" or not args[2].is_valid_int() or not args[3].is_valid_int() \
			or (headless and (user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/mirror-schedule"))):
		fail("Attendu : -- --mirror-schedule dossier_userdata_isolé <cadence> <sonde> [<contenu> [<adversaires>]]")
		return
	var cadence := int(args[2])
	var options := {"session.vehicle": parsed["vehicle"], "session.stage": "sebring", "render.quality": "Haut",
		"render.set.mirror_cadence": cadence, "render.set.godot_body_reflection_refresh": int(args[3])}
	if args.size() > 4:
		options["render.set.mirror_content"] = int(args[4])
	var opponents := int(args[5]) if args.size() > 5 else 0
	if opponents > 0:
		options["session.opponents"] = opponents
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	for i in 90:
		await process_frame
	var car := current_scene.get_node_or_null("Vehicle")
	var cam := current_scene.get_node_or_null("ChaseCamera") as Camera3D
	if car == null or cam == null:
		fail("Véhicule ou caméra introuvable.")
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
	var before: Dictionary = car.call("MirrorState")
	var probe_before: Dictionary = car.call("ProbeState")
	if int(before["count"]) < 3 or not bool(before["active"]):
		fail("Rétroviseurs non actifs en vue intérieure : %s" % [before])
		return
	for i in 120:
		await process_frame
	var after: Dictionary = car.call("MirrorState")
	var frames := int(after["frames"]) - int(before["frames"])
	var redraws := int(after["redraws"]) - int(before["redraws"])
	var expected := ceili(float(frames) / cadence)
	if frames < 100 or absi(redraws - expected) > 1:
		fail("Cadence %d : %d redessins sur %d images (attendu %d plus ou moins 1, rapport %.2f)." \
			% [cadence, redraws, frames, expected, float(redraws) / maxf(1.0, frames)])
		return
	var probe: Dictionary = car.call("ProbeState")
	var p := int(args[3])
	var pframes := int(probe["frames"]) - int(probe_before["frames"])
	var prefreshes := int(probe["refreshes"]) - int(probe_before["refreshes"])
	var pexpected := 0 if p == 0 else pframes / p
	var ptol := 1 if p <= 1 else 2
	# Technique T0 : Always (1) sur l'image due, Once (0) ensuite ; p = 0 : Once apres la premiere relance.
	var mode := int(probe["mode"])
	if int(probe["idle_writes"]) != 0 or (mode != 0 and (p == 0 or mode != 1)):
		fail("Sonde p=%d : %d écritures de UpdateMode hors image due, mode %d (attendu 0 = Once, ou 1 = Always sur l'image due)." % [p, int(probe["idle_writes"]), mode])
		return
	if p == 0 and int(probe["refreshes"]) != 1:
		fail("Sonde p=0 : %d relances au total (attendu 1)." % int(probe["refreshes"]))
		return
	if p > 0 and absi(prefreshes - pexpected) > ptol:
		fail("Sonde p=%d : %d relances sur %d images (attendu %d plus ou moins %d)." % [p, prefreshes, pframes, pexpected, ptol])
		return
	if args.size() > 4 and not check_content(car, int(args[4]), opponents):
		return
	print("PASS  sonde p=%d : %d relances sur %d images, idle_writes=%d" % [p, prefreshes, pframes, int(probe["idle_writes"])])
	print("PASS  mirror-schedule cadence %d : %d redessins sur %d images (attendu %d)" % [cadence, redraws, frames, expected])
	quit(0)

# Contenu allege (plan 130) : calque 13 sur les petits maillages du circuit, masque des cameras de retroviseur, adversaires visibles.
func check_content(car: Node, content: int, opponents: int) -> bool:
	const SMALL_LAYER := 1 << 13
	const SMALL_METERS := 10.0
	var marked := 0
	for node in current_scene.find_children("*", "MeshInstance3D", true, false):
		var mesh := node as MeshInstance3D
		if mesh == null or (mesh.layers & SMALL_LAYER) == 0:
			continue
		marked += 1
		var side := (mesh.global_transform * mesh.get_aabb()).get_longest_axis_size()
		if side > SMALL_METERS * 1.05:
			fail("Maillage %s au calque 13 mesure %.2f m (plus de 10 m)." % [mesh.name, side])
			return false
	if marked == 0:
		fail("Aucun maillage du circuit au calque 13 (petits décors).")
		return false
	var cameras := car.get_node("Mirrors").find_children("Camera", "Camera3D", true, false)
	if cameras.size() < 3:
		fail("Caméras de rétroviseur introuvables (%d)." % cameras.size())
		return false
	for camera in cameras:
		var has_bit := ((camera as Camera3D).cull_mask & SMALL_LAYER) != 0
		if has_bit == (content == 1):
			fail("cull_mask de %s : bit 13 %s avec contenu %d." % [camera.get_parent().name, "présent" if has_bit else "absent", content])
			return false
	if opponents > 0:
		var cars := current_scene.find_children("Opponent*", "Node3D", true, false)
		var meshes: Array = []
		for opponent in cars:
			meshes.append_array(opponent.find_children("*", "MeshInstance3D", true, false))
		if meshes.is_empty():
			fail("Aucun maillage adverse trouvé (%d adversaires)." % cars.size())
			return false
		for camera in cameras:
			for mesh in meshes:
				if ((mesh as MeshInstance3D).layers & (camera as Camera3D).cull_mask) == 0:
					fail("Adversaire %s invisible depuis %s (layers %d, cull_mask %d)." % [mesh.name, camera.get_parent().name, mesh.layers, camera.cull_mask])
					return false
	print("PASS  contenu %d : %d petits maillages au calque 13, masque des rétroviseurs conforme, %d adversaires" % [content, marked, opponents])
	return true

func fail(message: String) -> void:
	push_error("FAIL  " + message)
	print("FAIL  " + message)
	quit(1)
