extends RefCounted

# Aide partagee des scripts verify_*.gd : choix du vehicule par `--vehicle <id>` (defaut : la Porsche, vehicule de reference).
# Usage : const Verify := preload("verify_vehicle.gd") ; var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args()).

const REFERENCE := "2024_porsche_992_gt3_r"

# Retire la paire `--vehicle <id>` des arguments : {"args": arguments restants, "vehicle": identifiant}.
static func parse(raw: PackedStringArray) -> Dictionary:
	var args := PackedStringArray()
	var id := REFERENCE
	var i := 0
	while i < raw.size():
		if raw[i] == "--vehicle" and i + 1 < raw.size():
			id = raw[i + 1]
			i += 2
			continue
		args.append(raw[i])
		i += 1
	return {"args": args, "vehicle": id}

# vehicle.json du package, ou un dictionnaire vide s'il est absent ou invalide.
static func manifest(id: String) -> Dictionary:
	var path := "res://vehicles/%s/vehicle.json" % id
	if not FileAccess.file_exists(path):
		return {}
	var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	return parsed if typeof(parsed) == TYPE_DICTIONARY else {}

# Dossier utilisateur du jeu Godot (HostPaths) : <APPDATA>/RacingGame/godot, celui que verify.ps1 isole par test.
static func user_data_dir() -> String:
	return OS.get_data_dir().path_join("RacingGame/godot").replace("\\", "/").simplify_path()

# Reglages enregistres du vehicule (vehicle-settings.json), apres ecriture des reglages en attente (comme a la fermeture de la fenetre).
static func saved_settings(controls: Node, vehicle: String) -> Dictionary:
	controls.notification(Node.NOTIFICATION_WM_CLOSE_REQUEST)
	var path := user_data_dir().path_join("vehicle-settings.json")
	if not FileAccess.file_exists(path):
		return {}
	var parsed: Variant = JSON.parse_string(FileAccess.get_file_as_string(path))
	return parsed.get("vehicles", {}).get(vehicle, {}) if typeof(parsed) == TYPE_DICTIONARY else {}

# Selection de cockpit enregistree : -1 (NaN pour la repartition) = valeur par defaut de la voiture.
static func describe_cockpit(controls: Node, vehicle: String) -> Dictionary:
	var saved := saved_settings(controls, vehicle)
	var read := func(key: String, fallback: float) -> float:
		var value: Variant = saved.get(key)
		return fallback if value == null else float(value)
	return {"abs": read.call("absLevel", -1.0), "tc": read.call("tcLevel", -1.0), "bias": read.call("brakeBiasOffsetPercent", NAN),
		"map": read.call("engineMap", -1.0), "throttle": read.call("throttleLevel", -1.0)}

# Ecrit la requete de session du dossier utilisateur (`--write-session` de Physics.Headless, comme le launcher).
# `vehicle` et `stage` : "-" garde la valeur courante. Rend "" si elle est ecrite, sinon le message de refus.
# `replay_step_count` : nombre de pas du dernier rejeu ecrit (0 sans rejeu ou apres un refus).
static var replay_step_count := 0

static func write_session(vehicle: String, stage: String, options: Dictionary = {}, replay: String = "") -> String:
	replay_step_count = 0
	var client := ProjectSettings.globalize_path("res://")
	var args := PackedStringArray(["run", "--project", client.path_join("../../RacingGame.Physics.Headless").simplify_path(),
		"-c", "Release", "--no-build", "--", "--write-session", vehicle, stage, "--content", client])
	for id in options:
		args.append_array(PackedStringArray(["--set", "%s=%s" % [id, options[id]]]))
	if replay != "":
		args.append_array(PackedStringArray(["--replay", ProjectSettings.globalize_path(replay)]))
	var output := []
	var code := OS.execute("dotnet", args, output, true)
	# Headless pas encore compile en Release : le compiler puis reessayer.
	if code != 0 and not FileAccess.file_exists(args[2].path_join("bin/Release/net10.0/RacingGame.Physics.Headless.dll")):
		args.remove_at(args.find("--no-build"))
		output = []
		code = OS.execute("dotnet", args, output, true)
	if code == 0:
		for line in "".join(PackedStringArray(output)).split("
"):
			if line.begins_with("Option refusée"):
				push_warning(line.strip_edges())
			elif line.begins_with("Pas du rejeu : "):
				replay_step_count = line.get_slice(":", 1).strip_edges().to_int()
		return ""
	var message := "".join(PackedStringArray(output)).strip_edges()
	return message if message != "" else "Requête de session refusée sans message."

# Entre la scene de course : elle lit la requete ecrite (ou le `--session <fichier>` de la ligne de commande).
static func enter_race(parent: Node) -> Node:
	var game: Node = load("res://Main.tscn").instantiate()
	parent.add_child(game)
	parent.get_tree().current_scene = game
	return game

# Lance une partie : pose les options {identifiant: valeur} du catalogue, puis entre la scene de course.
# `parent` : la fenetre racine (`root` d'un script SceneTree). Rend "" si la scene de course est entree, sinon le message d'erreur.
static func start(parent: Node, options: Dictionary) -> String:
	var others := options.duplicate()
	others.erase("session.vehicle")
	others.erase("session.stage")
	var error := write_session(options.get("session.vehicle", "-"), options.get("session.stage", "-"), others)
	if error != "":
		return error
	var game := enter_race(parent)
	return "" if String(game.get("StagePackageId")) != "" else "La partie ne démarre pas."
