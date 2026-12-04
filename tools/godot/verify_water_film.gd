extends SceneTree

# Verifie le film d'eau sur carrosserie (WaterFilmStep.gdshader, ping-pong de deux SubViewport comme WaterFilm.cs) :
# shader compile et rendu, film non nul apres pluie, derive vers l'avant au freinage (centre en v plus petit), derive
# laterale en virage (centre en u vers la gauche pour une acceleration vers la droite), bornes [0, 1].
# Capture : artifacts/gouttes-carrosserie/film.png. Necessite un rendu GPU (console Godot, pas --headless).
# Limite : la classe WaterFilm (C#, interne) n'est pas accessible depuis GDScript ; le script reproduit son ping-pong
# a l'identique avec le meme shader.

const SHADER_PATH := "res://Vehicle/WaterFilmStep.gdshader"
const SIZE := 256
const DT := 1.0 / 60.0
const RAIN_GAIN := 0.25
const FLOW_GAIN := 0.6
const MERGE_GAIN := 0.15
const RAIN_FRAMES := 60
const BRAKE_FRAMES := 30
const TURN_FRAMES := 30
const BRAKE_ACCEL := Vector2(0.0, -1.0)
const TURN_ACCEL := Vector2(1.0, 0.0)
const MIN_DRIFT := 0.05

var _shader: Shader
var _viewports: Array[SubViewport] = []
var _materials: Array[ShaderMaterial] = []
var _write := 0
var _cleared := false

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	_shader = load(SHADER_PATH) as Shader
	if _shader == null or _shader.get_mode() != Shader.MODE_CANVAS_ITEM:
		fail("Shader absent, non compilable ou pas canvas_item : %s" % SHADER_PATH)
		return
	_create()

	# 1. Le shader se compile et produit une image lisible de la taille du film.
	_reset()
	var first := await _film_after_steps(Vector2.ZERO, 0.0, 1)
	if first.get_width() != SIZE or first.get_height() != SIZE:
		fail("Image du film de taille inattendue : %dx%d." % [first.get_width(), first.get_height()])
		return
	print("PASS  [water-film] 1. shader compile et rendu : film %dx%d lisible" % [SIZE, SIZE])

	# 2. Pluie : le film est non nul.
	_reset()
	var rain := _metrics(await _film_after_steps(Vector2.ZERO, 1.0, RAIN_FRAMES))
	if rain["mass"] < 100.0 or rain["peak"] < 0.05:
		fail("Film nul apres pluie : masse %.1f, pic %.3f." % [rain["mass"], rain["peak"]])
		return
	print("PASS  [water-film] 2. film non nul apres pluie : masse %.0f, pic %.3f" % [rain["mass"], rain["peak"]])

	# Freinage et virage partent d'une tache localisee : une pluie uniforme reste uniforme (repeat_disable ramene le bord),
	# son centre de masse ne bougerait pas.
	_reset()
	await _seed()
	var seeded := _metrics(await _film_after_steps(Vector2.ZERO, 0.0, 1))

	# 3. Freinage sans pluie : le centre de masse en v diminue (derive vers l'avant).
	var brake := _metrics(await _film_after_steps(BRAKE_ACCEL, 0.0, BRAKE_FRAMES))
	if brake["mass"] <= 0.0 or brake["v"] > seeded["v"] - MIN_DRIFT:
		fail("Pas de derive vers l'avant au freinage : v %.3f -> %.3f (masse %.1f)." % [seeded["v"], brake["v"], brake["mass"]])
		return
	print("PASS  [water-film] 3. derive vers l'avant au freinage : v %.3f -> %.3f" % [seeded["v"], brake["v"]])

	# 4. Virage vers la droite : le centre de masse en u se deplace vers la gauche.
	var turn_img := await _film_after_steps(TURN_ACCEL, 0.0, TURN_FRAMES)
	var turn := _metrics(turn_img)
	if turn["mass"] <= 0.0 or turn["u"] > brake["u"] - MIN_DRIFT:
		fail("Pas de derive laterale en virage : u %.3f -> %.3f (masse %.1f)." % [brake["u"], turn["u"], turn["mass"]])
		return
	print("PASS  [water-film] 4. derive laterale en virage : u %.3f -> %.3f" % [brake["u"], turn["u"]])

	# 5. Bornes : toutes les epaisseurs restent dans [0, 1].
	for m in [rain, seeded, brake, turn]:
		if m["lo"] < 0.0 or m["hi"] > 1.0:
			fail("Epaisseur hors de [0, 1] : [%.3f, %.3f]." % [m["lo"], m["hi"]])
			return
	print("PASS  [water-film] 5. epaisseurs dans [0, 1] : [%.3f, %.3f]" % [turn["lo"], turn["hi"]])

	if not _save_capture(turn_img):
		return
	quit(0)

