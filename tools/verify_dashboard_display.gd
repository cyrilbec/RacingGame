extends SceneTree

# Verifie que l'écran du tableau de bord de la Porsche est résolu sur DISPLAY_243, que ses pages se parcourent,
# et que les commandes de cockpit (ABS, TC, répartition, cartographie) modifient la sélection envoyée au solveur.
# Le rendu lui-même se contrôle avec tools/capture_dashboard_display.gd (fenêtré).

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var args := OS.get_cmdline_user_args()
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--dashboard-display" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/dashboard-display-test/"):
		fail("Attendu : --headless --script verify_dashboard_display.gd -- --dashboard-display dossier_userdata_isolé")
		return

	var menu: Control = load("res://VehicleSelectionMenu.tscn").instantiate()
	if change_scene_to_node(menu) != OK:
		fail("Le sélecteur ne se charge pas.")
		return
	await scene_changed
	var vehicles := menu.get_node("%Vehicles") as ItemList
	var chosen := {}
	for index in vehicles.item_count:
		chosen[vehicles.get_item_text(index)] = index
	if not chosen.has("Porsche 911 GT3 R (992) 2024"):
		fail("La Porsche est absente du sélecteur.")
		return
	vehicles.select(chosen["Porsche 911 GT3 R (992) 2024"])
	menu.get_node("%StartButton").pressed.emit()
	await process_frame
	await process_frame
	var car := current_scene.get_node_or_null("Vehicle")
	if car == null:
		fail("Le véhicule est absent.")
		return

	# 1. L'écran est résolu avec le gabarit gt3 du package, et ses pages sont celles du package.
	var manifest = JSON.parse_string(FileAccess.get_file_as_string("res://vehicles/2024_porsche_992_gt3_r/vehicle.json"))
	if typeof(manifest) != TYPE_DICTIONARY or manifest.get("dashboardDisplay", {}).get("layout", "") != "gt3" 			or manifest.get("lapTimerDisplay", {}).get("layout", "") != "lapTimer":
		fail("vehicle.json doit déclarer les gabarits d'écran gt3 (tableau de bord) et lapTimer (chrono).")
		return
	if not bool(car.call("DashboardDisplayResolved")) or int(car.call("DashboardDisplaySurfaceCount")) != 1:
		fail("DISPLAY_243 doit recevoir l'écran (1 surface), pas %d." % int(car.call("DashboardDisplaySurfaceCount")))
		return
	var pages: Array = car.call("DashboardDisplayPages")
	if pages != ["race1", "race2", "qual"] or String(car.call("DashboardDisplayPage")) != "race1":
		fail("Pages attendues race1, race2, qual en commençant par race1 : %s / %s" % [pages, car.call("DashboardDisplayPage")])
		return
	if car.call("DashboardDisplayTexture") == null:
		fail("La texture de l'écran doit exister.")
		return

	if int(car.call("LapTimerDisplaySurfaceCount")) != 1:
		fail("DISPALY_RACELOGIC_245 doit recevoir l'afficheur de chrono (1 surface), pas %d." % int(car.call("LapTimerDisplaySurfaceCount")))
		return

	# 2. Le changement de page boucle dans les deux sens.
	car.call("StepDashboardDisplayPage", 1)
	if String(car.call("DashboardDisplayPage")) != "race2":
		fail("Page suivante : race2 attendue, %s obtenue." % car.call("DashboardDisplayPage"))
		return
	car.call("StepDashboardDisplayPage", -1)
	car.call("StepDashboardDisplayPage", -1)
	if String(car.call("DashboardDisplayPage")) != "qual":
		fail("Page précédente depuis race1 : qual attendue, %s obtenue." % car.call("DashboardDisplayPage"))
		return
	if not bool(car.call("ShowDashboardDisplayPage", "qual")) or bool(car.call("ShowDashboardDisplayPage", "inconnue")) \
			or String(car.call("DashboardDisplayPage")) != "qual":
		fail("ShowDashboardDisplayPage doit accepter une page connue et refuser les autres.")
		return

	# 3. Les commandes de cockpit changent la sélection envoyée au solveur, bornée par la voiture.
	var host := root.get_node("/root/ControlsHost")
	var start: Dictionary = host.call("DescribeCockpit")
	if start["abs"] != -1 or start["tc"] != -1 or start["map"] != -1 or not is_nan(start["bias"]):
		fail("Au départ, la sélection doit garder les valeurs par défaut de la voiture : %s" % [start])
		return
	var message: String = host.call("AdjustCockpitNamed", "TcIncrease")
	if not message.begins_with("Antipatinage 7") or int(host.call("DescribeCockpit")["tc"]) != 7:
		fail("TC + : niveau 7 attendu : « %s » %s" % [message, host.call("DescribeCockpit")])
		return
	for i in 12:
		message = host.call("AdjustCockpitNamed", "TcDecrease")
	if message != "Antipatinage coupé" or int(host.call("DescribeCockpit")["tc"]) != 0:
		fail("TC - répété : coupé et borné à 0 attendu : « %s » %s" % [message, host.call("DescribeCockpit")])
		return
	message = host.call("AdjustCockpitNamed", "AbsIncrease")
	if not message.begins_with("ABS 9") or int(host.call("DescribeCockpit")["abs"]) != 9:
		fail("ABS + depuis le niveau par défaut 8 : niveau 9 attendu : « %s »" % message)
		return
	host.call("AdjustCockpitNamed", "BrakeBiasForward")
	host.call("AdjustCockpitNamed", "BrakeBiasForward")
	if abs(float(host.call("DescribeCockpit")["bias"]) - 1.0) > 0.001:
		fail("Deux pas de répartition vers l'avant : +1,0 point attendu : %s" % [host.call("DescribeCockpit")])
		return
	for i in 20:
		host.call("AdjustCockpitNamed", "BrakeBiasRearward")
	if abs(float(host.call("DescribeCockpit")["bias"]) + 6.0) > 0.001:
		fail("La répartition doit être bornée à -6 points : %s" % [host.call("DescribeCockpit")])
		return
	message = host.call("AdjustCockpitNamed", "EngineMapNext")
	if not message.contains("non réglable") or int(host.call("DescribeCockpit")["map"]) != -1:
		fail("La Porsche n'a qu'une cartographie fixe : réglage refusé attendu : « %s » %s" % [message, host.call("DescribeCockpit")])
		return
	message = host.call("AdjustCockpitNamed", "ThrottleShapeIncrease")
	if not message.begins_with("Pédale THR 1") or int(host.call("DescribeCockpit")["throttle"]) != 1:
		fail("THR + : niveau 1 attendu : « %s » %s" % [message, host.call("DescribeCockpit")])
		return
	host.call("AdjustCockpitNamed", "ThrottleShapeDecrease")
	if int(host.call("DescribeCockpit")["throttle"]) != -1:
		fail("THR de retour au niveau 0 (défaut) ne doit plus être sélectionné : %s" % [host.call("DescribeCockpit")])
		return

	# 4. Revenir aux niveaux par défaut retire le choix.
	host.call("AdjustCockpitNamed", "TcIncrease")
	for i in 5:
		host.call("AdjustCockpitNamed", "TcIncrease")
	host.call("AdjustCockpitNamed", "AbsDecrease")
	if int(host.call("DescribeCockpit")["tc"]) != -1 or int(host.call("DescribeCockpit")["abs"]) != -1:
		fail("TC (6) et ABS (8) de retour au niveau par défaut ne doivent plus être sélectionnés : %s" % [host.call("DescribeCockpit")])
		return
	print("PASS  écran Porsche résolu (gabarit gt3, 3 pages), cockpit ABS/TC/répartition/pédale borné et sélectionné")
	quit()

func fail(message: String) -> void:
	push_error(message)
	quit(1)
