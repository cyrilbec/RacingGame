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

# Lance une partie par SessionSetup (le chemin du launcher) : pose les options {identifiant: valeur}, puis StartSession.
# `parent` : la fenetre racine (`root` d'un script SceneTree). Rend "" si la scene de course est entree, sinon le message d'erreur.
static func start(parent: Node, options: Dictionary) -> String:
	var setup = load("res://Assembly/SessionSetup.cs").new()
	parent.add_child(setup)
	for id in options:
		setup.SetOption(id, options[id])
	if setup.StartSession():
		return ""
	var message := String(setup.Status)
	return message if message != "" else "Partie refusée sans message."
