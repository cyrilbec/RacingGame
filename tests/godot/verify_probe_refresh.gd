extends SceneTree

const Verify := preload("../../tools/godot/verify_vehicle.gd")

# Verifie que la sonde de reflet de la carrosserie se RE-RENDE reellement quand l'hote le decide (plan 130, prompt 09) :
# les compteurs C# (relances, ecritures de UpdateMode) ne voient pas un rendu qui n'a pas lieu.
# Usage (fenetre exigee) : -- --probe-refresh dossier_userdata_isole <sonde> [--dump dossier]
# Sebring, Porsche en metal poli (miroir parfait), vue poursuite, fenetre au premier plan. Mesure : dans la zone de carrosserie, nombre de
# pixels de la couleur franche d'un mur. Une zone qui change seulement (route, ciel) ne prouve rien : la sonde masquee la fait changer autant.
# Phase A (voiture a l'arret, deterministe) : un mur rouge pose le long de la voiture doit apparaitre dans sa carrosserie sans qu'elle bouge.
# Phase B (voiture en route, comme la recette) : murs rouge/bleu/vert/jaune le long de la ligne droite, fleche haut tenue, une capture de la
# fenetre toutes les 500 ms (get_image apres process_frame, depouillees apres la course) : au moins trois couleurs doivent s'y refleter.
# Une sonde figee garde le cube du depart (aucun mur, reflet sombre).

const SETTLE_FRAMES := 240
const COURSE_METERS := 390.0
const MIN_METERS := 200.0
const CAPTURE_MS := 500
const MAX_RUN_MS := 40000
const START_TIMEOUT_MS := 30000
const MAX_CAPTURES := 40
# Zone de carrosserie (fractions de l'image) en vue de poursuite : toit, lunette, ailes, becquet.
const CROP := Rect2(0.38, 0.46, 0.24, 0.38)
# Pixels (un sur quatre) de la zone ayant la couleur franche d'un mur, pour dire qu'une capture montre ce mur dans la carrosserie :
# la voiture a l'arret en compte au plus 25 par couleur (reflets ordinaires), un mur reflete 60 a 400.
const WALL_PIXELS_PER_SHOT := 40
const WALL_NAMES := ["rouge", "bleu", "vert", "jaune"]
# Couleurs de mur vues dans la carrosserie en route (sur quatre) : une sonde qui se re-rend en montre au moins trois ; une sonde figee
# garde le cube du depart (aucun mur).
const MIN_WALLS_SEEN := 3

func _initialize() -> void:
	call_deferred("verify")

# L'hote ignore les commandes quand la fenetre n'a pas le focus (ControlsHost). Le focus est pris pour de vrai (comme en jeu : une
# fenetre au premier plan ne se rend pas comme une fenetre en arriere-plan, la sonde Once y gele) ; a defaut, le signal est emis a la main.
func take_focus() -> void:
	DisplayServer.window_move_to_foreground()
	root.grab_focus()
	if not DisplayServer.window_is_focused():
		root.focus_entered.emit()

func key(code: Key, pressed: bool) -> void:
	if pressed and not DisplayServer.window_is_focused():
		root.focus_entered.emit()
	var e := InputEventKey.new()
	e.physical_keycode = code
	e.keycode = code
	e.pressed = pressed
	Input.parse_input_event(e)

