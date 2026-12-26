extends SceneTree

# Atelier image : regle l'apparence d'un circuit (content/stages/<id>/materials_look.json) dans le vrai rendu du jeu, valeurs appliquees en direct.
# Lance par look-workshop.ps1 : -- --stage <id> --work <dossier> [--quality <q>] [--state sec|mouille] [--check <dossier>]
# Changer de circuit, d'etat de piste ou recharger : le fichier <work>/suite.json est ecrit et le lanceur rouvre l'atelier.
# --check : controle automatique (effet et retour de chaque reglage, selection a la souris, captures), sans rien enregistrer.
# --values <fichier> : ecrit les valeurs du rendu apres un chargement normal, puis quitte ; avec --content-root <copie de content>, celles d'un autre aspect.

const Verify := preload("verify_vehicle.gd")
const Document := preload("look_document.gd")
const Settings := preload("look_settings.gd")
const VEHICLE := "2024_porsche_992_gt3_r"
const PANEL_WIDTH := 480
const UNDO_PAUSE_MS := 900
const DIM := Color(0.62, 0.65, 0.7)

var game: Node
var controls: Node
var camera: Camera3D
var stage := ""
var quality := "Haut"
var state := "sec"
var work := ""
var ready_to_edit := false

var document: RefCounted    # texte en cours
var opened: RefCounted      # texte a l'ouverture, valeur des boutons de retour
var opened_text := ""
var disk_text := ""         # dernier texte lu ou ecrit sur le disque
var loaded_structure := ""  # reglages lus au chargement du circuit
var undo: Array[String] = []
var redo: Array[String] = []
var last_tag := ""
var last_change := 0
var pending := false
var comparing := false

var layer: CanvasLayer
var tabs: TabContainer
var pages := {}
var rows: Array[Dictionary] = []
var closed_sections := {}
var status: Label
var info: Label
var save_button: Button
var undo_button: Button
var redo_button: Button
var reload_button: Button
var loading := false        # valeurs posees par le code

var materials: Array = []
var selected := ""
var hits: Array = []
var hit_at := Vector2.ZERO
var highlight_until := 0
var search: LineEdit
var list: ItemList

var looking := false
var speed := 12.0
var station_slider: HSlider
var hour: HSlider
var month: HSlider
var hour_label: Label
var sky_forced: CheckBox
var clouds: HSlider
var rain: HSlider
var weather_forced: CheckBox
var photo_view: TextureRect
var photo: Image
var photo_name := ""
var measure_label: Label
var gpu_total := 0.0
var gpu_count := 0

func _initialize() -> void:
	call_deferred("run")

func arg(name: String, fallback: String) -> String:
	var raw := OS.get_cmdline_user_args()
	var at := raw.find(name)
	return raw[at + 1] if at >= 0 and at + 1 < raw.size() else fallback

func repository() -> String:
	return ProjectSettings.globalize_path("res://../../../").simplify_path()

# Contenu regle : celui du depot, ou la copie d'essai que lit aussi l'hote.
func content() -> String:
	return arg("--content-root", repository().path_join("content"))

func look_path() -> String:
	return content().path_join("stages/%s/materials_look.json" % stage)

func read_text(path: String) -> String:
	return FileAccess.get_file_as_bytes(path).get_string_from_utf8()

func write_text(path: String, text: String) -> bool:
	var file := FileAccess.open(path, FileAccess.WRITE)
	if file == null:
		return false
	file.store_buffer(text.to_utf8_buffer())
	var ok := file.get_error() == OK
	file.close()
	return ok

func read_json(path: String) -> Dictionary:
	if not FileAccess.file_exists(path):
		return {}
	var value: Variant = JSON.parse_string(read_text(path))
	return value if value is Dictionary else {}

func fail(message: String) -> void:
	push_error(message)
	quit(1)

func frames(count: int) -> void:
	for i in count:
		await process_frame

# ---------- ouverture ----------

func run() -> void:
	stage = arg("--stage", "sebring")
	quality = arg("--quality", "Haut")
	state = arg("--state", "sec")
	work = arg("--work", repository().path_join("captures/atelier-image"))
	DirAccess.make_dir_recursive_absolute(work)
	if DisplayServer.get_name() == "headless" or not FileAccess.file_exists(look_path()):
		fail("Circuit ou affichage absent : %s" % stage)
		return
	root.title = "Atelier image"
	disk_text = read_text(look_path())
	opened_text = disk_text
	opened = Document.parse(disk_text)
	document = Document.parse(disk_text)
	if document == null:
		fail("Fichier illisible : %s" % look_path())
		return
	loaded_structure = structure(disk_text)

	var options := {"session.vehicle": VEHICLE, "session.stage": stage}
	if state == "mouille":
		options.merge({"weather.preset": "Constant", "weather.intensity": 30, "weather.water": "4"})
	else:
		options.merge({"weather.preset": "Dry", "session.rubber": "race"})
	var error := Verify.start(root, options)
	if error != "":
		fail(error)
		return
	await frames(60)
	game = current_scene
	var chase := game.get_node_or_null("ChaseCamera") as Camera3D if game != null else null
	if chase == null:
		fail("Le circuit ne démarre pas.")
		return
	controls = root.get_node_or_null("ControlsHost")
	if controls != null:
		controls.set_process_input(false)
	hide_interface(game)
	camera = Camera3D.new()
	camera.fov = chase.fov
	camera.near = chase.near
	camera.far = chase.far
	camera.compositor = game.call("PostCompositorForVerification")
	game.add_child(camera)
	camera.make_current()
	go_to(view_list()[0])
	materials = game.call("StageMaterialsForVerification")
	RenderingServer.viewport_set_measure_render_time(root.get_viewport_rid(), true)
	if arg("--values", "") != "":
		write_text(arg("--values", ""), JSON.stringify(game.call("StageLookStateForVerification"), "\n", true))
		quit(0)
		return
	build_interface()
	var check := arg("--check", "")
	if check != "":
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_WINDOWED)
		DisplayServer.window_set_size(Vector2i(1600, 900))
	else:
		DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_MAXIMIZED)
		restore()
		root.close_requested.connect(remember) # avant que l'arret libere la camera
	ready_to_edit = true
	rebuild()
	if check != "":
		await run_check(check)
	else:
		print("ATELIER OK ", stage)

# Le jeu rend son HUD visible a chaque image : ses calques sont envoyes hors de l'ecran. Les calques negatifs (vignettage, grain) font partie de l'image.
func hide_interface(node: Node) -> void:
	for child in node.get_children():
		if child is CanvasLayer:
			if child.layer >= 0:
				child.offset = Vector2(100000, 0)
		elif child is Control:
			child.set("visible", false)
		else:
			hide_interface(child)

