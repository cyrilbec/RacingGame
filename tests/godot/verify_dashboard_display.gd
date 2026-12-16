extends SceneTree

const Verify := preload("../../tools/godot/verify_vehicle.gd")

# Verifie que l'écran du tableau de bord (Porsche par defaut, ou `--vehicle <id>`) est résolu, que ses pages se parcourent,
# et que les commandes de cockpit (ABS, TC, répartition, cartographie) modifient la sélection envoyée au solveur.
# Le rendu lui-même se contrôle avec tools/capture_dashboard_display.gd (fenêtré).

# Pages (décrites en JSON) et nombre de cartographies moteur attendus par voiture (SPECIFICATIONS.md de chaque package).
const EXPECTED := {
	"2024_porsche_992_gt3_r": {"pages": ["race1", "race2", "qual"], "maps": 1},
	"porsche_992_gt3_cup": {"pages": ["race1", "race2", "qual"], "maps": 1, "lapTimer": false, "driverAids": false},
	"mercedes_amg_gt3": {"pages": ["drive", "tyres", "timing"], "maps": 3},
	"indycar_2026_road": {"pages": ["race", "tyres", "timing"], "maps": 1, "lapTimer": false, "driverAids": false, "cockpitControls": false},
}

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := Verify.user_data_dir()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--dashboard-display" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/dashboard-display-test/"):
		fail("Attendu : --headless --script verify_dashboard_display.gd -- --dashboard-display dossier_userdata_isolé")
		return

	var error := Verify.start(root, {"session.vehicle": vehicle_id})
	if error != "":
		fail(error)
		return
	await process_frame
	await process_frame
	var car := current_scene.get_node_or_null("Vehicle")
	if car == null:
		fail("Le véhicule est absent.")
		return

	# 1. L'écran est résolu, ses pages sont celles du JSON du package, et le chrono (s'il est attendu) a sa page timer.
	if not EXPECTED.has(vehicle_id):
		fail("Aucune attente d'écran pour %s : l'ajouter à EXPECTED." % vehicle_id)
		return
	var expected: Dictionary = EXPECTED[vehicle_id]
	var expected_pages: Array = expected["pages"]
	var manifest := Verify.manifest(vehicle_id)
	var manifest_pages: Array = []
	for page in manifest.get("dashboardDisplay", {}).get("pages", []):
		manifest_pages.append(page.get("id", ""))
	var timer_pages: Array = []
	for page in manifest.get("lapTimerDisplay", {}).get("pages", []):
		timer_pages.append(page.get("id", ""))
	if manifest_pages != expected_pages or (expected.get("lapTimer", true) and timer_pages != ["timer"]):
		fail("vehicle.json doit décrire les pages %s (tableau de bord) et timer (chrono) : %s / %s." % [expected_pages, manifest_pages, timer_pages])
		return
	if not bool(car.call("DashboardDisplayResolved")) or int(car.call("DashboardDisplaySurfaceCount")) != 1:
		fail("Le nœud d'écran doit recevoir l'écran (1 surface), pas %d." % int(car.call("DashboardDisplaySurfaceCount")))
		return
	var pages: Array = car.call("DashboardDisplayPages")
	if pages != expected_pages or String(car.call("DashboardDisplayPage")) != expected_pages[0]:
		fail("Pages attendues %s en commençant par %s : %s / %s" % [expected_pages, expected_pages[0], pages, car.call("DashboardDisplayPage")])
		return
	if car.call("DashboardDisplayTexture") == null:
		fail("La texture de l'écran doit exister.")
		return

	if expected.get("lapTimer", true) and int(car.call("LapTimerDisplaySurfaceCount")) != 1:
		fail("Le nœud du chrono doit recevoir l'afficheur de chrono (1 surface), pas %d." % int(car.call("LapTimerDisplaySurfaceCount")))
		return

	# 2. Le changement de page boucle dans les deux sens.
	car.call("StepDashboardDisplayPage", 1)
	if String(car.call("DashboardDisplayPage")) != expected_pages[1]:
		fail("Page suivante : %s attendue, %s obtenue." % [expected_pages[1], car.call("DashboardDisplayPage")])
		return
	car.call("StepDashboardDisplayPage", -1)
	car.call("StepDashboardDisplayPage", -1)
	if String(car.call("DashboardDisplayPage")) != expected_pages[2]:
		fail("Page précédente depuis la première : %s attendue, %s obtenue." % [expected_pages[2], car.call("DashboardDisplayPage")])
		return
	if not bool(car.call("ShowDashboardDisplayPage", expected_pages[2])) or bool(car.call("ShowDashboardDisplayPage", "inconnue")) \
			or String(car.call("DashboardDisplayPage")) != expected_pages[2]:
		fail("ShowDashboardDisplayPage doit accepter une page connue et refuser les autres.")
		return

	if not expected.get("cockpitControls", true):
		print("PASS  [%s] écran résolu (%d pages JSON); aucune commande de cockpit n'est configurée" % [vehicle_id, expected_pages.size()])
		quit()
		return

	# 3. Les commandes de cockpit changent la sélection envoyée au solveur, bornée par la voiture.
	var host := root.get_node("/root/ControlsHost")
	var start: Dictionary = Verify.describe_cockpit(host, vehicle_id)
	if start["abs"] != -1 or start["tc"] != -1 or start["map"] != -1 or not is_nan(start["bias"]):
		fail("Au départ, la sélection doit garder les valeurs par défaut de la voiture : %s" % [start])
		return
	var message: String = host.call("AdjustCockpitNamed", "TcIncrease")
	if not expected.get("driverAids", true):
		# Pas d'antipatinage ni d'ABS réglables (configuration de course, SPECIFICATIONS.md) : les commandes sont refusées, les niveaux restent par défaut.
		if not message.contains("non réglable") or int(Verify.describe_cockpit(host, vehicle_id)["tc"]) != -1:
			fail("Antipatinage non réglable attendu : « %s » %s" % [message, Verify.describe_cockpit(host, vehicle_id)])
			return
		message = host.call("AdjustCockpitNamed", "AbsIncrease")
		if not message.contains("non réglable") or int(Verify.describe_cockpit(host, vehicle_id)["abs"]) != -1:
			fail("ABS non réglable attendu : « %s » %s" % [message, Verify.describe_cockpit(host, vehicle_id)])
			return
	else:
		if not message.begins_with("Antipatinage 7") or int(Verify.describe_cockpit(host, vehicle_id)["tc"]) != 7:
			fail("TC + : niveau 7 attendu : « %s » %s" % [message, Verify.describe_cockpit(host, vehicle_id)])
			return
		for i in 12:
			message = host.call("AdjustCockpitNamed", "TcDecrease")
		if message != "Antipatinage coupé" or int(Verify.describe_cockpit(host, vehicle_id)["tc"]) != 0:
			fail("TC - répété : coupé et borné à 0 attendu : « %s » %s" % [message, Verify.describe_cockpit(host, vehicle_id)])
			return
		message = host.call("AdjustCockpitNamed", "AbsIncrease")
		if not message.begins_with("ABS 9") or int(Verify.describe_cockpit(host, vehicle_id)["abs"]) != 9:
			fail("ABS + depuis le niveau par défaut 8 : niveau 9 attendu : « %s »" % message)
			return
	host.call("AdjustCockpitNamed", "BrakeBiasForward")
	host.call("AdjustCockpitNamed", "BrakeBiasForward")
	if abs(float(Verify.describe_cockpit(host, vehicle_id)["bias"]) - 1.0) > 0.001:
		fail("Deux pas de répartition vers l'avant : +1,0 point attendu : %s" % [Verify.describe_cockpit(host, vehicle_id)])
		return
	for i in 20:
		host.call("AdjustCockpitNamed", "BrakeBiasRearward")
	if abs(float(Verify.describe_cockpit(host, vehicle_id)["bias"]) + 6.0) > 0.001:
		fail("La répartition doit être bornée à -6 points : %s" % [Verify.describe_cockpit(host, vehicle_id)])
		return
	message = host.call("AdjustCockpitNamed", "EngineMapNext")
	if int(expected["maps"]) == 1:
		if not message.contains("non réglable") or int(Verify.describe_cockpit(host, vehicle_id)["map"]) != -1:
			fail("Une seule cartographie fixe : réglage refusé attendu : « %s » %s" % [message, Verify.describe_cockpit(host, vehicle_id)])
			return
	elif message.contains("non réglable") or int(Verify.describe_cockpit(host, vehicle_id)["map"]) != 1:
		fail("%d cartographies : la suivante (1) doit être choisie : « %s » %s" % [expected["maps"], message, Verify.describe_cockpit(host, vehicle_id)])
		return
	message = host.call("AdjustCockpitNamed", "ThrottleShapeIncrease")
	if not message.begins_with("Pédale THR 1") or int(Verify.describe_cockpit(host, vehicle_id)["throttle"]) != 1:
		fail("THR + : niveau 1 attendu : « %s » %s" % [message, Verify.describe_cockpit(host, vehicle_id)])
		return
	host.call("AdjustCockpitNamed", "ThrottleShapeDecrease")
	if int(Verify.describe_cockpit(host, vehicle_id)["throttle"]) != -1:
		fail("THR de retour au niveau 0 (défaut) ne doit plus être sélectionné : %s" % [Verify.describe_cockpit(host, vehicle_id)])
		return

	# 4. Revenir aux niveaux par défaut retire le choix.
	host.call("AdjustCockpitNamed", "TcIncrease")
	for i in 5:
		host.call("AdjustCockpitNamed", "TcIncrease")
	host.call("AdjustCockpitNamed", "AbsDecrease")
	if int(Verify.describe_cockpit(host, vehicle_id)["tc"]) != -1 or int(Verify.describe_cockpit(host, vehicle_id)["abs"]) != -1:
		fail("TC (6) et ABS (8) de retour au niveau par défaut ne doivent plus être sélectionnés : %s" % [Verify.describe_cockpit(host, vehicle_id)])
		return
	# 5. Feu de pluie : nœud visual.rainLight absent toléré (aucune erreur, aucune émission), signal visible, ligne météo du HUD masquée sans météo.
	var rain_materials := int(car.call("RainLightMaterialCount"))
	car.call("SetRainLightForVerification", true, 0.1)
	if not bool(car.call("RainLightOn")):
		fail("Le signal rainLight allumé doit être visible sur la vue.")
		return
	if rain_materials == 0 and float(car.call("RainLightEnergy")) != 0.0:
		fail("Sans nœud visual.rainLight, aucune émission n'est attendue.")
		return
	if rain_materials > 0 and float(car.call("RainLightEnergy")) < 0.5:
		fail("Avec un nœud visual.rainLight, l'émission doit s'allumer (%d matériaux)." % rain_materials)
		return
	car.call("SetRainLightForVerification", false, 0.1)
	if bool(car.call("RainLightOn")) or float(car.call("RainLightEnergy")) != 0.0:
		fail("Le feu de pluie éteint ne doit rien émettre.")
		return
	var weather_line := current_scene.find_child("Weather", true, false) as Label
	if weather_line == null or weather_line.visible:
		fail("La ligne météo du HUD doit exister et rester masquée sans météo.")
		return
	print("PASS  [%s] écran résolu (%d pages JSON), cockpit ABS/TC/répartition/pédale borné et sélectionné" % [vehicle_id, expected_pages.size()])
	quit()

func fail(message: String) -> void:
	push_error(message)
	quit(1)
