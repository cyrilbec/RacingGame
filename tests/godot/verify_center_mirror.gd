extends SceneTree

const Verify := preload("../../tools/godot/verify_vehicle.gd")

# Verifie le retroviseur central (Porsche par defaut, ou `--vehicle <id>` en dernier argument) (visual.centerMirrorMode) : type attendu (mirror = vrai reflet,
# camera = ecran de camera de recul), maillages de retroviseur resolus (central + portes) et rendu actif en vue
# interieure. Avec un chemin PNG en 3e argument et un affichage reel (sans --headless), enregistre aussi une capture
# de la vue interieure (artifacts/center-mirror/).
# --mirror-overrides force la cadence, la résolution, la portée et le brouillard volumétrique ; --mirror-wet-night ajoute pluie, nuit et adversaire.
# Usage : tools/verify.ps1 (mode --center-mirror, dossier userdata isole, "mirror") ou, a la main avec une fenetre :
# godot --path src/clients/RacingGame.Client.Godot --script tests/godot/verify_center_mirror.gd -- --center-mirror ignore <mirror|camera> [capture.png]

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var overrides := args.has("--mirror-overrides")
	if overrides:
		args.remove_at(args.find("--mirror-overrides"))
	var wet_night := args.has("--mirror-wet-night")
	if wet_night:
		args.remove_at(args.find("--mirror-wet-night"))
	var vehicle_id: String = parsed["vehicle"]
	var user_data := Verify.user_data_dir()
	var headless := DisplayServer.get_name() == "headless"
	if args.size() < 3 or args[0] != "--center-mirror" or not ["mirror", "camera"].has(args[2]) \
			or (headless and (user_data != args[1].replace("\\", "/").simplify_path() \
			or not user_data.contains("/center-mirror"))):
		fail("Attendu : -- --center-mirror dossier_userdata_isolé <mirror|camera> [capture.png]")
		return
	# Fonction absente du manifeste (voiture a roues decouvertes : IndyCar) : rien a verifier.
	if not Verify.manifest(vehicle_id).get("visual", {}).has("centerMirrorMode"):
		print("PASS  [%s] rétroviseur central non déclaré dans le manifeste : sans objet" % vehicle_id)
		quit(0)
		return
	var expected: String = args[2]
	var capture: String = args[3] if args.size() > 3 else ""

	var options := {"session.vehicle": vehicle_id, "render.quality": "Ultra"}
	if wet_night:
		var date := int(Time.get_unix_time_from_datetime_string("2026-12-24T00:00:00") / 86400.0) + 719162
		options.merge({"session.stage": "sebring", "session.opponents": 1, "time.mode": "Date",
			"time.date": date, "time.local": 1320, "weather.preset": "Constant", "weather.intensity": 70, "weather.water": "4"})
	if overrides:
		options.merge({"render.set.godot_mirror_refresh": 1, "render.set.godot_mirror_resolution": 75,
			"render.set.godot_mirror_distance": 600, "render.set.godot_mirror_volumetric_fog": 1, "render.set.godot_mirror_ssao": 2})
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
	var rig := car.get_node_or_null("Mirrors")
	if rig == null:
		fail("Groupe des rétroviseurs absent")
		return
	var main_env := (current_scene.get_node("WorldEnvironment") as WorldEnvironment).environment
	for view in rig.get_children():
		if not view is SubViewport:
			continue
		var camera := view.get_node("Camera") as Camera3D
		var env := camera.environment
		if env == null or env == main_env or env.sky != main_env.sky or not env.fog_enabled \
				or not is_equal_approx(env.tonemap_exposure, main_env.tonemap_exposure) \
				or not is_equal_approx(env.fog_density, main_env.fog_density):
			fail("Éclairage et brouillard de profondeur des rétroviseurs incohérents")
			return
		if env.ssao_enabled != (overrides and main_env.ssao_enabled) or env.ssil_enabled or env.ssr_enabled or env.sdfgi_enabled or env.glow_enabled \
				or env.volumetric_fog_enabled != overrides or camera.far != (600.0 if overrides else 4000.0) \
				or view.size.y not in ([96, 240] if overrides else [128, 320]) \
				or (view.render_target_update_mode == SubViewport.UPDATE_ALWAYS) != overrides:
			fail("Défauts Ultra ou réglages forcés des rétroviseurs non appliqués")
			return
	if capture != "" and DisplayServer.get_name() != "headless":
		cam.set("InteriorFovDegrees", 85.0)  # champ large : le retroviseur central est en haut de la vue
		for i in 20:
			await process_frame
		DirAccess.make_dir_recursive_absolute(capture.get_base_dir())
		var save_error := root.get_viewport().get_texture().get_image().save_png(capture)
		if save_error != OK:
			fail("Capture impossible (%d) : %s" % [error, capture])
			return
		print("Capture : %s" % capture)
		# Images brutes des SubViewports de retroviseur (vue de la camera reflechie ou de la camera arriere), a cote de la capture.
		for view in rig.get_children():
			if view is SubViewport:
				(view as SubViewport).get_texture().get_image().save_png(capture.get_basename() + "_" + String(view.name) + ".png")
	cam.call("ToggleView")
	for i in 30:
		await process_frame
		if int(cam.get("ViewIndex")) != 2:
			break
	for view in rig.get_children():
		if view is SubViewport and view.render_target_update_mode != SubViewport.UPDATE_DISABLED:
			fail("Un rétroviseur reste actif hors cockpit")
			return
	print("PASS  [%s] retroviseur central : %s, %d maillages de retroviseur, rendu actif en vue interieure" % [vehicle_id, expected, int(state["count"])])
	quit(0)

func fail(message: String) -> void:
	push_error("FAIL  " + message)
	print("FAIL  " + message)
	quit(1)