func view_list() -> Array:
	var path := repository().path_join("tools/godot/capture_track_views.json")
	var views: Array = read_json(path).get(stage, [])
	views = views.filter(func(view): return not view.has("speed"))
	if views.is_empty():
		views = [{"name": "depart", "station": "StartStation", "offset": 0, "height": 1.1, "lookAhead": 40, "pitchDeg": 0}]
	return views

func go_to(view: Dictionary) -> void:
	var station: Variant = view["station"]
	var bounds: Vector2 = game.call("StageRangeForVerification")
	var meters: float = bounds.y if station is String else float(station)
	var pose: Transform3D = game.call("RoadViewForVerification", meters, float(view["offset"]), float(view["height"]), float(view["lookAhead"]), float(view["pitchDeg"]))
	if view.has("yawDeg"):
		pose.basis = Basis(Vector3.UP, deg_to_rad(float(view["yawDeg"]))) * pose.basis
	camera.global_transform = pose

# ---------- brouillon, etat et suite ----------

func draft_path() -> String:
	return work.path_join("brouillon-%s.json" % stage)

func restore() -> void:
	var memory := read_json(work.path_join("atelier.json"))
	if memory.get("stage", "") == stage and memory.has("camera"):
		var c: Array = memory["camera"]
		camera.global_transform = Transform3D(Basis(Quaternion(c[3], c[4], c[5], c[6]).normalized()), Vector3(c[0], c[1], c[2]))
	loading = true
	hour.value = memory.get("hour", hour.value)
	month.value = memory.get("month", month.value)
	clouds.value = memory.get("clouds", clouds.value)
	rain.value = memory.get("rain", rain.value)
	speed = memory.get("speed", speed)
	sky_forced.button_pressed = memory.get("sky", false)
	weather_forced.button_pressed = memory.get("weather", false)
	loading = false
	apply_sky()
	apply_weather()
	var draft := read_json(draft_path())
	if draft.is_empty():
		return
	if draft.get("base", "") != disk_text:
		DirAccess.rename_absolute(draft_path(), draft_path() + ".perime")
		say("Le fichier du circuit a changé depuis le dernier brouillon : brouillon mis de côté (%s.perime)." % draft_path().get_file(), true)
		return
	var text := str(draft.get("text", ""))
	var parsed := Document.parse(text)
	if parsed != null:
		undo.append(document.text())
		document = parsed
		pending = true
		say("Réglages non enregistrés de la dernière fois repris.")

func remember() -> void:
	var o := camera.global_position
	var q := camera.global_basis.get_rotation_quaternion()
	write_text(work.path_join("atelier.json"), JSON.stringify({"stage": stage, "quality": quality, "state": state,
		"camera": [o.x, o.y, o.z, q.x, q.y, q.z, q.w], "hour": hour.value, "month": month.value, "clouds": clouds.value, "rain": rain.value,
		"sky": sky_forced.button_pressed, "weather": weather_forced.button_pressed, "speed": speed}))
	if modified():
		write_text(draft_path(), JSON.stringify({"base": disk_text, "text": document.text()}))
	elif FileAccess.file_exists(draft_path()):
		DirAccess.remove_absolute(draft_path())

func reopen(next_stage: String, next_state: String) -> void:
	remember()
	write_text(work.path_join("suite.json"), JSON.stringify({"stage": next_stage, "quality": quality, "state": next_state}))
	say("Chargement de %s…" % next_stage)
	await frames(2)
	quit(0)

func modified() -> bool:
	return document.text() != disk_text

# Reglages que le jeu lit seulement au chargement du circuit.
func structure(text: String) -> String:
	var value: Dictionary = JSON.parse_string(text)
	var kept := {}
	for key in ["families", "road", "soil", "hiddenNodes", "water", "nodes"]:
		kept[key] = value.get(key)
	kept["style"] = value.get("ground", {}).get("style")
	kept["haut"] = value.get("vegetation", {}).get("haut")
	kept["atlas"] = value.get("look", {}).get("shadowAtlasHaut")
	kept["passages"] = value.get("underpasses", []).map(func(u): return float(u.get("ambient", 0.0)) > 0.0) # une sonde par passage eclaire
	var entries := []
	for entry in value.get("materials", []):
		var fixed := {}
		for key in ["alphaMode", "alphaCutoff", "doubleSided", "shadows", "anisotropic"]:
			if entry.has(key):
				fixed[key] = entry[key]
		if not fixed.is_empty():
			entries.append([entry["match"], fixed])
	kept["materials"] = entries
	return JSON.stringify(kept)

# ---------- modifications ----------

func change(tag: String, action: Callable) -> void:
	var before: String = document.text()
	action.call()
	if document.text() == before:
		return
	if JSON.stringify(document.read([])) == JSON.stringify(opened.read([])):
		document = Document.parse(opened_text)
	var now := Time.get_ticks_msec()
	if tag != last_tag or now - last_change > UNDO_PAUSE_MS:
		undo.append(before)
		if undo.size() > 200:
			undo.pop_front()
	redo.clear()
	last_tag = tag
	last_change = now
	pending = true

func travel(from: Array[String], to: Array[String]) -> void:
	if from.is_empty():
		return
	to.append(document.text())
	document = Document.parse(from.pop_back())
	last_tag = ""
	pending = true
	rebuild()

func apply(text: String) -> String:
	var error: String = game.call("PreviewLookForVerification", text)
	if error != "":
		say(error, true)
	return error

func save() -> bool:
	if read_text(look_path()) != disk_text:
		var aside := work.path_join("%s-non-enregistre.json" % stage)
		write_text(aside, document.text())
		say("Le fichier a été modifié ailleurs : rien n'est écrasé. Vos réglages sont dans %s." % aside, true)
		return false
	var text: String = document.text()
	if apply(text) != "":
		return false
	if not write_text(look_path(), text) or read_text(look_path()) != text:
		say("Écriture impossible : %s" % look_path(), true)
		return false
	disk_text = text
	say("Enregistré dans content/stages/%s/materials_look.json" % stage)
	refresh_buttons()
	return true

func say(message: String, error := false) -> void:
	if status == null:
		return
	status.text = message
	status.modulate = Color(1.0, 0.55, 0.5) if error else Color.WHITE
	if error:
		push_warning(message)

func refresh_buttons() -> void:
	save_button.disabled = not modified()
	undo_button.disabled = undo.is_empty()
	redo_button.disabled = redo.is_empty()
	reload_button.visible = structure(document.text()) != loaded_structure

