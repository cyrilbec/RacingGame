extends "verify_trackside.gd"

# Adds geometric checks to the ordinary trackside run on the pilot stage.
func check_piles(field: Node, instances: Array, stage_id: String) -> String:
	var original := super.check_piles(field, instances, stage_id)
	if original != "" or stage_id != "sebring":
		return original
	var scene := field.get_parent()
	for source in ["SEBRING_6_0119", "SEBRING_3_0890"]:
		var node := scene.find_child(source, true, false)
		if node == null or int(node.get_meta("trackside_cut_triangles", 0)) <= 0:
			return "Zone déformable absente du découpage de " + source
	var board := field.get_node_or_null("Trackside_sebring-board-590") as MeshInstance3D
	if board == null or board.position.distance_to(Vector3(96.665513, -0.116, 418.463473)) > 0.01:
		return "Pose initiale du panneau différente du manifeste Sebring en coordonnées Godot."
	print("TRACKSIDE-GEOMETRY deux surfaces découpées, pose initiale du panneau vérifiée")
	return ""
