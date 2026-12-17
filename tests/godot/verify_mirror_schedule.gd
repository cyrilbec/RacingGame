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
		fail("Attendu : -- --mirror-schedule dossier_userdata_isolé <cadence> <sonde> [<contenu>]")
		return
	var cadence := int(args[2])
	var options := {"session.vehicle": parsed["vehicle"], "session.stage": "sebring", "render.quality": "Haut",
		"render.set.mirror_cadence": cadence, "render.set.godot_body_reflection_refresh": int(args[3])}
	if args.size() > 4:
		options["render.set.mirror_content"] = int(args[4])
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
	print("PASS  mirror-schedule cadence %d : %d redessins sur %d images (attendu %d)" % [cadence, redraws, frames, expected])
	quit(0)

func fail(message: String) -> void:
	push_error("FAIL  " + message)
	print("FAIL  " + message)
	quit(1)
