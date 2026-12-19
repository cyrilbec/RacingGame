extends SceneTree

# Verifie que l'herbe en brins ne cree aucun noeud ni liste en course : la reserve est remplie au chargement (GrassBlades.Prefill) et un parcours
# de toutes les zones d'un circuit (Sebring par defaut, --stage <id> pour un autre) n'en demande aucun de plus.
# Affiche HERBE_RESERVE noeuds=<a> listes=<b> max_montres=<c> etapes=<d> crees_en_course=<e>.

const Verify := preload("../../tools/godot/verify_vehicle.gd")

const DEFAULT_STAGE := "sebring"
const STRIDE := 6   # une zone sur six : de quoi parcourir tout le circuit en une trentaine de secondes

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var stage_id := DEFAULT_STAGE
	if args.size() == 4 and args[2] == "--stage":
		stage_id = args[3]
		args = args.slice(0, 2)
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--grass-pool" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/grass-pool"):
		fail("Attendu : --headless --script verify_grass_pool.gd -- --grass-pool dossier_userdata_isolé [--stage identifiant]")
		return
	var error := Verify.start(root, {"session.stage": stage_id})
	if error != "":
		fail(error)
		return
	for i in 12:
		await process_frame
	if current_scene == null:
		fail("%s ne démarre pas." % stage_id)
		return
	var blades := current_scene.find_child("GrassBlades", true, false)
	if blades == null:
		fail("GrassBlades absent du décor de %s." % stage_id)
		return
	var result: PackedInt32Array = blades.call("WalkForVerification", STRIDE)
	print("HERBE_RESERVE noeuds=%d listes=%d max_montres=%d etapes=%d crees_en_course=%d" % [result[1], result[2], result[3], result[4], result[0]])
	if result[4] == 0:
		fail("%s : aucune zone d'herbe parcourue." % stage_id)
		return
	if result[0] != 0:
		fail("%s : %d nœud(s) ou liste(s) créés en course (réserve de %d nœuds, %d montrés au plus)." % [stage_id, result[0], result[1], result[3]])
		return
	if result[1] == 0:
		fail("%s : réserve d'herbe vide." % stage_id)
		return
	print("PASS  Herbe : réserve de %d nœuds, %d montrés au plus sur %d étapes, aucune création en course." % [result[1], result[3], result[4]])
	quit(0)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