# Pixels de la zone de carrosserie ayant la couleur franche de chaque mur : [rouge, bleu, vert, jaune].
func wall_pixels(image: Image) -> Array[int]:
	var w := image.get_width()
	var h := image.get_height()
	var x0 := int(w * CROP.position.x)
	var x1 := int(w * (CROP.position.x + CROP.size.x))
	var y0 := int(h * CROP.position.y)
	var y1 := int(h * (CROP.position.y + CROP.size.y))
	var count: Array[int] = [0, 0, 0, 0]
	for y in range(y0, y1, 2):
		for x in range(x0, x1, 2):
			var c := image.get_pixel(x, y)
			if c.r > 0.55 and c.g < 0.32 and c.b < 0.32:
				count[0] += 1
			elif c.b > 0.55 and c.r < 0.3 and c.g < 0.5:
				count[1] += 1
			elif c.g > 0.55 and c.r < 0.4 and c.b < 0.4:
				count[2] += 1
			elif c.r > 0.55 and c.g > 0.55 and c.b < 0.3:
				count[3] += 1
	return count

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() == "headless":
		fail("La vérification du reflet de carrosserie exige un affichage (le rendu de la sonde est ce qui est contrôlé).")
		return
	if args.size() < 3 or args[0] != "--probe-refresh" or not args[2].is_valid_int() \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/probe-refresh"):
		fail("Attendu : -- --probe-refresh dossier_userdata_isolé <sonde> [--dump dossier] (dossier utilisateur : %s ; reçu : %s)" % [user_data, args])
		return
	var p := int(args[2])
	var dump := args[4] if args.size() > 4 and args[3] == "--dump" else ""
	if dump != "":
		DirAccess.make_dir_recursive_absolute(dump)
	var options := {"session.vehicle": parsed["vehicle"], "session.stage": "sebring", "render.quality": "Haut",
		"render.set.godot_body_reflection_refresh": p}
	take_focus()
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	for i in SETTLE_FRAMES:
		await process_frame
	var car := current_scene.get_node_or_null("Vehicle") as Node3D
	var cam := current_scene.get_node_or_null("ChaseCamera")
	if car == null or cam == null:
		fail("Véhicule ou caméra introuvable.")
		return
	for i in 4:
		if int(cam.get("ViewIndex")) == 0:
			break
		cam.call("ToggleView")
		for j in 5:
			await process_frame
	if int(cam.get("ViewIndex")) != 0:
		fail("La vue de poursuite est indisponible.")
		return
	for i in 120:
		await process_frame
	# Carrosserie en miroir parfait : tout ce que la sonde rend se lit dans la zone de carrosserie.
	var ball := StandardMaterial3D.new()
	ball.albedo_color = Color(1, 1, 1)
	ball.metallic = 1.0
	ball.roughness = 0.08
	var painted := 0
	for node in car.find_children("*", "MeshInstance3D", true, false):
		(node as MeshInstance3D).material_override = ball
		painted += 1
	# Phase A (voiture a l'arret, deterministe) : un mur rouge pose le long de la voiture apparait dans sa carrosserie des que l'hote
	# demande une relance, sans que la voiture bouge. Une sonde qui ne se re-rend que si son deplacement la relance (mode Once) ne le montre pas.
	for i in 60:
		await process_frame
	var base_red: int = wall_pixels(root.get_texture().get_image())[0]
	var near := MeshInstance3D.new()
	var near_box := BoxMesh.new()
	near_box.size = Vector3(1.0, 6.0, 40.0)
	near.mesh = near_box
	var near_material := StandardMaterial3D.new()
	near_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
	near_material.albedo_color = Color(1, 0, 0)
	near.material_override = near_material
	near.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
	current_scene.add_child(near)
	near.global_position = car.global_position + Vector3(-5.0, 2.0, 0.0)
	var phase_a_frames := 12 * maxi(p, 1) + 30
	for i in phase_a_frames:
		await process_frame
	var stopped_red: int = wall_pixels(root.get_texture().get_image())[0]
	near.queue_free()
	var start := car.global_position
	# Six murs le long de la ligne droite des stands (400 m environ, puis le virage) : la sonde doit montrer ceux de la fin de la course
	# comme ceux du debut.
	var colors := [[-12.0, 60.0, Color(1, 0, 0)], [12.0, 130.0, Color(0, 0.2, 1)], [-12.0, 200.0, Color(0, 1, 0)], [12.0, 270.0, Color(1, 1, 0)],
		[12.0, 340.0, Color(1, 0, 0)], [-12.0, 380.0, Color(0, 0.2, 1)]]
	for c in colors:
		var wall := MeshInstance3D.new()
		var box := BoxMesh.new()
		box.size = Vector3(1.0, 14.0, 60.0)
		wall.mesh = box
		var wall_material := StandardMaterial3D.new()
		wall_material.shading_mode = BaseMaterial3D.SHADING_MODE_UNSHADED
		wall_material.albedo_color = c[2]
		wall.material_override = wall_material
		wall.cast_shadow = GeometryInstance3D.SHADOW_CASTING_SETTING_OFF
		current_scene.add_child(wall)
		wall.global_position = Vector3(start.x + c[0], start.y + 5.0, start.z + c[1])
	var probe_before: Dictionary = car.call("ProbeState")
	# Conduite et captures comme la recette (cap_drive.gd) : fleche haut tenue, une capture de la fenetre toutes les CAPTURE_MS, rien d'autre
	# pendant la course (le depouillement se fait apres : un travail lourd entre deux images change le comportement de la sonde).
	# Le depart est pris en compte apres un delai variable (chargement, compilation de shaders) : attendre que la voiture avance.
	var images: Array[Image] = []
	var moved := 0.0
	var started := false
	var t0 := Time.get_ticks_msec()
	var next := CAPTURE_MS
	var last_progress := 0.0
	var stalled_since := 0
	while images.size() < MAX_CAPTURES and Time.get_ticks_msec() - t0 < MAX_RUN_MS:
		key(KEY_UP, true)
		await process_frame
		moved = car.global_position.distance_to(start)
		if not started:
			if moved > 5.0:
				started = true
				t0 = Time.get_ticks_msec()
				next = CAPTURE_MS
			elif Time.get_ticks_msec() - t0 > START_TIMEOUT_MS:
				break
			continue
		if Time.get_ticks_msec() - t0 >= next:
			images.append(root.get_texture().get_image())
			next += CAPTURE_MS
			if moved >= COURSE_METERS:
				break
			if moved - last_progress < 1.0:
				stalled_since += 1
				if stalled_since >= 4:
					break
			else:
				stalled_since = 0
				last_progress = moved
	key(KEY_UP, false)
	var probe_after: Dictionary = car.call("ProbeState")
	var seen: Array[int] = [0, 0, 0, 0]
	var counts: Array = []
	var shots := images.size()
	for n in shots:
		var per_color := wall_pixels(images[n])
		counts.append(per_color)
		for k in 4:
			seen[k] = maxi(seen[k], per_color[k])
		if dump != "":
			images[n].save_png("%s/p%d-%02d.png" % [dump, p, n])
	var walls_seen := 0
	var summary := ""
	for k in 4:
		if seen[k] >= WALL_PIXELS_PER_SHOT:
			walls_seen += 1
		summary += "%s %d, " % [WALL_NAMES[k], seen[k]]
	var pframes := int(probe_after["frames"]) - int(probe_before["frames"])
	var prefreshes := int(probe_after["refreshes"]) - int(probe_before["refreshes"])
	print("INFO  sonde p=%d : couleurs vues dans la carrosserie %d sur 4 (maximum de pixels par capture : %s), %d captures, voiture déplacée de %.0f m, %d maillages en miroir, focus %s" \
		% [p, walls_seen, summary.trim_suffix(", "), shots, moved, painted, DisplayServer.window_is_focused()])
	print("INFO  sonde p=%d : pixels par capture %s" % [p, counts])
	print("INFO  sonde p=%d : voiture a l'arret, pixels rouges dans la carrosserie %d avant le mur, %d apres %d images" % [p, base_red, stopped_red, phase_a_frames])
	if p > 0 and stopped_red < WALL_PIXELS_PER_SHOT:
		fail("Sonde p=%d : voiture à l'arrêt, un mur posé à côté n'apparaît pas dans la carrosserie après %d images (%d pixels rouges, %d avant) : la sonde ne se re-rend pas quand l'hôte le demande." \
			% [p, phase_a_frames, stopped_red, base_red])
		return
	if moved < MIN_METERS:
		fail("La voiture n'a roulé que %.0f m sur %d captures : le test ne mesure rien." % [moved, shots])
		return
	if int(probe_after["idle_writes"]) != 0:
		fail("Sonde p=%d : %d écritures de UpdateMode hors image due." % [p, int(probe_after["idle_writes"])])
		return
	if p > 0:
		var expected := pframes / p
		var tolerance := 1 if p <= 1 else 2
		if absi(prefreshes - expected) > tolerance:
			fail("Sonde p=%d : %d relances sur %d images (attendu %d plus ou moins %d)." % [p, prefreshes, pframes, expected, tolerance])
			return
		if walls_seen < MIN_WALLS_SEEN:
			fail("Sonde p=%d : %d couleurs de mur sur 4 vues dans la carrosserie (minimum %d) alors que la voiture a roulé %.0f m : la sonde ne se re-rend pas (%s)." \
				% [p, walls_seen, MIN_WALLS_SEEN, moved, summary.trim_suffix(", ")])
			return
	print("PASS  sonde p=%d : reflet rendu (%d couleurs de mur vues en route, mur posé voiture à l'arrêt : %d pixels), %d relances sur %d images, idle_writes=0" % [p, walls_seen, stopped_red, prefreshes, pframes])
	quit(0)

func fail(message: String) -> void:
	push_error("FAIL  " + message)
	print("FAIL  " + message)
	quit(1)
