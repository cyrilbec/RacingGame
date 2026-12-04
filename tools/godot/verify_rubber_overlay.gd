extends SceneTree

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	if DisplayServer.get_name() == "headless":
		fail("La vérification de gomme exige un affichage pour les captures.")
		return
	var fixture_script = load("res://Track/RubberOverlayVerifier.cs")
	if fixture_script == null:
		fail("Le banc de vérification de gomme est introuvable.")
		return
	var fixture = fixture_script.new()
	root.add_child(fixture)
	var deadline := Time.get_ticks_msec() + 120000
	while not fixture.OverlayVisible() and Time.get_ticks_msec() < deadline:
		await process_frame
	if not fixture.OverlayVisible() or not fixture.DebrisChannelPresent() or fixture.ExpectedTriangles() <= 0 or fixture.OverlayTriangles() != fixture.ExpectedTriangles():
		fail("Gomme incorrecte : triangles %s / %s, surcouche visible %s, canal de débris %s." % [fixture.OverlayTriangles(),
			fixture.ExpectedTriangles(), fixture.OverlayVisible(), fixture.DebrisChannelPresent()])
		return
	var output := ProjectSettings.globalize_path("res://../../../artifacts/gomme-piste")
	DirAccess.make_dir_recursive_absolute(output)
	for view in 2:
		fixture.SetView(view)
		await process_frame
		await RenderingServer.frame_post_draw
		var path: String = output.path_join("virage.png" if view == 0 else "vibreur.png")
		if root.get_texture().get_image().save_png(path) != OK:
			fail("Impossible d'enregistrer " + path)
			return
	print("PASS  Gomme : %s triangles ; captures dans %s" % [fixture.OverlayTriangles(), output])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
