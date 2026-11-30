extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Mesure le surcout GPU du rendu du pare-brise simule (plan 21-pluie-simulee, contrat-rendu.md) : Porsche (ou `--vehicle <id>`), vue interieure, pluie I 60.
#   (a) calque retire (reference) ; (b) calque analytique actuel (WindscreenRain.gdshader) ;
#   (c) pour N gouttes (2 048, 4 096) et TexW (1 024, 2 048) : SubViewport + MultiMeshInstance2D (WindscreenDrops.gdshader), film en ImageTexture,
#       calque WindscreenGlass.gdshader ; tampon des gouttes et film renvoyes a chaque image comme en jeu.
# Temps GPU = fenetre principale + SubViewport (viewport_get_measured_render_time_gpu), 120 images apres 10 de chauffe.
# Retenu : le couple le plus grand (N d'abord, puis TexW) dont (c) - (a) <= 0,8 ms ; sinon le plus petit s'il est <= 1,0 ms ; sinon blocage.
# Avec affichage : --script measure_windscreen_gpu.gd -- --windscreen-gpu dossier_userdata_isole (contenant /windscreen-gpu-test/).
# Sortie : lignes INFO, artifacts/pluie-simulee/gpu.txt, PASS final.

const INTENSITY := 0.6
const RAIN_MM_PER_H := 28.93  # 0,2 + 79,8 * 0,6^2
const FRAMES := 120
const WARMUP := 10
const BUDGET_MS := 0.8
const LIMIT_MS := 1.0
const FILM_CELLS := Vector2i(128, 64)
const DROP_COUNTS := [4096, 2048]
const TEX_WIDTHS := [2048, 1024]

var _lines := PackedStringArray()

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() == "headless" or args.size() != 2 or args[0] != "--windscreen-gpu" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/windscreen-gpu-test/"):
		fail("Attendu : (avec affichage) --script measure_windscreen_gpu.gd -- --windscreen-gpu dossier_userdata_isolé")
		return
	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le sélecteur ne se charge pas.")
		return
	await scene_changed
	var vehicles := menu.get_node("%Vehicles") as ItemList
	var index := Verify.index_in(vehicles, vehicle_id)
	if index < 0:
		fail("Le véhicule %s est absent du sélecteur." % vehicle_id)
		return
	vehicles.select(index)
	menu.get_node("%StartButton").pressed.emit()
	for i in 20:
		await process_frame
	var game := current_scene
	var car := game.get_node_or_null("Vehicle")
	var cam := game.get_node_or_null("ChaseCamera")
	if car == null or cam == null:
		fail("Véhicule ou caméra introuvable.")
		return
	var guard := 0
	while int(cam.get("ViewIndex")) != 2 and guard < 4:
		cam.call("ToggleView")
		await process_frame
		await process_frame
		guard += 1
	if int(cam.get("ViewIndex")) != 2:
		fail("La vue intérieure est indisponible.")
		return
	game.call("SetRainForVerification", INTENSITY)
	for i in 10:
		await process_frame
	var state: Dictionary = car.call("DriveWindscreen", 0, RAIN_MM_PER_H, 40.0)
	if state.is_empty() or not bool(state["overlay"]):
		fail("Le calque de pluie n'est pas actif : %s" % [state])
		return
	var glass := find_glass(car)
	if glass == null:
		fail("Maillage de pare-brise (WindscreenRain.gdshader en material_overlay) introuvable.")
		return
	var analytic := glass.material_overlay
	var aabb := glass.get_aabb()
	log_line("INFO  Vitre : boîte locale %s, maillage %s" % [aabb.size, glass.name])

	# (b) calque analytique actuel, (a) calque retiré.
	var with_layer := await gpu_ms(null)
	log_line("INFO  (b) calque analytique actuel : %.3f ms" % with_layer)
	await capture("calque-actuel.png")
	glass.material_overlay = null
	var reference := await gpu_ms(null)
	log_line("INFO  (a) calque retiré (référence) : %.3f ms" % reference)

	# (c) rendu simule : candidats du plus grand au plus petit (N d'abord).
	var chosen := {}
	var smallest := {}
	for n: int in DROP_COUNTS:
		for tex_w: int in TEX_WIDTHS:
			var rig := build_rig(glass, aabb, n, tex_w)
			glass.material_overlay = rig["material"]
			var total := await gpu_ms(rig)
			var cost := total - reference
			await capture("simule-%d-%d.png" % [n, tex_w])
			log_line("INFO  (c) N=%d TexW=%d (TexH=%d) : %.3f ms, surcoût %.3f ms" % [n, tex_w, rig["tex_h"], total, cost])
			smallest = {"n": n, "tex_w": tex_w, "cost": cost}
			if chosen.is_empty() and cost <= BUDGET_MS:
				chosen = {"n": n, "tex_w": tex_w, "cost": cost}
			glass.material_overlay = null
			(rig["viewport"] as Node).queue_free()
			await process_frame
	glass.material_overlay = analytic
	game.call("SetRainForVerification", 0.0)
	if chosen.is_empty():
		if float(smallest["cost"]) > LIMIT_MS:
			log_line("INFO  Bloqué (budget GPU : %.3f ms) pour N=%d TexW=%d" % [float(smallest["cost"]), smallest["n"], smallest["tex_w"]])
			write_report(output_directory())
			fail("Budget GPU dépassé : %.3f ms pour le plus petit couple." % float(smallest["cost"]))
			return
		chosen = smallest
	log_line("INFO  Retenu : TexW=%d Capacity=%d, (a) %.3f ms, (b) %.3f ms, (c) %.3f ms (surcoût %.3f ms)" % [
		chosen["tex_w"], chosen["n"], reference, with_layer, reference + float(chosen["cost"]), float(chosen["cost"])])
	log_line("PASS  Mesure GPU du pare-brise simulé")
	write_report(output_directory())
	quit(0)

