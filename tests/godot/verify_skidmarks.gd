extends SceneTree

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	if DisplayServer.get_name() == "headless":
		fail("La vérification des traces exige un affichage pour la capture.")
		return
	var script = load("res://Track/SkidMarkVerifier.cs")
	if script == null:
		fail("Le banc de vérification des traces est introuvable.")
		return
	var fixture = script.new()
	root.add_child(fixture)
	await process_frame
	if fixture.QuadCount() != 75:
		fail("Nombre de quads incorrect : %s au lieu de 75." % fixture.QuadCount())
		return
	await RenderingServer.frame_post_draw
	var output := ProjectSettings.globalize_path("res://../../../artifacts/gomme-piste")
	DirAccess.make_dir_recursive_absolute(output)
	if root.get_texture().get_image().save_png(output.path_join("skidmarks.png")) != OK:
		fail("Impossible d'enregistrer la capture des traces.")
		return
	var upload_error: String = fixture.call("CheckIncrementalUpload")
	if upload_error != "":
		fail("Mises à jour partielles des traces : %s" % upload_error)
		return
	print("PASS  Traces : 75 quads, mises à jour partielles identiques à l'envoi complet et sans allocation ; capture dans %s" % output)
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
