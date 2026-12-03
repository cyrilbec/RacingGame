extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Verifie la deformation visuelle des pneus (Porsche par defaut, ou `--vehicle <id>`) (visual.tireDeformation) : les quatre pneus portent le shader
# TireDeformation.gdshader (jantes et etriers gardent leur materiau), la geometrie mesuree est plausible, ForceTireDeformation
# alimente les uniformes d'instance dans le repere local du maillage, ce repere reste orthogonal quand la roue tourne, et
# la deformation disparait (materiaux d'origine) quand l'option est desactivee.

const SHADER_NAME := "TireDeformation.gdshader"
const WHEELS := ["WheelFrontLeft", "WheelFrontRight", "WheelRearLeft", "WheelRearRight"]
const TIRE_KEYS := ["frontLeft", "frontRight", "rearLeft", "rearRight"]

# Noms des maillages de pneu, lus dans visual.tireDeformation.tireMeshes du manifeste du vehicule verifie.
var tires: Array = []

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--tire-deformation" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/tire-deformation-test/"):
		fail("Attendu : --headless --script verify_tire_deformation.gd -- --tire-deformation dossier_userdata_isolé")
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
	if car == null:
		fail("Le véhicule est introuvable.")
		return

	var manifest: Dictionary = Verify.manifest(vehicle_id)
	var meshes: Dictionary = manifest.get("visual", {}).get("tireDeformation", {}).get("tireMeshes", {})
	for key in TIRE_KEYS:
		tires.append(String(meshes.get(key, "")))
	if tires.has(""):
		fail("%s : visual.tireDeformation.tireMeshes doit nommer les quatre pneus." % vehicle_id)
		return
	# 1. Shader sur les pneus, pas sur le reste de la roue.
	for i in 4:
		var problem := check_materials(car, i, true)
		if problem != "":
			fail(problem)
			return
	var shaded := int(car.call("TireDeformationMeshCount"))
	if shaded < 4:
		fail("Au moins un maillage par pneu doit être déformable : %d." % shaded)
		return

	# 2. Géométrie mesurée.
	var wheel_radius: float = find_key(manifest, "wheelRadiusMeters")
	if wheel_radius <= 0.0:
		fail("wheelRadiusMeters introuvable dans le manifeste.")
		return
	# Un véhicule peut avoir des roues avant de rayon propre (frontWheelRadiusMeters, ex. Cup) : les roues avant sont alors comparées à celui-ci.
	var front_radius: float = find_key(manifest, "frontWheelRadiusMeters")
	if front_radius <= 0.0:
		front_radius = wheel_radius
	var geometry := Vector3.ZERO
	for i in 4:
		geometry = car.call("TireDeformationGeometry", i)
		var radius := geometry.x
		var rim := geometry.y
		var width := 2.0 * geometry.z
		var expected := front_radius if i < 2 else wheel_radius
		if absf(radius - expected) > 0.05 * expected or rim >= 0.85 * radius or width < 0.2 or width > 0.4:
			fail("Géométrie du pneu %d hors plage (R %.4f m pour %.4f attendu, Rb %.4f m, 2W %.4f m)." % [i, radius, expected, rim, width])
			return

	# 3. Uniformes dans le repère local.
	var forced: Dictionary = car.call("ForceTireDeformation", 0, 0.015, 0.02, 0.0, 0.0)
	if forced.is_empty():
		fail("ForceTireDeformation ne renvoie rien pour la roue avant gauche.")
		return
	var control: Vector4 = forced["control"]
	var shape: Vector4 = forced["shape"]
	if control.x != 1.0 or shape.x <= 0.0 or shape.y <= 0.0 or absf(shape.x / shape.y - 0.75) > 0.01:
		fail("Uniformes de déformation inattendus : %s" % [forced])
		return
	# Le HUD dessine la forme du pneu 3D (même TireShapeParameters) : ce qu'on force ici doit lui parvenir à l'identique.
	var hud_shape: Vector4 = car.call("TireHudShape", 0)
	if absf(hud_shape.x - 0.015) > 1e-5 or absf(hud_shape.y - 0.02) > 1e-5 or hud_shape.z != 0.0:
		fail("La forme du HUD doit être celle du pneu 3D (δ 15 mm, latéral 20 mm) : %s" % [hud_shape])
		return
	var local_geometry: Vector4 = forced["geometry"]
	if local_geometry.x <= local_geometry.y or local_geometry.y <= 0.0 or local_geometry.z <= 0.0:
		fail("Géométrie locale inattendue : %s" % [forced])
		return
	var zero: Dictionary = car.call("ForceTireDeformation", 0, 0.0, 0.0, 0.0, 0.0)
	var zero_shape: Vector4 = zero["shape"]
	if zero_shape.x != 0.0 or zero_shape.y != 0.0:
		fail("Une déformation nulle doit donner δ = 0 : %s" % [zero])
		return

	# 4. La roue tourne : le bas local change, l'axe reste perpendiculaire.
	var spin := car.get_node_or_null("WheelFrontLeft/Steering/Spin") as Node3D
	if spin == null:
		fail("Le nœud Spin de la roue avant gauche est introuvable.")
		return
	spin.rotation = Vector3.ZERO
	var before: Dictionary = car.call("ForceTireDeformation", 0, 0.015, 0.02, 0.0, 0.0)
	spin.rotation = Vector3(1.0, 0.0, 0.0)
	var after: Dictionary = car.call("ForceTireDeformation", 0, 0.015, 0.02, 0.0, 0.0)
	spin.rotation = Vector3.ZERO
	var down_before: Vector3 = before["down"]
	var down_after: Vector3 = after["down"]
	var axle_after: Vector3 = after["axle"]
	if down_before.distance_to(down_after) < 0.1:
		fail("Le bas local doit changer quand la roue tourne : %s -> %s" % [down_before, down_after])
		return
	if absf(down_after.dot(axle_after)) > 1e-3 or absf(down_before.dot(before["axle"])) > 1e-3:
		fail("Le bas local doit rester perpendiculaire à l'axe : %.5f" % down_after.dot(axle_after))
		return
	car.call("ForceTireDeformation", 0, 0.0, 0.0, 0.0, 0.0)

	# 5. Sans le bloc tireDeformation : aucun matériau de pneu déformable.
	if not bool(car.call("RebuildTireDeformation", false)):
		fail("RebuildTireDeformation(false) est refusé alors que le véhicule déclare tireDeformation.")
		return
	for i in 4:
		var problem := check_materials(car, i, false)
		if problem != "":
			fail(problem)
			return
	if Vector4(car.call("TireHudShape", 0)) != Vector4.ZERO:
		fail("Désactivée, la forme donnée au HUD doit revenir au repos.")
		return
	if int(car.call("TireDeformationMeshCount")) != 0 or not (car.call("ForceTireDeformation", 0, 0.01, 0.0, 0.0, 0.0) as Dictionary).is_empty():
		fail("Désactivée, la déformation doit disparaître.")
		return
	car.call("RebuildTireDeformation", true)
	if int(car.call("TireDeformationMeshCount")) < 4:
		fail("La déformation doit revenir quand l'option est réactivée.")
		return

	print("PASS  [%s] pneus déformables (%d maillages), R %.4f m / Rb %.4f m / 2W %.4f m, δ local %.4f / vy %.4f, bas local pivoté de %.2f" % [
		vehicle_id, shaded, geometry.x, geometry.y, 2.0 * geometry.z, shape.x, shape.y, down_before.distance_to(down_after)])
	quit(0)

