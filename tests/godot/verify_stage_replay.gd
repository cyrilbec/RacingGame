extends SceneTree

# Mode rejeu du client : charge des replays produits par RacingGame.DevTools (--ai-lap ... --record), refait le tour avec la vraie
# simulation et contrôle la lecture (pause, reprise, vitesse, redémarrage, fin) et les refus. Aucun chrono absolu.
# Arguments : --stage-replay, dossier utilisateur isolé, replay exact (Sebring, tour complet), replay à avertissement
# (circuit Sebring raccourci : empreinte de stage.json différente, 12 s), replay d'un circuit absent du jeu.

const Verify := preload("../../tools/godot/verify_vehicle.gd")

var pending_error := ""

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := Verify.user_data_dir()
	if args.size() != 5 or args[0] != "--stage-replay" or user_data != args[1].replace("\\", "/").simplify_path() \
			or not user_data.contains("/stage-replay-test/"):
		fail("Attendu : --stage-replay, un dossier utilisateur isolé et trois fichiers .rgreplay.")
		return
	var exact_path: String = args[2]
	var warning_path: String = args[3]
	var other_path: String = args[4]

	if not await verify_refusals(warning_path, other_path):
		return
	if not await verify_exact(exact_path):
		return
	if not await verify_warning_and_end(warning_path):
		return
	print("PASS  Rejeu : refus sans crash, véhicule et circuit de l'en-tête, avancée sur l'axe, pause, reprise, vitesse, redémarrage, avertissement et fin")
	quit()

func verify_refusals(replay_path: String, other_path: String) -> bool:
	var cases := {
		"fichier absent": ["user://absent.rgreplay", "introuvable"],
		"circuit absent du jeu": [other_path, "sebring_other"],
	}
	# Fichier tronqué : la moitié des octets d'un replay valide.
	var bytes := FileAccess.get_file_as_bytes(replay_path)
	if bytes.size() < 100:
		fail("Le replay d'essai est illisible : " + replay_path)
		return false
	var truncated := FileAccess.open("user://tronque.rgreplay", FileAccess.WRITE)
	truncated.store_buffer(bytes.slice(0, bytes.size() / 2))
	truncated.close()
	cases["fichier tronqué"] = ["user://tronque.rgreplay", "illisible"]
	var garbage := FileAccess.open("user://texte.rgreplay", FileAccess.WRITE)
	garbage.store_string("ceci n'est pas un replay")
	garbage.close()
	cases["fichier qui n'est pas un replay"] = ["user://texte.rgreplay", "illisible"]
	for label in cases:
		var expected: Array = cases[label]
		# Refus du rejeu par l'hote avant l'ecriture de la requete (meme controle qu'au demarrage du jeu).
		var message := Verify.write_session("-", "-", {}, expected[0])
		await process_frame
		if message == "" or not message.contains(expected[1]):
			fail("Refus attendu (%s) avec « %s » : %s" % [label, expected[1], message])
			return false
		if current_scene != null:
			fail("Un refus (%s) ne doit pas remplacer la scène." % label)
			return false
	return true

func start_replay(path: String) -> Node:
	var previous := current_scene
	# Retour au menu : la partie précédente libère le verrou des réglages avant d'en lancer une autre.
	if previous != null:
		previous.queue_free()
		await process_frame
		await process_frame
		previous = null
	var error := Verify.write_session("-", "-", {}, path)
	if error != "":
		fail("Le replay devrait se lancer : " + error)
		return null
	Verify.enter_race(root)
	for frame in 60:
		await process_frame
		if current_scene != null and current_scene != previous:
			break
	if current_scene == null or current_scene == previous or current_scene.get_node_or_null("ReplayController") == null:
		fail("Le mode rejeu ne remplace pas la scène précédente.")
		return null
	return current_scene

