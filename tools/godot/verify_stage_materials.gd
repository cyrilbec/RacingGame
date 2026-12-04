extends SceneTree

# Verifie les shaders Assetto Corsa des circuits : AcMultilayer.gdshader se compile avec ses uniforms, et
# chaque stages/*/materials.json ne reference que des textures existantes et des parametres coherents.

const Verify := preload("verify_vehicle.gd")

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--stage-materials" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/stage-materials-test/"):
		fail("Attendu : --headless --script verify_stage_materials.gd -- --stage-materials dossier_userdata_isolé")
		return
	var shader := load("res://Track/AcMultilayer.gdshader") as Shader
	if shader == null:
		fail("AcMultilayer.gdshader ne se charge pas.")
		return
	var uniforms := []
	for uniform in shader.get_shader_uniform_list():
		uniforms.append(uniform.name)
	for name in ["base_tex", "mask_tex", "layer_r", "layer_g", "layer_b", "layer_a", "detail_normal", "layer_enabled",
			"layer_tile", "use_base", "replace_base", "use_normal", "detail_mean", "roughness_base"]:
		if not uniforms.has(name):
			fail("Uniform absent du shader : %s." % name)
			return
	var checked := 0
	for stage in DirAccess.get_directories_at("res://stages"):
		var path := "res://stages/%s/materials.json" % stage
		if not FileAccess.file_exists(path):
			continue
		var data = JSON.parse_string(FileAccess.get_file_as_string(path))
		if typeof(data) != TYPE_DICTIONARY or not data.has("materials"):
			fail("%s est illisible." % path)
			return
		for name in data["materials"]:
			var entry: Dictionary = data["materials"][name]
			var files: Array = entry["layers"].duplicate()
			files.append(entry["mask"])
			for key in ["base", "normal"]:
				if entry.has(key):
					files.append(entry[key])
			for file in files:
				var texture = load("res://stages/%s/%s" % [stage, file])
				if not (texture is Texture2D):
					fail("%s : texture introuvable ou non importee (%s)." % [name, file])
					return
			if entry["layerEnabled"].size() != 4 or entry["layerTile"].size() != 4 or not (1.0 in entry["layerEnabled"]):
				fail("%s : couches incoherentes." % name)
				return
			var material := ShaderMaterial.new()
			material.shader = shader
			material.set_shader_parameter("layer_enabled", Vector4(1, 0, 0, 0))
			checked += 1
	print("PASS  shaders AC : %d materiau(x) multicouches verifies." % checked)
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
