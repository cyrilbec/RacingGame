extends SceneTree

# Verifie les rubans d'habillage de la chaussee d'un circuit (Sebring par defaut, --stage <id> pour un autre) : RoadRibbons present,
# autant de rubans par type que ribbons.json, aucun noeud sans maillage, aucun point de ruban a plus de 3 cm du sol visible.
# Affiche RUBANS total=<n> et l'ecart maximal au sol.

const Verify := preload("../../tools/godot/verify_vehicle.gd")

const DEFAULT_STAGE := "sebring"
const GROUND_TOLERANCE := 0.03
const SAMPLE_STEP := 3

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var stage_id := DEFAULT_STAGE
	if args.size() == 4 and args[2] == "--stage":
		stage_id = args[3]
		args = args.slice(0, 2)
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--ribbons" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/ribbons/"):
		fail("Attendu : --headless --script verify_ribbons.gd -- --ribbons dossier_userdata_isole [--stage identifiant]")
		return
	var data = JSON.parse_string(FileAccess.get_file_as_string("res://stages/%s/ribbons.json" % stage_id))
	if typeof(data) != TYPE_DICTIONARY:
		fail("ribbons.json est illisible.")
		return
	var expected := {}
	for ribbon in data["ribbons"]:
		expected[ribbon["kind"]] = int(expected.get(ribbon["kind"], 0)) + 1
		if ribbon["points"].size() < 2:
			fail("Ruban %s a moins de 2 points." % ribbon["kind"])
			return
		for i in range(1, ribbon["points"].size()):
			var a: Array = ribbon["points"][i - 1]
			var b: Array = ribbon["points"][i]
			if Vector3(a[0], a[1], a[2]).distance_to(Vector3(b[0], b[1], b[2])) > 1.0 + 1e-3:
				fail("Ruban %s : pas de plus de 1 m." % ribbon["kind"])
				return
	# Bandes de pied de mur (wallfoot.json, plan 94) : comptes par type seulement (maillage a lignes, hors controle du sol).
	var wall_path := "res://stages/%s/wallfoot.json" % stage_id
	if FileAccess.file_exists(wall_path):
		var wall = JSON.parse_string(FileAccess.get_file_as_string(wall_path))
		if typeof(wall) != TYPE_DICTIONARY:
			fail("wallfoot.json est illisible.")
			return
		for ribbon in wall["ribbons"]:
			var rows: Array = ribbon["rows"]
			if rows.size() < 2 or rows[0].size() < 2:
				continue
			expected[ribbon["kind"]] = int(expected.get(ribbon["kind"], 0)) + 1
	var error := Verify.start(root, {"session.stage": stage_id})
	if error != "":
		fail(error)
		return
	for i in 12:
		await process_frame
	var game := current_scene
	if game == null:
		fail("%s ne demarre pas." % stage_id)
		return
	var field := game.find_child("RoadRibbons", true, false)
	if field == null:
		fail("RoadRibbons absent du decor de %s." % stage_id)
		return
	var stats: Dictionary = field.call("Stats")
	print("RUBANS total=%d noeuds=%d" % [stats["rubans"], stats["noeuds"]])
	var total := 0
	for kind in expected:
		total += int(expected[kind])
		if int(stats.get(kind, 0)) != int(expected[kind]):
			fail("Rubans %s : %d, ribbons.json en compte %d." % [kind, int(stats.get(kind, 0)), int(expected[kind])])
			return
		print("RUBANS %s=%d" % [kind, int(expected[kind])])
	if int(stats["rubans"]) != total:
		fail("Rubans : %d, ribbons.json en compte %d." % [int(stats["rubans"]), total])
		return
	for node in field.get_children():
		var mesh: Mesh = (node as MeshInstance3D).mesh if node is MeshInstance3D else null
		if mesh == null or mesh.get_surface_count() == 0:
			fail("Noeud %s sans maillage." % node.name)
			return
	var worst := ground_gap(field, data["ribbons"])
	if worst < 0.0:
		fail("Un point de ruban n'a pas de sol sous lui (voir l'erreur precedente).")
		return
	print("RUBANS ecart maximal au sol = %.1f mm" % (worst * 1000.0))
	if worst > GROUND_TOLERANCE:
		fail("Ruban a %.1f cm du sol (maximum 3 cm)." % (worst * 100.0))
		return
	print("PASS  Rubans de chaussee : %d rubans, %d noeuds, sol a %.1f mm au plus." % [total, stats["noeuds"], worst * 1000.0])
	quit(0)

# Ecart de hauteur au sol visible (triangles des maillages du decor hors rubans, bord de piste et vegetation), echantillon de points.
func ground_gap(field: Node, ribbons: Array) -> float:
	var visual := field.get_parent()
	var meshes: Array = []
	for node in visual.find_children("*", "MeshInstance3D", true, false):
		var instance := node as MeshInstance3D
		if instance.mesh == null or field.is_ancestor_of(instance):
			continue
		var aabb := instance.global_transform * instance.get_aabb()
		meshes.append([instance, aabb, null])
	var worst := 0.0
	var checked := 0
	for r in range(0, ribbons.size(), SAMPLE_STEP):
		var points: Array = ribbons[r]["points"]
		for index in [0, points.size() / 2, points.size() - 1]:
			var p: Array = points[index]
			var at: Vector3 = field.to_global(Vector3(p[0], p[1], p[2]))
			var best := INF
			for entry in meshes:
				var aabb: AABB = entry[1]
				if at.x < aabb.position.x or at.x > aabb.end.x or at.z < aabb.position.z or at.z > aabb.end.z:
					continue
				if entry[2] == null:
					entry[2] = (entry[0] as MeshInstance3D).mesh.generate_triangle_mesh()
				var tri: TriangleMesh = entry[2]
				if tri == null:
					continue
				var inverse: Transform3D = (entry[0] as MeshInstance3D).global_transform.affine_inverse()
				# Une extremite de joint tombe sur l'arete d'un triangle : le rayon central peut passer dans la fissure, d'ou cinq rayons a 2 cm.
				for shift in [Vector2.ZERO, Vector2(0.02, 0), Vector2(-0.02, 0), Vector2(0, 0.02), Vector2(0, -0.02)]:
					var origin := at + Vector3(shift.x, 0.5, shift.y)
					var hit := tri.intersect_ray(inverse * origin, inverse.basis * Vector3.DOWN)
					if hit.is_empty():
						continue
					var y: float = ((entry[0] as MeshInstance3D).global_transform * (hit["position"] as Vector3)).y
					best = minf(best, absf(y - at.y))
			if best == INF:
				push_error("Point de ruban (%.2f, %.2f, %.2f) sans sol." % [at.x, at.y, at.z])
				return -1.0
			if best > GROUND_TOLERANCE:
				print("RUBANS hors sol : %s #%d (%.2f, %.2f, %.2f) ecart %.1f mm" % [ribbons[r]["kind"], r, at.x, at.y, at.z, best * 1000.0])
			if best > worst:
				worst = best
				print("RUBANS pire : %s (%.2f, %.2f, %.2f) ecart %.1f mm" % [ribbons[r]["kind"], at.x, at.y, at.z, best * 1000.0])
			checked += 1
	print("RUBANS sol : %d points controles" % checked)
	return worst

func fail(message: String) -> void:
	push_error(message)
	quit(1)