func verify_exact(path: String) -> bool:
	var game := await start_replay(path)
	if game == null:
		return false
	var controller := game.get_node("ReplayController")
	if game.get("VehiclePackagePath") != "res://vehicles/2024_porsche_992_gt3_r/vehicle.json" \
			or game.get("StagePackageId") != "sebring" \
			or controller.get("VehicleId") != "2024_porsche_992_gt3_r" or controller.get("StageId") != "sebring":
		fail("Le véhicule et le circuit doivent être ceux de l'en-tête.")
		return false
	if controller.get("Verdict") != "Exact" or controller.get("UserPaused"):
		fail("Un replay identique doit démarrer en lecture avec le verdict Exact (%s)." % controller.get("VerdictMessage"))
		return false
	if not await wait_until(func(): return controller.get("LatestTick") > 20, 5.0):
		fail("La simulation de rejeu ne démarre pas.")
		return false
	var car := game.get_node("Vehicle") as Node3D
	# L'état initial est celui du replay (grille de Sebring, comme verify_sebring_stage.gd).
	if car.global_position.distance_to(Vector3(5.54, -1.12, -136.63)) > 2.0:
		fail("Le rejeu doit partir de l'état enregistré (%s)." % car.global_position)
		return false

	# La voiture avance le long de l'axe du circuit : la progression de la spéciale croît.
	if not await wait_until(func(): return controller.get("SimulationSeconds") > 4.0, 8.0):
		fail("Le rejeu n'avance pas en temps réel.")
		return false
	var progress_a: float = controller.get("StageProgress")
	if not await wait_until(func(): return controller.get("SimulationSeconds") > 5.0, 4.0):
		fail("Le rejeu s'est arrêté.")
		return false
	var progress_b: float = controller.get("StageProgress")
	var moved := car.global_position.distance_to(Vector3(5.54, -1.12, -136.63))
	if progress_a <= 0.0 or progress_b <= progress_a or progress_b > 1.0 or moved < 20.0:
		fail("La voiture doit avancer sur l'axe de la piste (progression %s puis %s, %s m)." % [progress_a, progress_b, moved])
		return false

	# Pause (touche réelle) : la simulation et la voiture sont figées.
	press(KEY_SPACE)
	await create_timer(0.3).timeout
	if not controller.get("UserPaused"):
		fail("Espace doit mettre le rejeu en pause.")
		return false
	var frozen_tick: int = controller.get("LatestTick")
	var frozen_position := car.global_position
	await create_timer(0.6).timeout
	if controller.get("LatestTick") != frozen_tick or car.global_position.distance_to(frozen_position) > 0.001:
		fail("La pause doit figer la simulation (%s puis %s)." % [frozen_tick, controller.get("LatestTick")])
		return false

	# Reprise.
	press(KEY_SPACE)
	if not await wait_until(func(): return controller.get("LatestTick") > frozen_tick + 100, 3.0) or controller.get("UserPaused"):
		fail("Espace doit relancer le rejeu.")
		return false

	# Vitesse : le temps simulé avance plus vite à x4 qu'à x1, sans toucher au pas fixe (les pas restent consécutifs).
	if absf(controller.get("TimeScale") - 1.0) > 0.001:
		fail("La vitesse initiale doit être x1.")
		return false
	var tick_a: int = controller.get("LatestTick")
	await create_timer(1.0).timeout
	var normal_rate: int = controller.get("LatestTick") - tick_a
	# SetSpeed envoie des commandes à l'hôte : TimeScale suit à l'image suivante (FrameView.Replay).
	controller.call("SetSpeed", 4)
	if not await wait_until(func(): return absf(controller.get("TimeScale") - 4.0) <= 0.001, 1.0):
		fail("SetSpeed(4) doit donner x4.")
		return false
	await create_timer(0.2).timeout
	tick_a = controller.get("LatestTick")
	await create_timer(1.0).timeout
	var fast_rate: int = controller.get("LatestTick") - tick_a
	if normal_rate < 100 or fast_rate < normal_rate * 1.5:
		fail("x4 doit simuler nettement plus de pas par seconde que x1 (%s contre %s)." % [fast_rate, normal_rate])
		return false
	controller.call("SetSpeed", 2)
	if not await wait_until(func(): return absf(controller.get("TimeScale") - 1.0) <= 0.001, 1.0):
		fail("SetSpeed(2) doit revenir à x1.")
		return false

	# Redémarrage au début : même spawn, source remise au pas 1, simulation relancée.
	var before_restart: int = controller.get("LatestTick")
	press(KEY_BACKSPACE)
	# Attente d'un état de redémarrage plutôt qu'un délai fixe : la fenêtre de 0,4 s ratait le redémarrage sous charge.
	var restarted_ok := func():
		var t: int = controller.get("LatestTick")
		return t < before_restart and t <= 600 and not controller.get("HasEnded") and controller.get("StageProgress") < progress_a
	if not await wait_until(restarted_ok, 3.0):
		fail("Retour arrière doit relancer le rejeu au début (%s puis %s ; fin=%s, progression %s contre %s)." % [before_restart, controller.get("LatestTick"), controller.get("HasEnded"), controller.get("StageProgress"), progress_a])
		return false
	if car.global_position.distance_to(Vector3(5.54, -1.12, -136.63)) > 15.0:
		fail("Après redémarrage la voiture doit être près de la grille (%s)." % car.global_position)
		return false
	return true