# ---------- boucle ----------

func _process(delta: float) -> bool:
	if not ready_to_edit:
		return false
	if pending and not comparing:
		pending = false
		apply(document.text())
		refresh_buttons()
	if highlight_until > 0 and Time.get_ticks_msec() > highlight_until:
		highlight_until = 0
		game.call("HighlightStageForVerification", "")
	fly(delta)
	gpu_total += RenderingServer.viewport_get_measured_render_time_gpu(root.get_viewport_rid())
	gpu_count += 1
	if gpu_count >= 30:
		info.text = "GPU %.1f ms · %d i/s · vol %.0f m/s" % [gpu_total / gpu_count, Engine.get_frames_per_second(), speed]
		gpu_total = 0.0
		gpu_count = 0
	return false

func fly(delta: float) -> void:
	if not looking:
		return
	if not Input.is_mouse_button_pressed(MOUSE_BUTTON_RIGHT):
		looking = false
		return
	var move := Vector3.ZERO
	# Touches physiques : ZQSD sur un clavier francais, WASD ailleurs.
	move.z = float(Input.is_physical_key_pressed(KEY_S)) - float(Input.is_physical_key_pressed(KEY_W))
	move.x = float(Input.is_physical_key_pressed(KEY_D)) - float(Input.is_physical_key_pressed(KEY_A))
	move.y = float(Input.is_physical_key_pressed(KEY_E)) - float(Input.is_physical_key_pressed(KEY_Q))
	var fast := 4.0 if Input.is_physical_key_pressed(KEY_SHIFT) else 1.0
	camera.global_position += (camera.global_basis * Vector3(move.x, 0.0, move.z) + Vector3.UP * move.y) * speed * fast * delta

func scene_input(event: InputEvent) -> void:
	if event is InputEventMouseButton:
		match event.button_index:
			MOUSE_BUTTON_RIGHT:
				looking = event.pressed
				if event.pressed:
					layer.get_viewport().gui_release_focus()
			MOUSE_BUTTON_LEFT:
				if event.pressed:
					pick(event.position)
			MOUSE_BUTTON_WHEEL_UP:
				speed = minf(speed * 1.2, 300.0)
			MOUSE_BUTTON_WHEEL_DOWN:
				speed = maxf(speed / 1.2, 0.5)
	elif event is InputEventMouseMotion and looking:
		var angles := camera.global_basis.get_euler()
		angles.y -= event.relative.x * 0.003
		angles.x = clampf(angles.x - event.relative.y * 0.003, -1.5, 1.5)
		angles.z = 0.0
		camera.global_basis = Basis.from_euler(angles)

func pick(at: Vector2) -> void:
	if at.distance_to(hit_at) < 4.0 and not hits.is_empty():
		var index := 0
		for i in hits.size():
			if hits[i]["name"] == selected:
				index = i + 1
		choose(hits[index % hits.size()]["name"])
		return
	hit_at = at
	hits = game.call("PickStageForVerification", camera.project_ray_origin(at), camera.project_ray_normal(at))
	if hits.is_empty():
		say("Aucune surface du décor à cet endroit (ciel, arbre ou voiture).")
		return
	choose(hits[0]["name"])

func choose(name: String) -> void:
	selected = name
	game.call("HighlightStageForVerification", name)
	highlight_until = Time.get_ticks_msec() + 700
	tabs.current_tab = pages.keys().find("Surface")
	fill("Surface")

# ---------- interface ----------

func button(parent: Node, text: String, action: Callable, tip := "") -> Button:
	var b := Button.new()
	b.text = text
	b.tooltip_text = tip
	b.focus_mode = Control.FOCUS_NONE
	b.pressed.connect(action)
	parent.add_child(b)
	return b

func label(parent: Node, text: String, color := Color.WHITE) -> Label:
	var l := Label.new()
	l.text = text
	l.modulate = color
	parent.add_child(l)
	return l

func choice(parent: Node, names: Array, current: String, action: Callable) -> OptionButton:
	var o := OptionButton.new()
	o.focus_mode = Control.FOCUS_NONE
	for name in names:
		o.add_item(name)
	o.select(names.find(current))
	o.item_selected.connect(func(i): action.call(i))
	parent.add_child(o)
	return o

func slider(parent: Node, low: float, high: float, step: float, value: float, width: int, action: Callable) -> HSlider:
	var s := HSlider.new()
	s.min_value = low
	s.max_value = high
	s.step = step
	s.value = value
	s.custom_minimum_size.x = width
	s.size_flags_vertical = Control.SIZE_SHRINK_CENTER
	s.focus_mode = Control.FOCUS_NONE
	s.scrollable = false # la molette fait defiler le panneau
	s.value_changed.connect(func(v): if not loading: action.call(v))
	parent.add_child(s)
	return s

func tick(parent: Node, text: String, action: Callable) -> CheckBox:
	var c := CheckBox.new()
	c.text = text
	c.focus_mode = Control.FOCUS_NONE
	c.toggled.connect(func(_on): if not loading: action.call())
	parent.add_child(c)
	return c