# Capture de la fenetre (controle de visibilite de la vitre), artifacts/pluie-simulee/.
func capture(file_name: String) -> void:
	await RenderingServer.frame_post_draw
	root.get_texture().get_image().save_png(output_directory().path_join(file_name))

func output_directory() -> String:
	var path := ProjectSettings.globalize_path("res://../../artifacts/pluie-simulee")
	DirAccess.make_dir_recursive_absolute(path)
	return path

func log_line(line: String) -> void:
	print(line)
	_lines.append(line)

func write_report(directory: String) -> void:
	var file := FileAccess.open(directory.path_join("gpu.txt"), FileAccess.WRITE)
	if file != null:
		file.store_string("\n".join(_lines) + "\n")

func find_glass(node: Node) -> MeshInstance3D:
	if node is MeshInstance3D:
		var mesh := node as MeshInstance3D
		var overlay := mesh.material_overlay as ShaderMaterial
		if overlay != null and overlay.shader != null and overlay.shader.resource_path.ends_with("WindscreenRain.gdshader"):
			return mesh
	for child in node.get_children():
		var found := find_glass(child)
		if found != null:
			return found
	return null

# SubViewport + MultiMesh + film + materiau de vitre pour N gouttes et TexW donnes.
func build_rig(glass: MeshInstance3D, aabb: AABB, n: int, tex_w: int) -> Dictionary:
	var w := aabb.size.x
	var h := sqrt(aabb.size.y * aabb.size.y + aabb.size.z * aabb.size.z)
	var tex_h := clampi(roundi(tex_w * h / w), 64, 2048)
	var viewport := SubViewport.new()
	viewport.size = Vector2i(tex_w, tex_h)
	viewport.transparent_bg = true
	viewport.use_hdr_2d = true
	viewport.render_target_clear_mode = SubViewport.CLEAR_MODE_ALWAYS
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
	var multimesh := MultiMesh.new()
	multimesh.transform_format = MultiMesh.TRANSFORM_2D
	multimesh.use_custom_data = true
	var quad := QuadMesh.new()
	quad.size = Vector2.ONE
	multimesh.mesh = quad
	multimesh.instance_count = n
	multimesh.visible_instance_count = n
	var instance := MultiMeshInstance2D.new()
	instance.multimesh = multimesh
	var drops_material := ShaderMaterial.new()
	drops_material.shader = load("res://Vehicle/WindscreenDrops.gdshader")
	instance.material = drops_material
	viewport.add_child(instance)
	root.add_child(viewport)
	viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS

	# Gouttes non recouvrantes : grille jitteree, a dans [0,8 ; 3] mm.
	var rng := RandomNumberGenerator.new()
	rng.seed = 21
	var cols := ceili(sqrt(float(n) * tex_w / tex_h))
	var rows := ceili(float(n) / cols)
	var cell := Vector2(float(tex_w) / cols, float(tex_h) / rows)
	var buffer := PackedFloat32Array()
	buffer.resize(n * 12)
	for i in n:
		var a := rng.randf_range(0.8, 3.0) * 0.001
		var s := 2.0 * a * tex_w / w
		var jitter := Vector2(maxf(cell.x - s, 0.0), maxf(cell.y - s, 0.0)) * 0.5
		var center := Vector2((i % cols) + 0.5, (i / cols) + 0.5) * cell
		var p := center + Vector2(rng.randf_range(-1.0, 1.0) * jitter.x, rng.randf_range(-1.0, 1.0) * jitter.y)
		var o := i * 12
		buffer[o] = s
		buffer[o + 3] = p.x
		buffer[o + 5] = s
		buffer[o + 7] = p.y
		buffer[o + 8] = a * 1000.0
	# Film aleatoire 0-40 um.
	var film := PackedFloat32Array()
	film.resize(FILM_CELLS.x * FILM_CELLS.y)
	for i in film.size():
		film[i] = rng.randf_range(0.0, 40.0)
	var film_bytes := film.to_byte_array()
	var film_image := Image.create_from_data(FILM_CELLS.x, FILM_CELLS.y, false, Image.FORMAT_RF, film_bytes)
	var film_texture := ImageTexture.create_from_image(film_image)

	var material := ShaderMaterial.new()
	material.shader = load("res://Vehicle/WindscreenGlass.gdshader")
	var ey := Vector3(0.0, aabb.size.y, aabb.size.z).normalized()
	material.set_shader_parameter("model_from_mesh", Projection.IDENTITY)
	material.set_shader_parameter("glass_origin", aabb.position)
	material.set_shader_parameter("glass_x", Vector3.RIGHT)
	material.set_shader_parameter("glass_y", ey)
	material.set_shader_parameter("glass_size", Vector2(w, h))
	material.set_shader_parameter("drop_tex", viewport.get_texture())
	material.set_shader_parameter("film_tex", film_texture)
	material.set_shader_parameter("drop_texel", Vector2(1.0 / tex_w, 1.0 / tex_h))
	material.set_shader_parameter("drop_texel_mm", Vector2(1000.0 * w / tex_w, 1000.0 * h / tex_h))
	return {"material": material, "viewport": viewport, "multimesh": multimesh, "buffer": buffer,
		"film_image": film_image, "film_texture": film_texture, "film_bytes": film_bytes, "tex_h": tex_h}

