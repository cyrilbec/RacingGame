# Sonde d'un visuel de spéciale importé par Godot : nombre de maillages, surfaces texturées,
# emprise (repère Godot) et matériaux dont les textures sont répétées (uv1_scale > 1).
#
#   Godot_console --headless --path src/clients/RacingGame.Client.Godot --script ../../tools/content/assetto_corsa/probe_stage_visual.gd -- res://stages/sebring/sebring.glb
#
# Le GLB doit déjà être importé (Godot --headless --path src/clients/RacingGame.Client.Godot --import).
extends SceneTree


func _init() -> void:
	var args := OS.get_cmdline_user_args()
	if args.is_empty():
		push_error("Usage : ... --script probe_stage_visual.gd -- res://stages/<id>/<fichier>.glb")
		quit(1)
		return
	var scene := load(args[0]) as PackedScene
	if scene == null:
		push_error("Scène introuvable ou non importée : " + args[0])
		quit(1)
		return
	var root := scene.instantiate()
	var box := AABB()
	var first := true
	var meshes := 0
	var surfaces := 0
	var textured := 0
	var tiled := {}
	var stack: Array = [root]
	while not stack.is_empty():
		var node: Node = stack.pop_back()
		stack.append_array(node.get_children())
		if node is MeshInstance3D:
			meshes += 1
			var bounds: AABB = node.mesh.get_aabb()
			box = bounds if first else box.merge(bounds)
			first = false
			for i in node.mesh.get_surface_count():
				surfaces += 1
				var material = node.mesh.surface_get_material(i)
				if material is BaseMaterial3D:
					if material.albedo_texture != null:
						textured += 1
					if material.uv1_scale.x > 1.01:
						tiled[material.resource_name] = material.uv1_scale.x
	print("PROBE meshes=%d surfaces=%d textured=%d aabb=%s" % [meshes, surfaces, textured, box])
	for name in tiled:
		print("PROBE tiled %s uv1_scale=%.1f" % [name, tiled[name]])
	root.free()
	quit()