func build_interface() -> void:
	layer = CanvasLayer.new()
	layer.layer = 100
	root.add_child(layer)
	var theme := Theme.new()
	theme.default_font_size = 14
	var back := StyleBoxFlat.new()
	back.bg_color = Color(0.17, 0.18, 0.21)
	back.set_content_margin_all(6)
	theme.set_stylebox("panel", "PanelContainer", back)
	var frame := Control.new()
	frame.theme = theme
	frame.set_anchors_preset(Control.PRESET_FULL_RECT)
	frame.gui_input.connect(scene_input)
	layer.add_child(frame)

	var top := PanelContainer.new()
	top.set_anchors_preset(Control.PRESET_TOP_WIDE)
	top.offset_right = -PANEL_WIDTH
	frame.add_child(top)
	var lines := VBoxContainer.new()
	top.add_child(lines)
	var line := HFlowContainer.new()
	lines.add_child(line)
	var stages := Array(DirAccess.get_directories_at(content().path_join("stages"))).filter(
		func(id): return FileAccess.file_exists(content().path_join("stages/%s/materials_look.json" % id)))
	label(line, "Circuit")
	choice(line, stages, stage, func(i): if stages[i] != stage: reopen(stages[i], state))
	choice(line, ["Piste sèche", "Piste mouillée"], "Piste mouillée" if state == "mouille" else "Piste sèche",
		func(i): reopen(stage, "mouille" if i == 1 else "sec"))
	label(line, "Qualité")
	var qualities := ["Bas", "Moyen", "Haut", "Ultra"]
	# Le jeu choisit ses shaders selon la qualite au chargement (--quality) : en changer recharge le circuit.
	choice(line, qualities, quality, func(i):
		quality = qualities[i]
		reopen(stage, state))
	var views := view_list()
	label(line, "Vue")
	choice(line, views.map(func(v): return v["name"]), views[0]["name"], func(i): go_to(views[i]))
	label(line, "Tour")
	station_slider = slider(line, 0.0, 0.999, 0.001, 0.0, 200, func(v):
		go_to({"station": v, "offset": 0, "height": 1.3, "lookAhead": 40, "pitchDeg": 0}))
	line = HFlowContainer.new()
	lines.add_child(line)
	sky_forced = tick(line, "Heure", apply_sky)
	hour = slider(line, 0, 1439, 5, 900, 150, func(_v): force(sky_forced, apply_sky))
	hour_label = label(line, "")
	month = slider(line, 1, 12, 1, 6, 80, func(_v): force(sky_forced, apply_sky))
	month.tooltip_text = "Mois"
	weather_forced = tick(line, "Nuages", apply_weather)
	clouds = slider(line, 0, 1, 0.02, 0.2, 100, func(_v): force(weather_forced, apply_weather))
	label(line, "Pluie")
	rain = slider(line, 0, 1, 0.02, 0.0, 100, func(_v): force(weather_forced, apply_weather))

	var panel := PanelContainer.new()
	panel.set_anchors_preset(Control.PRESET_RIGHT_WIDE)
	panel.offset_left = -PANEL_WIDTH
	frame.add_child(panel)
	var column := VBoxContainer.new()
	panel.add_child(column)
	line = HFlowContainer.new()
	column.add_child(line)
	save_button = button(line, "Enregistrer", save, "Écrit materials_look.json du circuit (Ctrl+S)")
	undo_button = button(line, "Annuler", func(): travel(undo, redo), "Ctrl+Z")
	redo_button = button(line, "Rétablir", func(): travel(redo, undo), "Ctrl+Y")
	var before := button(line, "Avant (maintenir)", func(): pass, "Montre l'aspect à l'ouverture tant que le bouton est tenu")
	before.button_down.connect(func(): comparing = true; apply(opened_text))
	before.button_up.connect(func(): comparing = false; pending = true)
	button(line, "Tout remettre", func():
		change("tout", func(): document = Document.parse(opened_text))
		rebuild(), "Revient à l'aspect de l'ouverture ; Annuler le défait")
	reload_button = button(line, "Enregistrer et recharger", func(): if save(): reopen(stage, state),
		"Un réglage marqué ↻ est lu au chargement du circuit")
	reload_button.modulate = Color(1.0, 0.8, 0.4)
	tabs = TabContainer.new()
	tabs.size_flags_vertical = Control.SIZE_EXPAND_FILL
	column.add_child(tabs)
	for name in ["Image", "Surface", "Calques", "Nature", "Lumières", "Photo"]:
		var scroll := ScrollContainer.new()
		scroll.name = name
		scroll.horizontal_scroll_mode = ScrollContainer.SCROLL_MODE_DISABLED
		tabs.add_child(scroll)
		var page := VBoxContainer.new()
		page.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		scroll.add_child(page)
		pages[name] = page
	status = label(column, "Clic : choisir une surface · clic droit + ZQSD : voler (A/E : bas/haut, molette : vitesse) · Tab : masquer")
	status.autowrap_mode = TextServer.AUTOWRAP_WORD_SMART
	status.custom_minimum_size.x = PANEL_WIDTH - 20
	info = label(column, "", DIM)

	photo_view = TextureRect.new()
	photo_view.mouse_filter = Control.MOUSE_FILTER_IGNORE
	photo_view.expand_mode = TextureRect.EXPAND_IGNORE_SIZE
	photo_view.stretch_mode = TextureRect.STRETCH_KEEP_ASPECT_CENTERED
	photo_view.visible = false
	frame.add_child(photo_view)
	place_photo(0.4)
	build_photo_page()
	apply_sky_label()
	var keys := KeyCatcher.new()
	keys.workshop = self
	root.add_child(keys)

# Raccourcis clavier, lus avant l'interface.
class KeyCatcher extends Node:
	var workshop: SceneTree
	func _input(event: InputEvent) -> void:
		if not (event is InputEventKey and event.pressed and not event.echo):
			return
		if event.keycode == KEY_TAB:
			workshop.layer.visible = not workshop.layer.visible
		elif event.is_command_or_control_pressed() and event.keycode == KEY_S:
			workshop.save()
		elif event.is_command_or_control_pressed() and event.keycode == KEY_Z:
			workshop.travel(workshop.undo, workshop.redo)
		elif event.is_command_or_control_pressed() and event.keycode == KEY_Y:
			workshop.travel(workshop.redo, workshop.undo)
		else:
			return
		get_viewport().set_input_as_handled()

func force(box: CheckBox, action: Callable) -> void:
	box.set_pressed_no_signal(true)
	action.call()

func apply_sky_label() -> void:
	hour_label.text = "%02d:%02d" % [int(hour.value) / 60, int(hour.value) % 60]

func apply_sky() -> void:
	apply_sky_label()
	var date := "2026-%02d-15" % int(month.value) if sky_forced.button_pressed else ""
	if not game.call("PreviewSkyForVerification", date, hour.value):
		say("Ce circuit n'a pas de position géographique : heure fixe.", true)

func apply_weather() -> void:
	game.call("PreviewWeatherForVerification", clouds.value if weather_forced.button_pressed else -1.0, rain.value)

# ---------- pages ----------

func rebuild() -> void:
	for name in ["Image", "Surface", "Calques", "Nature", "Lumières"]:
		fill(name)
	refresh_buttons()

func fill(name: String) -> void:
	var page: VBoxContainer = pages[name]
	for child in page.get_children():
		page.remove_child(child)
		child.queue_free()
	rows = rows.filter(func(row): return row["page"] != name)
	match name:
		"Image":
			groups(page, name, Settings.image())
		"Nature":
			groups(page, name, Settings.nature())
			entries(page, name, ["nodes"], Settings.flags(), func(e): return "Drapeaux" if e["kind"] == "WindSway" else "")
			entries(page, name, ["emitters"], Settings.jet(), func(_e): return "Jet d'eau")
		"Lumières":
			entries(page, name, ["lights"], Settings.light(), func(_e): return "Lampe")
			entries(page, name, ["underpasses"], Settings.underpass(), func(e): return "Passage à %.0f m" % float(e["station"]))
			if not document.has(["lights"]) and not document.has(["underpasses"]):
				label(page, "Ce circuit n'a ni lampe ni passage couvert.", DIM)
		"Calques":
			for i in (document.read(["layers"], []) as Array).size():
				layer_section(page, name, i, "")
			entries(page, name, ["materials"], Settings.material(), func(e): return "Matière : " + short(names_of(e)))
			for material in document.read(["multilayer"], {}):
				settings(section(page, name, "Couches de " + material), name, Settings.multilayer(), fixed(["multilayer", material]))
		"Surface":
			surface_page(page)

