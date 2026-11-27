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

# Nom affiche par le selecteur de vehicules (champ displayName du manifeste).
static func display_name(id: String) -> String:
	return String(manifest(id).get("displayName", ""))

# Index du vehicule dans la liste du selecteur, ou -1.
static func index_in(vehicles: ItemList, id: String) -> int:
	var name := display_name(id)
	for index in vehicles.item_count:
		if vehicles.get_item_text(index) == name:
			return index
	return -1
