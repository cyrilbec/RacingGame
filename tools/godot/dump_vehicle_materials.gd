extends SceneTree

# Inventaire des materiaux d'un vehicule (plan 36, prompt 01) : instancie le model.tscn du paquet et ecrit
# captures/rendu-voiture/materiaux-<id>.txt (par nom de materiau : classe, surfaces, chemins de noeuds, albedo, textures, metal, rugosite,
# transparence, culling, AABB cumulee dans le repere du modele).
# Usage : godot --path src/clients/RacingGame.Client.Godot --script tools/godot/dump_vehicle_materials.gd -- --vehicle <id> --out <dossier>

const Verify := preload("verify_vehicle.gd")

func _initialize() -> void:
	call_deferred("dump")

func dump() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var id: String = parsed["vehicle"]
	var out := ""
	for i in args.size() - 1:
		if args[i] == "--out":
			out = args[i + 1]
	if out == "":
		push_error("Attendu : -- --vehicle <id> --out <dossier>")
		quit(1)
		return
	var scene := load("res://vehicles/%s/model.tscn" % id) as PackedScene
	if scene == null:
		push_error("model.tscn introuvable pour " + id)
		quit(1)
		return
	var model := scene.instantiate() as Node3D
	root.add_child(model)
	for i in 3:
		await process_frame
	var inverse := model.global_transform.affine_inverse()
	var infos := {}
	for node in model.find_children("*", "MeshInstance3D", true, false):
		var mesh_instance := node as MeshInstance3D
		if mesh_instance.mesh == null:
			continue
		var box := inverse * mesh_instance.global_transform * mesh_instance.mesh.get_aabb()
		for surface in mesh_instance.mesh.get_surface_count():
			var material := mesh_instance.get_active_material(surface)
			var key := "<aucun>" if material == null else material.resource_name
			if not infos.has(key):
				infos[key] = {"material": material, "surfaces": 0, "paths": [], "box": box}
			var info: Dictionary = infos[key]
			info["surfaces"] += 1
			var path := String(model.get_path_to(mesh_instance))
			if info["paths"].size() < 3 and not info["paths"].has(path):
				info["paths"].append(path)
			info["box"] = (info["box"] as AABB).merge(box)
	var lines := PackedStringArray()
	lines.append("Vehicule : %s, %d materiaux" % [id, infos.size()])
	var keys := infos.keys()
	keys.sort()
	for key in keys:
		var info: Dictionary = infos[key]
		var material := info["material"] as Material
		var line := "%s | classe=%s | surfaces=%d | noeuds=%s" % [key, "-" if material == null else material.get_class(), info["surfaces"], ", ".join(info["paths"])]
		if material is BaseMaterial3D:
			var base := material as BaseMaterial3D
			var textures := PackedStringArray()
			for slot in [["albedo", BaseMaterial3D.TEXTURE_ALBEDO], ["metallic", BaseMaterial3D.TEXTURE_METALLIC], ["roughness", BaseMaterial3D.TEXTURE_ROUGHNESS],
					["normal", BaseMaterial3D.TEXTURE_NORMAL], ["emission", BaseMaterial3D.TEXTURE_EMISSION], ["orm", BaseMaterial3D.TEXTURE_ORM]]:
				if base.get_texture(slot[1]) != null:
					textures.append(slot[0])
			line += " | albedo=%s | textures=%s | metallic=%.2f | roughness=%.2f | transparence=%d | cull=%d" % [
				base.albedo_color.to_html(true), ",".join(textures), base.metallic, base.roughness, base.transparency, base.cull_mode]
		var box := info["box"] as AABB
		line += " | aabb=pos(%.2f,%.2f,%.2f) taille(%.2f,%.2f,%.2f)" % [box.position.x, box.position.y, box.position.z, box.size.x, box.size.y, box.size.z]
		lines.append(line)
	DirAccess.make_dir_recursive_absolute(out)
	var path := out.path_join("materiaux-%s.txt" % id)
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		push_error("Ecriture impossible : " + path)
		quit(1)
		return
	file.store_string("\n".join(lines) + "\n")
	file.close()
	print("DUMP OK ", path)
	quit(0)
