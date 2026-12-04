extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Cuisson de l'AO d'une voiture (plan 36, contrat-ao.md), avec affichage :
# godot --path src/clients/RacingGame.Client.Godot --script <racine>/tools/godot/bake_vehicle_ao.gd -- --vehicle <id>
# Ecrit vehicles/<id>/ao.res (voir Vehicle/VehicleAoBaker.cs).

func _initialize() -> void:
	call_deferred("run")

func run() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var vehicle_id: String = parsed["vehicle"]
	var manifest := "res://vehicles/%s/vehicle.json" % vehicle_id
	if DisplayServer.get_name() == "headless" or not FileAccess.file_exists(manifest):
		push_error("Attendu (avec affichage) : -- --vehicle <id> ; manifeste %s" % manifest)
		quit(1)
		return
	var baker: Node = load("res://Vehicle/VehicleAoBaker.cs").new()
	root.add_child(baker)
	baker.call("Bake", manifest)
	var result: Array = await baker.Finished
	if result[0]:
		print("AO OK ", vehicle_id, " ", result[1])
		quit(0)
	else:
		push_error("AO ECHEC %s : %s" % [vehicle_id, result[1]])
		quit(1)