func groups(page: Node, name: String, all: Array) -> void:
	for group in all:
		settings(section(page, name, group[0]), name, group[2], fixed(group[1]))

func entries(page: Node, name: String, path: Array, all: Array, title: Callable) -> void:
	var values: Array = document.read(path, [])
	for i in values.size():
		var text: String = title.call(values[i])
		if text != "":
			settings(section(page, name, "%s (%d/%d)" % [text, i + 1, values.size()] if values.size() > 1 else text), name, all, fixed(path + [i]))

func section(page: Node, name: String, title: String) -> VBoxContainer:
	var head := Button.new()
	head.flat = true
	head.alignment = HORIZONTAL_ALIGNMENT_LEFT
	head.focus_mode = Control.FOCUS_NONE
	head.clip_text = true
	head.tooltip_text = title
	page.add_child(head)
	var body := VBoxContainer.new()
	page.add_child(body)
	var key := name + "/" + title
	var show := func():
		body.visible = not closed_sections.get(key, false)
		head.text = ("▾ " if body.visible else "▸ ") + title
	head.pressed.connect(func(): closed_sections[key] = not closed_sections.get(key, false); show.call())
	show.call()
	return body

# Entree a modifier : appelee avec true pour la creer au besoin ; rend son chemin, ou null si elle n'existe pas encore.
func fixed(path: Array) -> Callable:
	return func(_create: bool) -> Variant: return path

func settings(parent: Node, name: String, all: Array, target: Callable) -> void:
	for setting in all:
		if setting["kind"] == "vector":
			for i in setting["labels"].size():
				row(parent, name, setting, target, i)
		else:
			row(parent, name, setting, target, -1)

func current_value(source: RefCounted, setting: Dictionary, target: Callable) -> Variant:
	var base: Variant = target.call(false)
	return setting["value"] if base == null else source.read((base as Array) + setting["key"], setting["value"])

func write_value(setting: Dictionary, target: Callable, index: int, value: Variant) -> void:
	var written: Variant = value
	if index >= 0:
		var whole_value: Variant = current_value(document, setting, target)
		var parts: Array = (whole_value as Array).duplicate() if whole_value is Array else setting["labels"].map(func(_l): return float(setting["min"]))
		parts[index] = value
		written = parts
	change(str(setting["key"]) + str(target.call(false)) + str(index), func(): document.write((target.call(true) as Array) + setting["key"], written))

func restore_value(setting: Dictionary, target: Callable) -> void:
	var base: Variant = target.call(false)
	if base == null:
		return
	var path: Array = (base as Array) + setting["key"]
	change("retour" + str(path), func():
		if opened.has(path):
			document.write(path, opened.read(path))
		else:
			document.remove(path))

func row(parent: Node, name: String, setting: Dictionary, target: Callable, index: int) -> void:
	var line := HBoxContainer.new()
	parent.add_child(line)
	var text: String = setting["label"] + (" · " + setting["labels"][index] if index >= 0 else "") + (" ↻" if setting.get("reload", false) else "")
	var title := label(line, text)
	title.custom_minimum_size.x = 190
	title.clip_text = true
	title.mouse_filter = Control.MOUSE_FILTER_PASS
	var tip: String = setting.get("tip", "")
	if setting.get("reload", false):
		tip = (tip + "\n" if tip != "" else "") + "↻ : visible après « Enregistrer et recharger »"
	title.tooltip_text = tip
	var editor := {}
	match setting["kind"]:
		"enum", "bool":
			var options: Array = setting["options"] if setting["kind"] == "enum" else ["Oui", "Non"]
			var box := OptionButton.new()
			box.focus_mode = Control.FOCUS_NONE
			box.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			box.add_item("(d'origine)")
			for option in options:
				box.add_item(option)
			box.set_item_disabled(0, true)
			line.add_child(box)
			box.item_selected.connect(func(i):
				write_value(setting, target, -1, options[i - 1] if setting["kind"] == "enum" else i == 1)
				editor["show"].call())
			editor["show"] = func():
				var value: Variant = current_value(document, setting, target)
				box.select(0 if value == null else options.find(value) + 1 if setting["kind"] == "enum" else 1 if value else 2)
				title.modulate = Color.WHITE if written_in(setting, target) else DIM
		_:
			var bar := slider(line, setting["min"], setting["max"], setting["step"], setting["min"], 90, func(_v): pass)
			bar.size_flags_horizontal = Control.SIZE_EXPAND_FILL
			bar.allow_greater = true
			bar.allow_lesser = true
			var spin := SpinBox.new()
			spin.min_value = setting["min"]
			spin.max_value = setting["max"]
			spin.step = setting["step"]
			spin.allow_greater = true
			spin.allow_lesser = true
			spin.custom_minimum_size.x = 88
			line.add_child(spin)
			var edit := func(value: float):
				if loading:
					return
				var typed: Variant = int(value) if setting["kind"] == "int" else value
				write_value(setting, target, index, typed)
				editor["show"].call()
			bar.value_changed.connect(edit)
			spin.value_changed.connect(edit)
			editor["show"] = func():
				var value: Variant = current_value(document, setting, target)
				if value is Array:
					value = value[index]
				loading = true
				if value == null:
					bar.value = (setting["min"] + setting["max"]) * 0.5
					spin.value = bar.value
				else:
					bar.value = value
					spin.value = value
				loading = false
				bar.modulate.a = 0.35 if value == null else 1.0
				spin.modulate.a = 0.35 if value == null else 1.0
				title.modulate = Color.WHITE if written_in(setting, target) else DIM
	button(line, "↺", func():
		restore_value(setting, target)
		editor["show"].call(), "Valeur à l'ouverture de l'atelier")
	editor["show"].call()
	rows.append({"page": name, "setting": setting, "target": target, "index": index, "show": editor["show"]})

func written_in(setting: Dictionary, target: Callable) -> bool:
	var base: Variant = target.call(false)
	return base != null and document.has((base as Array) + setting["key"])

# ---------- surface choisie ----------