func verify_warning_and_end(path: String) -> bool:
	var game := await start_replay(path)
	if game == null:
		return false
	var controller := game.get_node("ReplayController")
	if controller.get("Verdict") != "Avertissement" or not str(controller.get("VerdictMessage")).contains("circuit"):
		fail("Une empreinte de circuit différente doit donner un avertissement : %s" % controller.get("VerdictMessage"))
		return false
	var warning := game.find_child("Warning", true, false) as Label
	if warning == null or not warning.visible or warning.text.is_empty():
		fail("Le bandeau d'avertissement doit être visible.")
		return false
	# Avant la lecture : en pause dès le premier pas, en attente de l'accord de l'utilisateur.
	if not await wait_until(func(): return controller.get("LatestTick") > 0, 5.0):
		fail("Aucune publication avant la lecture.")
		return false
	await create_timer(0.5).timeout
	var waiting_tick: int = controller.get("LatestTick")
	await create_timer(0.5).timeout
	if not controller.get("UserPaused") or controller.get("LatestTick") != waiting_tick or waiting_tick > 40:
		fail("Un replay à avertissement doit attendre Espace avant de rouler (pas %s)." % waiting_tick)
		return false
	if not warning.text.contains("Espace"):
		fail("Le bandeau doit indiquer comment lancer la lecture.")
		return false
	press(KEY_SPACE)
	press_page_up(2)
	await create_timer(0.1).timeout
	if absf(controller.get("TimeScale") - 4.0) > 0.001:
		fail("Page haut doit passer de x1 à x2 puis x4 (%s)." % controller.get("TimeScale"))
		return false
	var step_count: int = Verify.replay_step_count
	if not await wait_until(func(): return controller.get("HasEnded"), 20.0):
		fail("Le rejeu doit se terminer (pas %s sur %s)." % [controller.get("LatestTick"), step_count])
		return false
	await create_timer(0.3).timeout
	var end_tick: int = controller.get("LatestTick")
	if step_count < 1 or end_tick < step_count or not controller.get("IsPaused"):
		fail("À la fin, le rejeu doit être en pause au dernier pas (%s sur %s)." % [end_tick, step_count])
		return false
	var ended := game.find_child("Ended", true, false) as Label
	if ended == null or not ended.visible or not ended.text.contains("Replay terminé"):
		fail("Le message « Replay terminé » doit s'afficher.")
		return false
	# Pas de commande indéfinie : la voiture n'avance plus et reste figée (quelques pas de freinage neutre au plus).
	var stopped := (game.get_node("Vehicle") as Node3D).global_position
	await create_timer(0.8).timeout
	if controller.get("LatestTick") != end_tick or (game.get_node("Vehicle") as Node3D).global_position.distance_to(stopped) > 0.001:
		fail("Après la fin, la simulation doit rester en pause.")
		return false
	# Recommencer depuis la fin.
	press(KEY_BACKSPACE)
	await create_timer(0.4).timeout
	if controller.get("HasEnded") or controller.get("LatestTick") >= end_tick or controller.get("IsPaused"):
		fail("Retour arrière doit relancer un replay terminé.")
		return false
	return true

func wait_until(condition: Callable, seconds: float) -> bool:
	var waited := 0.0
	while waited < seconds:
		if condition.call():
			return true
		await create_timer(0.05).timeout
		waited += 0.05
	return condition.call()

func press(code: Key) -> void:
	key(code, true)
	key(code, false)

func press_page_up(count: int) -> void:
	for i in count:
		press(KEY_PAGEUP)

func key(code: Key, pressed: bool) -> void:
	var event := InputEventKey.new()
	event.physical_keycode = code
	event.pressed = pressed
	Input.parse_input_event(event)

func fail(message: String) -> void:
	push_error(message)
	quit(1)