# Temps GPU moyen (ms) de l'image : fenetre principale + SubViewport du rig (tampon et film renvoyes a chaque image).
func gpu_ms(rig: Variant) -> float:
	var main := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(main, true)
	var sub := RID()
	if rig != null:
		sub = (rig["viewport"] as SubViewport).get_viewport_rid()
		RenderingServer.viewport_set_measure_render_time(sub, true)
	var total := 0.0
	var sub_total := 0.0
	for i in WARMUP + FRAMES:
		if rig != null:
			RenderingServer.multimesh_set_buffer(rig["multimesh"].get_rid(), rig["buffer"])
			(rig["film_image"] as Image).set_data(FILM_CELLS.x, FILM_CELLS.y, false, Image.FORMAT_RF, rig["film_bytes"])
			(rig["film_texture"] as ImageTexture).update(rig["film_image"])
		await process_frame
		if i >= WARMUP:
			total += RenderingServer.viewport_get_measured_render_time_gpu(main)
			if rig != null:
				sub_total += RenderingServer.viewport_get_measured_render_time_gpu(sub)
	total += sub_total
	if rig != null:
		print("INFO  (dont SubViewport %.3f ms)" % (sub_total / FRAMES))
	RenderingServer.viewport_set_measure_render_time(main, false)
	if rig != null:
		RenderingServer.viewport_set_measure_render_time(sub, false)
	return total / FRAMES

func fail(message: String) -> void:
	push_error(message)
	quit(1)
