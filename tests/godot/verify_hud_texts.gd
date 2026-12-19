extends SceneTree

# Verifie que les textes du HUD (vitesse, regime, rapport, chrono, volant, pneus, aero, P2P et hybride) ne produisent aucune allocation
# geree par image une fois chauffes, et qu'ils restent identiques caractere pour caractere a l'ancien formatage par chaines.
# Affiche HUD_TEXTES octets=<a> ecarts=<b> images=<c>.

const Verify := preload("../../tools/godot/verify_vehicle.gd")
const FRAMES := 720

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--hud-texts" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/hud-texts"):
		fail("Attendu : --headless --script verify_hud_texts.gd -- --hud-texts dossier_userdata_isolé")
		return
	var hud = load("res://Gameplay/MinimalHud.cs").new()
	root.add_child(hud)
	await process_frame
	var result: Array = hud.call("HudTextsForVerification", FRAMES)
	print("HUD_TEXTES octets=%d ecarts=%d images=%d" % [result[0], result[1], result[2]])
	if int(result[1]) != 0:
		fail("%d image(s) dont un texte differe de l'ancien formatage, la premiere : %s" % [result[1], result[3]])
		return
	if int(result[0]) != 0:
		fail("%d octet(s) alloues par le fil principal sur %d images de HUD apres chauffe (attendu 0)." % [result[0], result[2]])
		return
	print("PASS  HUD : aucun octet alloue sur %d images, textes identiques a l'ancien formatage." % result[2])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
