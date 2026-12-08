extends SceneTree

# Réglages de rendu du plan 86 côté Godot : un PASS ou un FAIL par contrôle, code de retour non nul au moindre échec.

var failures := 0

func _initialize() -> void:
	call_deferred("verify")

func check(name: String, ok: bool, detail: String = "") -> void:
	if ok:
		print("PASS  %s" % name)
	else:
		failures += 1
		print("FAIL  %s %s" % [name, detail])

func verify() -> void:
	var shader := load("res://Track/GrassBlades.gdshader") as Shader
	check("GrassVariation : shader des brins chargé", shader != null)
	if shader != null:
		var names := []
		for u in shader.get_shader_uniform_list():
			names.append(u["name"])
		check("GrassVariation : uniforme grass_varied déclaré", names.has("grass_varied"), str(names))
		var material := ShaderMaterial.new()
		material.shader = shader
		for choice in [0.0, 1.0]:
			material.set_shader_parameter("grass_varied", choice)
			check("GrassVariation : valeur %s relue" % choice, is_equal_approx(float(material.get_shader_parameter("grass_varied")), choice))
	var source := FileAccess.get_file_as_string("res://Look/GrassVariation.cs")
	check("GrassVariation : Look/GrassVariation.cs pose grass_varied", source.contains("grass_varied"))
	quit(1 if failures > 0 else 0)
