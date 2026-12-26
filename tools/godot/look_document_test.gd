extends SceneTree

# Controle de look_document.gd, sans affichage : godot --headless --script tools/godot/look_document_test.gd -- <materials_look.json>...
# Lecture et ecriture sans changement a l'octet, puis modification, ajout et retrait qui ne touchent que les lignes visees.

const Document := preload("look_document.gd")

var failures := 0

func expect(condition: bool, message: String) -> void:
	if not condition:
		failures += 1
		printerr("ECHEC ", message)

func changed_lines(before: String, after: String) -> int:
	var known := before.split("\n")
	return Array(after.split("\n")).filter(func(line): return not known.has(line)).size()

func _init() -> void:
	var small := "{\n  \"a\": 1.50,\n  \"list\": [\n    {\"x\": 1},\n    {\"x\": 2}\n  ],\n  \"o\": {\"p\": [1, 2.0], \"q\": true}\n}\n"
	var d := Document.parse(small)
	expect(d.text() == small, "texte inchange")
	d.write(["a"], 1.5)
	expect(d.text() == small, "valeur egale : ecriture d'origine gardee")
	d.write(["o", "p"], [1.0, 3.0])
	expect(d.text() == small.replace("[1, 2.0]", "[1, 3.0]"), "un seul nombre change")
	d.write(["o", "p"], [1.0, 2.0])
	d.write(["o", "r"], 0.25)
	expect(d.text().contains("\"q\": true, \"r\": 0.25}"), "cle ajoutee en fin d'objet")
	d.remove(["o", "r"])
	expect(changed_lines(small, d.text()) == 0, "cle ajoutee puis retiree")
	expect(d.append(["list"], {"x": 3}) == 2, "indice de l'entree ajoutee")
	expect(d.text().contains("    {\"x\": 2},\n    {\"x\": 3}\n  ]"), "entree ajoutee sur sa ligne")
	d.remove(["list", 0])
	expect(d.text().contains("\"list\": [\n    {\"x\": 2},\n    {\"x\": 3}\n  ]"), "premiere entree retiree")
	d.prepend(["list"], {"x": 0})
	expect(d.text().contains("\"list\": [\n    {\"x\": 0},\n    {\"x\": 2},"), "entree en tete")
	d.remove(["list", 0])
	d.remove(["list", 0])
	d.remove(["list", 0])
	expect(d.read(["list"]) == [] and JSON.parse_string(d.text()) != null, "liste videe")
	expect(Document.parse("{\"a\": }") == null, "texte illisible refuse")
	for path in OS.get_cmdline_user_args():
		var text := FileAccess.get_file_as_bytes(path).get_string_from_utf8()
		var file := Document.parse(text)
		expect(file != null and file.text() == text, "%s inchange" % path)
		file.write(["look", "render", "godot", "saturation"], 1.1)
		expect(changed_lines(text, file.text()) == 1, "%s : une ligne changee" % path)
		var index: int = file.append(["materials"], {"match": ["essai"], "tint": [1.0, 0.5, 1.0]})
		file.prepend(["families"], {"family": "pneus", "match": "^essai$"})
		var back: Dictionary = JSON.parse_string(file.text())
		expect(back["materials"][index]["tint"][1] == 0.5 and back["families"][0]["match"] == "^essai$", "%s : ajouts relus" % path)
		file.remove(["families", 0])
		file.remove(["materials", index])
		file.remove(["look", "render", "godot", "saturation"])
		if JSON.parse_string(text).has("materials"):
			expect(file.text() == text, "%s : retour au texte d'origine" % path)
	print("DOCUMENT OK" if failures == 0 else "DOCUMENT ECHEC %d" % failures)
	quit(mini(failures, 1))