func matches(entry: Dictionary, material: String) -> bool:
	var match_value: Variant = entry.get("match", [])
	if match_value is Array:
		return match_value.has(material)
	var regex := RegEx.create_from_string(str(match_value), false)
	return regex != null and regex.is_valid() and regex.search(material) != null

func names_of(entry: Dictionary) -> Array:
	return materials.map(func(m): return m["name"]).filter(func(n): return matches(entry, n))

func short(names: Array) -> String:
	if names.is_empty():
		return "aucune surface visible"
	return names[0] if names.size() == 1 else "%s et %d autres" % [names[0], names.size() - 1]

func layer_section(page: Node, name: String, index: int, only: String) -> void:
	var entry: Dictionary = document.read(["layers", index])
	var kind: String = entry["kind"]
	var names := names_of(entry)
	var body := section(page, name, "%s : %s" % [Settings.LAYER_NAMES.get(kind, kind), short(names)])
	if only != "":
		if names.size() > 1:
			var line := HBoxContainer.new()
			body.add_child(line)
			label(line, "Règle %d matières à la fois" % names.size(), DIM)
			button(line, "Seulement celle-ci", func():
				var copy: Dictionary = entry.duplicate(true)
				copy["match"] = [only]
				change("seule", func(): document.append(["layers"], copy))
				rebuild(), "Ajoute un calque propre à cette matière, avec les mêmes valeurs")
	if index >= (opened.read(["layers"], []) as Array).size():
		button(body, "Retirer ce calque", func():
			change("retirer", func(): document.remove(["layers", index]))
			rebuild())
	settings(body, name, Settings.layer(kind), fixed(["layers", index]))

# Entree `materials` propre a la matiere choisie, creee au premier reglage.
func own_entry(create: bool) -> Variant:
	var all: Array = document.read(["materials"], [])
	for i in range(all.size() - 1, -1, -1):
		if all[i].get("match") is Array and all[i]["match"] == [selected]:
			return ["materials", i]
	if not create:
		return null
	return ["materials", document.append(["materials"], {"match": [selected]})]

func surface_page(page: Node) -> void:
	if search == null:
		search = LineEdit.new()
		search.placeholder_text = "Chercher une matière"
		search.clear_button_enabled = true
		search.text_changed.connect(func(_t): fill_list())
		list = ItemList.new()
		list.custom_minimum_size.y = 170
		list.item_selected.connect(func(i): choose(list.get_item_metadata(i)))
		var parent := pages["Surface"].get_parent() as ScrollContainer
		var column := VBoxContainer.new()
		column.size_flags_horizontal = Control.SIZE_EXPAND_FILL
		parent.remove_child(page)
		parent.add_child(column)
		column.add_child(search)
		column.add_child(list)
		column.add_child(page)
		fill_list()
	var found := materials.filter(func(m): return m["name"] == selected)
	if found.is_empty():
		label(page, "Cliquez une surface dans l'image, ou choisissez-la dans la liste.", DIM)
		return
	var material: Dictionary = found[0]
	label(page, selected)
	label(page, "%s · %d objets%s" % [material["shader"], material["surfaces"], " · famille " + material["family"] if material["family"] != "" else ""], DIM)
	if hits.size() > 1 and hits.any(func(h): return h["name"] == selected):
		var behind := HFlowContainer.new()
		page.add_child(behind)
		label(behind, "Au même endroit :", DIM)
		for hit in hits:
			if hit["name"] != selected:
				button(behind, "%s (%.0f m)" % [hit["name"], hit["distance"]], func(): choose(hit["name"]))
	var shader: String = material["shader"]
	if shader in ["GrassGround", "Foliage", "FoliageTwoSided"]:
		label(page, "La couleur d'ensemble se règle dans l'onglet Nature.", DIM)
	var all: Array = document.read(["layers"], [])
	var last := {}
	for i in all.size():
		if matches(all[i], selected):
			last[all[i]["kind"]] = i # la derniere entree l'emporte
	for kind in last:
		layer_section(page, "Surface", last[kind], selected)
	var missing: Array = Settings.LAYERS_OF_SHADER.get(shader, []).filter(func(k): return not last.has(k) and (k != "WallBlocks" or material["family"] == "beton"))
	if not missing.is_empty():
		var add := HFlowContainer.new()
		page.add_child(add)
		for kind in missing:
			button(add, "+ " + Settings.LAYER_NAMES[kind], func():
				change("ajout", func(): document.append(["layers"], Settings.new_layer(kind, [selected])))
				rebuild())
	if shader == "AcMultilayer":
		settings(section(page, "Surface", "Couches"), "Surface", Settings.multilayer(), fixed(["multilayer", selected]))
	if shader in Settings.DRAWN_BY_GAME:
		label(page, "Surface dessinée par le jeu : pas de couleur propre dans le fichier.", DIM)
	else:
		settings(section(page, "Surface", "Cette matière seulement"), "Surface", Settings.material(shader), own_entry)
	var line := HBoxContainer.new()
	page.add_child(line)
	label(line, "Famille ↻").tooltip_text = "Type de surface : relief, usure et reflets propres à la famille"
	choice(line, Settings.FAMILIES, family_of(selected), func(i):
		change("famille", func():
			if own_family(0):
				document.remove(["families", 0])
			document.prepend(["families"], {"family": Settings.FAMILIES[i], "match": "^" + escape(selected) + "$"})))

func escape(text: String) -> String:
	var result := ""
	for c in text:
		result += "\\" + c if c in "\\.+*?()[]{}|^$#" else c
	return result

func own_family(index: int) -> bool:
	return document.read(["families", index, "match"], "") == "^" + escape(selected) + "$"

func family_of(material: String) -> String:
	for entry in document.read(["families"], []):
		if matches(entry, material):
			return entry["family"]
	return ""

func fill_list() -> void:
	list.clear()
	for material in materials:
		if search.text == "" or material["name"].containsn(search.text) or material["family"].containsn(search.text) or material["shader"].containsn(search.text):
			var i := list.add_item("%s   %s" % [material["name"], material["family"]])
			list.set_item_metadata(i, material["name"])

# ---------- photo reelle ----------

func place_photo(share: float) -> void:
	photo_view.anchor_left = 0.0
	photo_view.anchor_right = 0.0
	photo_view.anchor_top = 1.0
	photo_view.anchor_bottom = 1.0
	photo_view.offset_left = 8
	photo_view.offset_right = 8 + root.size.x * share
	photo_view.offset_top = -8 - root.size.y * share
	photo_view.offset_bottom = -8

