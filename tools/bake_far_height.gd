extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Cuisson du champ de hauteur des ombres lointaines (plan 37, contrat-ombres-lointaines.md), avec affichage :
# -- --bake-far-height <id> [--preview <png>]
# Lance la scène de jeu comme tools/capture_track_render.gd, puis ecrit stages/<id>/far_height.bin et le journal FARHEIGHT.

const VEHICLE := "2024_porsche_992_gt3_r"
const STAGE_NAMES := {"imola_2024": "Imola", "sebring": "Sebring"}

func _initialize() -> void:
	call_deferred("run")

func arg(raw: PackedStringArray, name: String, fallback: String) -> String:
	for i in raw.size() - 1:
		if raw[i] == name:
			return raw[i + 1]
	return fallback

func run() -> void:
	var raw := OS.get_cmdline_user_args()
	var stage := arg(raw, "--bake-far-height", "")
	var preview := arg(raw, "--preview", "")
	if DisplayServer.get_name() == "headless" or not STAGE_NAMES.has(stage):
		fail("Attendu (avec affichage) : -- --bake-far-height <id> [--preview <png>]")
		return
	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le sélecteur ne se charge pas.")
		return
	await scene_changed
	var vehicles := menu.get_node("%Vehicles") as ItemList
	var index := Verify.index_in(vehicles, VEHICLE)
	if index < 0:
		fail("Le véhicule %s est absent du sélecteur." % VEHICLE)
		return
	vehicles.select(index)
	var stages := menu.get_node("%Stages") as OptionButton
	var stage_index := -1
	for i in stages.item_count:
		if stages.get_item_text(i).contains(STAGE_NAMES[stage]):
			stage_index = i
			break
	if stage_index < 0:
		fail("Le circuit %s est absent du sélecteur." % stage)
		return
	stages.select(stage_index)
	stages.item_selected.emit(stage_index)
	menu.get_node("%StartButton").pressed.emit()
	for i in 60:
		await process_frame
	var game := current_scene
	if game == menu or not game.has_method("BakeFarHeightForVerification"):
		fail("Le circuit ne démarre pas.")
		return
	var package_dir := ProjectSettings.globalize_path("res://stages/" + stage)
	var result: Dictionary = game.call("BakeFarHeightForVerification", package_dir, preview)
	print(result["line"])
	if not result["ok"]:
		fail("Controle de lecture en echec : " + String(result["detail"]))
		return
	print("Controle de lecture : ", result["detail"])
	print("BAKE OK ", stage)
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
