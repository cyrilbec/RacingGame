extends SceneTree

const STATES := ["sec", "i30", "i100"]
const VIEWS := ["virage", "ligne-droite", "flaque"]

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	if DisplayServer.get_name() == "headless":
		fail("La vérification de la piste mouillée exige un affichage pour les captures.")
		return
	var fixture_script = load("res://Track/WetTrackVerifier.cs")
	if fixture_script == null:
		fail("Le banc de piste mouillée est introuvable.")
		return
	var fixture = fixture_script.new()
	root.add_child(fixture)
	await process_frame
	var output := ProjectSettings.globalize_path("res://../../../artifacts/pluie")
	DirAccess.make_dir_recursive_absolute(output)
	for state in 3:
		fixture.SetState(state)
		var deadline := Time.get_ticks_msec() + 120000
		while not fixture.OverlayReady() and Time.get_ticks_msec() < deadline:
			await process_frame
		if not fixture.OverlayReady():
			fail("Surcouche d'eau absente (état %s)." % STATES[state])
			return
		if state > 0 and (fixture.OverlayTriangles() <= 0 or fixture.DeepestMillimeters() <= 0.0):
			fail("Aucune eau ni triangle (état %s) : %s mm." % [STATES[state], fixture.DeepestMillimeters()])
			return
		for view in 3:
			fixture.SetView(view)
			for i in 3:
				await process_frame
			await RenderingServer.frame_post_draw
			var path: String = output.path_join("%s-%s.png" % [STATES[state], VIEWS[view]])
			if root.get_texture().get_image().save_png(path) != OK:
				fail("Impossible d'enregistrer " + path)
				return
		print("INFO  %s : flaque la plus profonde %.2f mm à %.0f m (décalage %.1f m)" % [STATES[state], fixture.DeepestMillimeters(), fixture.DeepestStation(), fixture.DeepestOffset()])
	print("PASS  Piste mouillée : trois états, captures dans %s" % output)
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
