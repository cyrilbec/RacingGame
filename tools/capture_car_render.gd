extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Captures de rendu d'une voiture (plan 36, contrat-capture.md), avec affichage :
# -- --capture <dossier> --vehicle <id> --state propre|sale|pluie|degats [--wheel-spin <rad/s>]
# --wheel-spin force la vitesse angulaire des roues pour le flou de rotation des jantes (absent : vitesse publiee, 0 a l'arret).
# Ecrit <vue>.png (34avant, profil, 34arriere, roue, poursuite, cockpit) et gpu.txt (temps GPU moyen en vue poursuite).
# Les 4 vues exterieures utilisent une Camera3D dediee, placee exactement dans le repere du modele (la camera libre de ChaseCamera
# ne pose que par orbite ou vol, sans position imposee) ; poursuite et cockpit passent par ToggleView de ChaseCamera.

const WIDTH := 1920
const HEIGHT := 1080
const EXTERIOR_FOV := 50.0

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var raw: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var output := ""
	var state := "propre"
	var wheel_spin := -1.0
	for i in raw.size() - 1:
		if raw[i] == "--capture":
			output = raw[i + 1]
		elif raw[i] == "--state":
			state = raw[i + 1]
		elif raw[i] == "--wheel-spin":
			wheel_spin = float(raw[i + 1])
	if output == "" or DisplayServer.get_name() == "headless":
		fail("Attendu (avec affichage) : -- --capture <dossier> --vehicle <id> --state <etat>")
		return
	DirAccess.make_dir_recursive_absolute(output)
	DisplayServer.window_set_size(Vector2i(WIDTH, HEIGHT))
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
	for i in 90:
		await process_frame
	var game := current_scene
	var car := game.get_node_or_null("Vehicle") as Node3D
	var cam := game.get_node_or_null("ChaseCamera") as Camera3D
	if car == null or cam == null:
		fail("Véhicule ou caméra introuvable.")
		return
	hide_interface(game)
	if state == "pluie":
		game.call("SetRainForVerification", 0.6)
	if state == "pluie" or state == "sale" or state == "degats":
		if car.has_method("SetSurfaceStateForVerification"):
			car.call("SetSurfaceStateForVerification", state)
		else:
			push_warning("SetSurfaceStateForVerification absent : état %s ignoré." % state)
	if wheel_spin >= 0.0:
		if car.has_method("SetWheelSpinForVerification"):
			car.call("SetWheelSpinForVerification", wheel_spin)
		else:
			push_warning("SetWheelSpinForVerification absent : --wheel-spin ignore.")
	for i in 30:
		await process_frame

	var frame := car_frame(car)
	var box: AABB = frame["box"]
	var length := box.size.z
	var height := box.size.y
	var centre := box.get_center()
	var low := box.position.y
	var views := {
		"34avant": [Vector3(centre.x - 0.9 * length, low + 0.45 * height, centre.z - 0.95 * length), centre],
		"profil": [Vector3(centre.x - 1.3 * length, low + 0.35 * height, centre.z), centre],
		"34arriere": [Vector3(centre.x + 0.9 * length, low + 0.5 * height, centre.z + 0.95 * length), centre],
	}
	var wheel := car.find_child("WheelFrontLeft", true, false) as Node3D
	if wheel == null:
		fail("WheelFrontLeft introuvable.")
		return
	var wheel_local: Vector3 = (frame["inverse"] as Transform3D) * wheel.global_position
	var outward := Vector3(-1, 0, -0.6).normalized()
	views["roue"] = [wheel_local + outward * 1.6, wheel_local]

	var external := Camera3D.new()
	external.fov = EXTERIOR_FOV
	external.near = 0.05
	external.far = 500.0
	game.add_child(external)
	var model_to_world: Transform3D = frame["to_world"]
	for view in ["34avant", "profil", "34arriere", "roue"]:
		var pair: Array = views[view]
		var eye: Vector3 = model_to_world * (pair[0] as Vector3)
		var target: Vector3 = model_to_world * (pair[1] as Vector3)
		external.global_transform = Transform3D(Basis.IDENTITY, eye).looking_at(target, Vector3.UP)
		external.make_current()
		if not await capture(output.path_join(view + ".png")):
			return
	external.queue_free()
	cam.make_current()

	var guard := 0
	if bool(cam.get("FreeCameraActive")):
		cam.call("ToggleFreeCamera")
	while int(cam.get("ViewIndex")) != 0 and guard < 8:
		cam.call("ToggleView")
		await process_frame
		await process_frame
		guard += 1
	for i in 10:
		await process_frame
	if not await capture(output.path_join("poursuite.png")):
		return
	var gpu := await gpu_ms(60)
	var file := FileAccess.open(output.path_join("gpu.txt"), FileAccess.WRITE)
	file.store_string("gpu_ms=%.3f\nvehicule=%s\netat=%s\n" % [gpu, vehicle_id, state])
	file.close()
	while int(cam.get("ViewIndex")) != 2 and guard < 16:
		cam.call("ToggleView")
		await process_frame
		await process_frame
		guard += 1
	if int(cam.get("ViewIndex")) != 2:
		fail("La vue intérieure est indisponible.")
		return
	if not await capture(output.path_join("cockpit.png")):
		return
	print("CAPTURE OK ", output)
	quit(0)

# Masque tout calque et tout controle de la scene de jeu (HUD).
func hide_interface(node: Node) -> void:
	for child in node.get_children():
		if child is CanvasLayer or child is Control:
			child.set("visible", false)
		else:
			hide_interface(child)

# AABB de tous les MeshInstance3D visibles de la voiture, dans le repere du modele (X droite, Y haut, Z arriere).
func car_frame(car: Node3D) -> Dictionary:
	var model: Node3D = car
	var best := 0
	for child in car.get_children():
		var count := child.find_children("*", "MeshInstance3D", true, false).size()
		if child is Node3D and count > best:
			best = count
			model = child
	var inverse := model.global_transform.affine_inverse()
	var box := AABB()
	var first := true
	for node in model.find_children("*", "MeshInstance3D", true, false):
		var mesh_instance := node as MeshInstance3D
		if mesh_instance.mesh == null or not mesh_instance.is_visible_in_tree():
			continue
		var part := inverse * mesh_instance.global_transform * mesh_instance.mesh.get_aabb()
		box = part if first else box.merge(part)
		first = false
	return {"box": box, "inverse": inverse, "to_world": model.global_transform}

func capture(path: String) -> bool:
	for i in 3:
		await process_frame
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	if image.get_width() != WIDTH or image.get_height() != HEIGHT:
		image.resize(WIDTH, HEIGHT, Image.INTERPOLATE_LANCZOS)
	if image.save_png(path) != OK:
		fail("Impossible d'enregistrer " + path)
		return false
	return true

# Temps GPU moyen (ms) de la fenetre principale sur `frames` images.
func gpu_ms(frames: int) -> float:
	var viewport := root.get_viewport_rid()
	RenderingServer.viewport_set_measure_render_time(viewport, true)
	for i in 10:
		await process_frame
	var total := 0.0
	for i in frames:
		await process_frame
		total += RenderingServer.viewport_get_measured_render_time_gpu(viewport)
	RenderingServer.viewport_set_measure_render_time(viewport, false)
	return total / frames

func fail(message: String) -> void:
	push_error(message)
	quit(1)