func build_photo_page() -> void:
	var page: Node = pages["Photo"]
	var folder := repository().path_join("../RacingGame-ressources/references/%s/rendu" % stage).simplify_path()
	var files := Array(DirAccess.get_files_at(folder)).filter(func(f): return f.get_extension().to_lower() in ["jpg", "jpeg", "png", "webp"])
	label(page, "Photos du circuit" if not files.is_empty() else "Aucune photo dans references/%s/rendu" % stage, DIM)
	for file in files:
		button(page, file, func(): show_photo(folder.path_join(file)))
	button(page, "Autre image…", func():
		DisplayServer.file_dialog_show("Photo à comparer", folder, "", false, DisplayServer.FILE_DIALOG_MODE_OPEN_FILE,
			["*.jpg,*.jpeg,*.png,*.webp;Images"], func(ok, paths, _f): if ok and not paths.is_empty(): show_photo(paths[0])))
	var line := HBoxContainer.new()
	page.add_child(line)
	label(line, "Taille")
	slider(line, 0.15, 0.75, 0.01, 0.4, 160, place_photo)
	button(line, "Masquer", func(): photo_view.visible = false)
	button(page, "Mesurer les écarts", measure, "Compare l'image du jeu (sans l'interface) à la photo. Cadrez d'abord une vue voisine.")
	measure_label = label(page, "")
	var mono := SystemFont.new()
	mono.font_names = PackedStringArray(["Consolas", "Courier New", "monospace"])
	measure_label.add_theme_font_override("font", mono)

func show_photo(path: String) -> void:
	var image := Image.load_from_file(path)
	if image == null or image.is_empty():
		say("Image illisible : %s" % path, true)
		return
	photo = image
	photo_name = path.get_file()
	photo_view.texture = ImageTexture.create_from_image(image)
	photo_view.visible = true
	measure_label.text = ""

# Image du jeu sans l'interface.
func clean_image() -> Image:
	var shown := layer.visible
	layer.visible = false
	game.call("HighlightStageForVerification", "")
	await process_frame
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	layer.visible = shown
	return image

static func image_stats(source: Image) -> Dictionary:
	var image := source.duplicate() as Image
	image.convert(Image.FORMAT_RGB8)
	image.resize(320, 180, Image.INTERPOLATE_BILINEAR if image.get_width() < 640 else Image.INTERPOLATE_TRILINEAR)
	var data := image.get_data()
	var lumas := PackedFloat32Array()
	var sum := Vector3.ZERO
	var saturation := 0.0
	for i in range(0, data.size(), 3):
		var c := Vector3(data[i], data[i + 1], data[i + 2]) / 255.0
		sum += c
		lumas.append(0.2126 * c.x + 0.7152 * c.y + 0.0722 * c.z)
		var high := maxf(c.x, maxf(c.y, c.z))
		if high > 0.0:
			saturation += (high - minf(c.x, minf(c.y, c.z))) / high
	lumas.sort()
	var n := lumas.size()
	return {"Clarté moyenne": (0.2126 * sum.x + 0.7152 * sum.y + 0.0722 * sum.z) / n, "Noirs (p2)": lumas[int(n * 0.02)], "Ombres (p10)": lumas[int(n * 0.1)],
		"Milieu (p50)": lumas[int(n * 0.5)], "Clairs (p90)": lumas[int(n * 0.9)], "Blancs (p98)": lumas[int(n * 0.98)], "Saturation": saturation / n,
		"Rouge / bleu": sum.x / maxf(sum.z, 0.001)}

func measure() -> void:
	if photo == null:
		say("Choisissez d'abord une photo.", true)
		return
	var here := image_stats(await clean_image())
	var real := image_stats(photo)
	var text := "%-15s %6s %6s %7s\n" % ["", "jeu", "photo", "écart"]
	for key in here:
		text += "%-15s %6.3f %6.3f %+7.3f\n" % [key, here[key], real[key], here[key] - real[key]]
	measure_label.text = text

# ---------- controle automatique ----------

# Plus grand ecart moyen parmi 144 zones de l'image : une surface petite a l'ecran ressort autant qu'un reglage d'ensemble.
static func difference(a: Image, b: Image) -> float:
	var x := a.get_data()
	var y := b.get_data()
	var zones := PackedFloat32Array()
	zones.resize(144)
	for i in x.size():
		var pixel := i / 3
		zones[(pixel / 160) / 10 * 16 + (pixel % 160) / 10] += absf(x[i] - y[i])
	var most := 0.0
	for zone in zones:
		most = maxf(most, zone / 300.0)
	return most

func small() -> Image:
	await RenderingServer.frame_post_draw
	var image := root.get_texture().get_image()
	image.convert(Image.FORMAT_RGB8)
	image.resize(160, 90, Image.INTERPOLATE_TRILINEAR)
	return image

# Valeur nettement differente de la valeur actuelle, dans les bornes.
func other_value(setting: Dictionary, value: Variant) -> float:
	var low: float = setting["min"]
	var high: float = setting["max"]
	var now: float = value if value != null else (low + high) * 0.5
	return low + (high - low) * (0.1 if now > (low + high) * 0.5 else 0.9)

# Enregistrement, brouillon, annulation et suite, sur une copie du contenu seulement.
func check_saving() -> int:
	var wrong := []
	var start := read_text(look_path())
	var saturation: Dictionary = Settings.image()[1][2][0]
	var target := fixed(["look", "render", "godot"])
	write_value(saturation, target, -1, 1.25)
	if not modified() or read_text(look_path()) != start:
		wrong.append("un reglage ne doit rien ecrire avant l'enregistrement")
	remember()
	if read_json(draft_path()).get("text", "") != document.text():
		wrong.append("brouillon")
	travel(undo, redo)
	if document.text() != start:
		wrong.append("annuler")
	travel(redo, undo)
	if not save() or not read_text(look_path()).contains("\"saturation\": 1.25"):
		wrong.append("enregistrer")
	remember()
	if FileAccess.file_exists(draft_path()):
		wrong.append("le brouillon doit disparaitre une fois enregistre")
	restore_value(saturation, target)
	if document.text() != start:
		wrong.append("retour a la valeur d'ouverture")
	write_text(look_path(), start + "\n")
	if save() or read_text(look_path()) != start + "\n":
		wrong.append("un fichier modifie ailleurs ne doit pas etre ecrase")
	write_text(look_path(), start)
	disk_text = start
	if structure(start) != structure(document.text()):
		wrong.append("rechargement demande a tort")
	document.write(["ground", "style"], "Classic")
	if structure(start) == structure(document.text()):
		wrong.append("rechargement non demande pour le style d'herbe")
	document = Document.parse(start)
	for text in wrong:
		printerr("ECHEC enregistrement : ", text)
	print("ENREGISTREMENT %s" % ("OK" if wrong.is_empty() else "ECHEC"))
	return mini(wrong.size(), 1)