# Vérifie les matériaux de la roue i : les maillages du pneu portent le shader (ou non), le reste de la roue jamais.
func check_materials(car: Node, i: int, expect_shader: bool) -> String:
	var wheel := car.get_node_or_null(WHEELS[i])
	if wheel == null:
		return "Le moyeu %s est introuvable." % WHEELS[i]
	# Le manifeste peut donner un chemin (« TireFrontLeft/tyre… ») ou un nom seul : chemin d'abord, puis nom du dernier segment.
	var tire := wheel.get_node_or_null(tires[i])
	if tire == null:
		tire = wheel.find_child(String(tires[i]).get_file(), true, false)
	if tire == null:
		return "Le pneu %s est introuvable sous %s." % [tires[i], WHEELS[i]]
	var meshes := wheel.find_children("*", "MeshInstance3D", true, false)
	var tire_with_shader := 0
	for mesh in meshes:
		var is_tire: bool = tire == mesh or tire.is_ancestor_of(mesh)
		var count := shaded_surfaces(mesh as MeshInstance3D)
		if is_tire:
			tire_with_shader += count
		elif count > 0:
			return "%s (hors pneu) ne doit pas porter le shader de déformation." % mesh.name
	if expect_shader and tire_with_shader == 0:
		return "Aucune surface du pneu %s ne porte %s." % [tires[i], SHADER_NAME]
	if not expect_shader and tire_with_shader > 0:
		return "Le pneu %s ne doit plus porter %s." % [tires[i], SHADER_NAME]
	return ""

func shaded_surfaces(mesh: MeshInstance3D) -> int:
	var count := 0
	if mesh.mesh == null:
		return 0
	for surface in mesh.mesh.get_surface_count():
		var material := mesh.get_surface_override_material(surface) as ShaderMaterial
		if material != null and material.shader != null and material.shader.resource_path.ends_with(SHADER_NAME):
			count += 1
	return count

func find_key(node: Variant, key: String) -> float:
	if node is Dictionary:
		if node.has(key):
			return float(node[key])
		for value in node.values():
			var found := find_key(value, key)
			if found > 0.0:
				return found
	elif node is Array:
		for value in node:
			var found := find_key(value, key)
			if found > 0.0:
				return found
	return 0.0

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
