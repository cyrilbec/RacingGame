extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Cuisson du champ de hauteur des ombres lointaines, avec affichage :
# -- --bake-far-height <id> [--preview <png>]
# Lance la scène de jeu comme tools/godot/capture_track_render.gd, puis ecrit stages/<id>/far_height.bin et le journal FARHEIGHT.

const VEHICLE := "2024_porsche_992_gt3_r"
const STAGE_NAMES := {"imola_2024": "Imola", "sebring": "Sebring", "daytona": "Daytona", "long_beach": "Long Beach"}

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
	var error := Verify.start(root, {"session.vehicle": VEHICLE, "session.stage": stage})
	if error != "":
		fail(error)
		return
	for i in 60:
		await process_frame
	var game := current_scene
	if game == null or not game.has_method("BakeFarHeightForVerification"):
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