func _create() -> void:
	for i in 2:
		var viewport := SubViewport.new()
		viewport.name = "WaterFilm%d" % i
		viewport.size = Vector2i(SIZE, SIZE)
		viewport.transparent_bg = true
		viewport.render_target_update_mode = SubViewport.UPDATE_ALWAYS
		viewport.render_target_clear_mode = SubViewport.CLEAR_MODE_NEVER
		viewport.disable_3d = true
		var material := ShaderMaterial.new()
		material.shader = _shader
		material.set_shader_parameter("rain_gain", RAIN_GAIN)
		material.set_shader_parameter("flow_gain", FLOW_GAIN)
		material.set_shader_parameter("merge_gain", MERGE_GAIN)
		var rect := ColorRect.new()
		rect.size = Vector2(SIZE, SIZE)
		rect.color = Color.WHITE
		rect.material = material
		viewport.add_child(rect)
		get_root().add_child(viewport)
		_viewports.append(viewport)
		_materials.append(material)

func _reset() -> void:
	_cleared = false
	for i in 2:
		_materials[i].set_shader_parameter("clear_film", true)
		_viewports[i].render_target_update_mode = SubViewport.UPDATE_ALWAYS

# Meme logique que WaterFilm.Step : lit l'autre viewport, ecrit dans celui-ci, puis inverse le role.
func _step(accel: Vector2, wet: float, prev: Texture2D = null) -> void:
	var read := 1 - _write
	var material := _materials[_write]
	material.set_shader_parameter("prev_film", prev if prev != null else _viewports[read].get_texture())
	material.set_shader_parameter("accel_mps2", accel)
	material.set_shader_parameter("dt", DT)
	material.set_shader_parameter("wet", clampf(wet, 0.0, 1.0))
	material.set_shader_parameter("clear_film", not _cleared)
	_viewports[_write].render_target_update_mode = SubViewport.UPDATE_ALWAYS
	_viewports[read].render_target_update_mode = SubViewport.UPDATE_DISABLED
	_cleared = true
	_write = read

# Tache de 0.5 au centre, film vide autour : point de depart localise, lu comme prev_film (sans effacement).
func _seed() -> void:
	var img := Image.create(SIZE, SIZE, false, Image.FORMAT_RGBA8)
	img.fill(Color(0.0, 0.0, 0.0, 1.0))
	var centre := Vector2(SIZE, SIZE) * 0.5
	for y in SIZE:
		for x in SIZE:
			if Vector2(x + 0.5, y + 0.5).distance_to(centre) < SIZE * 0.16:
				img.set_pixel(x, y, Color(0.5, 0.0, 0.0, 1.0))
	_cleared = true
	_step(Vector2.ZERO, 0.0, ImageTexture.create_from_image(img))
	await RenderingServer.frame_post_draw

# Un pas par image ; retourne l'image du film courant (dernier viewport ecrit) une fois rendu.
# Attendre le post-draw entre deux pas : le pas suivant lit le viewport que le pas precedent vient d'ecrire.
func _film_after_steps(accel: Vector2, wet: float, frames: int) -> Image:
	for i in frames:
		_step(accel, wet)
		await RenderingServer.frame_post_draw
	return _viewports[1 - _write].get_texture().get_image()

func _metrics(img: Image) -> Dictionary:
	var mass := 0.0
	var cu := 0.0
	var cv := 0.0
	var peak := 0.0
	var lo := 1.0
	var hi := 0.0
	for y in SIZE:
		for x in SIZE:
			var h := img.get_pixel(x, y).r
			mass += h
			cu += h * (x + 0.5) / SIZE
			cv += h * (y + 0.5) / SIZE
			peak = maxf(peak, h)
			lo = minf(lo, h)
			hi = maxf(hi, h)
	if mass > 0.0:
		cu /= mass
		cv /= mass
	return {"mass": mass, "u": cu, "v": cv, "peak": peak, "lo": lo, "hi": hi}

func _save_capture(img: Image) -> bool:
	var root_dir := ProjectSettings.globalize_path("res://").path_join("../../../artifacts/gouttes-carrosserie").simplify_path()
	var err := DirAccess.make_dir_recursive_absolute(root_dir)
	if err != OK:
		fail("Dossier de capture impossible : %s (erreur %d)." % [root_dir, err])
		return false
	var save_err := img.save_png(root_dir.path_join("film.png"))
	if save_err != OK:
		fail("Capture non enregistree : %s (erreur %d)." % [root_dir, save_err])
		return false
	print("INFO  capture : " + root_dir.path_join("film.png"))
	return true

func fail(message: String) -> void:
	push_error(message)
	print("FAIL  " + message)
	quit(1)