static func changed(a: Dictionary, b: Dictionary) -> Array:
	return a.keys().filter(func(key): return a[key] != b.get(key)) + b.keys().filter(func(key): return not a.has(key))

func report(what: String, found: Array, moving: Array) -> int:
	var wrong := found.filter(func(key): return not moving.has(key))
	if wrong.is_empty():
		return 0
	printerr("ECHEC %s : %d valeurs differentes, dont %s" % [what, wrong.size(), wrong.slice(0, 4)])
	return 1

func try_row(row: Dictionary, prefix: String, origin: Dictionary, moving: Array) -> int:
	var setting: Dictionary = row["setting"]
	var id := "%s%s %s%s" % [prefix, row["target"].call(false), setting["key"], "[%d]" % row["index"] if row["index"] >= 0 else ""]
	var value: Variant = current_value(document, setting, row["target"])
	write_value(setting, row["target"], row["index"], other_value(setting, value[row["index"]] if value is Array else value))
	var error := apply(document.text())
	var found := changed(origin, game.call("StageLookStateForVerification")).filter(func(key): return not moving.has(key))
	document = Document.parse(opened_text)
	pending = false
	apply(opened_text)
	if error != "":
		printerr("ECHEC %s : %s" % [id, error])
	report("retour de " + id, changed(origin, game.call("StageLookStateForVerification")), moving)
	if found.is_empty():
		print("EFFET aucun : ", id)
	return 1 if found.is_empty() else 0

func run_check(folder: String) -> void:
	DirAccess.make_dir_recursive_absolute(folder)
	await frames(90)
	var problems := 0
	var views := view_list()
	var chosen := [views[0], views[views.size() / 3], views[views.size() * 2 / 3], views[views.size() - 1]]
	for name in ["epingle", "stands", "pied-arbres", "lot-vibreur", "infield", "fontaine"]:
		chosen.append_array(views.filter(func(v): return v["name"] == name))
	# 1. Le fichier tel quel, applique a chaud, ne change ni les valeurs ni l'image.
	var started := Time.get_ticks_msec()
	layer.visible = false
	var origin: Dictionary = game.call("StageLookStateForVerification")
	await frames(20)
	var moving := changed(origin, game.call("StageLookStateForVerification"))  # valeurs animees par le jeu
	apply(opened_text)
	problems += report("aspect d'origine applique a chaud", changed(origin, game.call("StageLookStateForVerification")), moving)
	for view in chosen:
		go_to(view)
		await frames(30)
		var first := await small()
		await frames(4)
		var noise := difference(first, await small())
		apply(opened_text)
		await frames(4)
		var same := difference(first, await small())
		print("CONTROLE %s vue=%s aspect_inchange=%.2f bruit=%.2f" % [stage, view["name"], same, noise])
	# 2. Chaque reglage change au moins une valeur du rendu, et son retour les remet toutes.
	var tested := rows.filter(func(row): return row["page"] != "Surface" and row["setting"]["kind"] in ["num", "int", "vector"] and not row["setting"].get("reload", false))
	# Une surface de chaque sorte, pour les reglages propres a une matiere.
	var sorts := {}
	for material in materials:
		if not sorts.has(material["shader"]):
			sorts[material["shader"]] = material["name"]
	var silent := 0
	for row in tested:
		silent += try_row(row, "", origin, moving)
	for shader in sorts:
		selected = sorts[shader]
		fill("Surface")
		for row in rows.filter(func(r): return r["page"] == "Surface" and r["setting"]["kind"] in ["num", "vector"] and not r["setting"].get("reload", false)):
			silent += try_row(row, "%s (%s) " % [selected, shader], origin, moving)
	selected = ""
	print("CONTROLE %s reglages=%d sans_effet=%d" % [stage, tested.size(), silent])
	# Aspect d'essai (tous les reglages deplaces a la fois) : texte et valeurs obtenues a chaud, a comparer a un chargement de ce texte (--values).
	for row in tested:
		var setting: Dictionary = row["setting"]
		var value: Variant = current_value(document, setting, row["target"])
		var now: Variant = value[row["index"]] if value is Array else value
		var far := other_value(setting, now)
		write_value(setting, row["target"], row["index"], snappedf(lerpf(now if now != null else far, far, 0.3), setting["step"]))
	for shader in sorts:
		if shader in Settings.DRAWN_BY_GAME:
			continue
		document.append(["materials"], {"match": [sorts[shader]], "albedo": 0.8, "tint": [1.1, 0.9, 0.8], "roughnessFactor": 0.35, "specularFactor": 0.2})
	if apply(document.text()) != "":
		problems += 1
	write_text(folder.path_join("%s-essai.json" % stage), document.text())
	write_text(folder.path_join("%s-chaud.json" % stage), JSON.stringify(game.call("StageLookStateForVerification"), "\n", true))
	document = Document.parse(opened_text)
	pending = false
	apply(opened_text)
	# Selection a la souris et page de la surface.
	layer.visible = true
	go_to(views[0])
	await frames(5)
	for point in [Vector2(0.35, 0.8), Vector2(0.1, 0.6), Vector2(0.55, 0.55), Vector2(0.3, 0.52)]:
		var clock := Time.get_ticks_usec()
		pick(Vector2(root.size) * point)
		print("CLIC %s %s en %.0f ms : %s" % [stage, point, (Time.get_ticks_usec() - clock) / 1000.0, hits.map(func(h): return h["name"])])
	# Cout d'un apercu.
	var clock := Time.get_ticks_usec()
	for i in 10:
		apply(opened_text)
	print("APERCU %.1f ms" % [(Time.get_ticks_usec() - clock) / 10000.0])
	await frames(60)
	clock = Time.get_ticks_usec()
	await frames(120)
	print("CADENCE %s %.0f images/s avec l'interface" % [stage, 120e6 / (Time.get_ticks_usec() - clock)])
	for name in pages:
		tabs.current_tab = pages.keys().find(name)
		if name == "Photo" and pages[name].get_child_count() > 1:
			(pages[name].get_child(1) as Button).pressed.emit()
			await measure()
		await frames(4)
		await RenderingServer.frame_post_draw
		root.get_texture().get_image().save_png(folder.path_join("%s-%s.png" % [stage, name]))
	if arg("--content-root", "") != "":
		problems += check_saving()
	print("CONTROLE ATELIER %s %s en %d s" % ["OK" if problems == 0 else "ECHEC", stage, (Time.get_ticks_msec() - started) / 1000])
	quit(mini(problems, 1))
