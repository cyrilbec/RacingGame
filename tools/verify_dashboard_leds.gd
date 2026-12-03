extends SceneTree

const Verify := preload("verify_vehicle.gd")

# Verifie (Porsche par defaut, ou `--vehicle <id>`) que les LED du tableau de bord sont resolues avec des materiaux distincts et que
# leur emission suit les signaux forces. Une voiture sans section dashboardLights ne doit pas etre touchee.

const COCKPIT := "Asset/COCKPIT_HR_185/"

func _initialize() -> void:
	call_deferred("verify")

func verify() -> void:
	var parsed: Dictionary = Verify.parse(OS.get_cmdline_user_args())
	var args: PackedStringArray = parsed["args"]
	var vehicle_id: String = parsed["vehicle"]
	var user_data := OS.get_user_data_dir().replace("\\", "/").simplify_path()
	if DisplayServer.get_name() != "headless" or args.size() != 2 or args[0] != "--dashboard-leds" \
			or user_data != args[1].replace("\\", "/").simplify_path() or not user_data.contains("/dashboard-leds-test/"):
		fail("Attendu : --headless --script verify_dashboard_leds.gd -- --dashboard-leds dossier_userdata_isolé")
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
	if not chosen.has(Verify.display_name(vehicle_id)):
		fail("Le véhicule %s est absent du sélecteur." % vehicle_id)
		return

	# 1. Porsche : LED résolues, matériaux distincts.
	vehicles.select(chosen[Verify.display_name(vehicle_id)])
	menu.get_node("%StartButton").pressed.emit()
	await process_frame
	await process_frame
	var car := current_scene.get_node_or_null("Vehicle")
	if car == null:
		fail("Le véhicule est absent.")
		return
	if vehicle_id != Verify.REFERENCE:
		if verify_bar(car, vehicle_id):
			quit()
		return
	if int(car.call("DashboardLedCount")) != 17:
		fail("La Porsche doit résoudre 17 LED, pas %d." % int(car.call("DashboardLedCount")))
		return
	var missing: Array = car.call("DashboardMissingNodes")
	if not missing.is_empty():
		fail("Nœuds LED introuvables : %s" % [missing])
		return
	if not bool(car.call("DashboardMaterialsAreDistinct")):
		fail("Deux LED partagent un matériau : la duplication par LED est cassée.")
		return

	# 2. Emission conforme aux états forcés.
	var rpm0 := COCKPIT + "LEDRPM_0_261"
	var rpm7 := COCKPIT + "LEDRPM_7_275"
	var pit := COCKPIT + "LED_PIT_289"
	var abs_led := COCKPIT + "LED_3_277"
	var base := {"engineRunning": 1.0, "rpm": 3000.0, "upshiftRpm": 9000.0}
	car.call("ForceDashboardSignals", {"engineRunning": 0.0}, 9.0)
	car.call("ForceDashboardSignals", base, 10.0)  # démarrage : test des voyants, tout est allumé
	var startup: Dictionary = car.call("DescribeDashboardLed", rpm7)
	var startup_pit: Dictionary = car.call("DescribeDashboardLed", COCKPIT + "LED_PIT_289")
	if float(startup["energy"]) < 1.0 or float(startup_pit["energy"]) < 1.0:
		fail("Le test des voyants doit tout allumer au démarrage : %s %s" % [startup, startup_pit])
		return
	car.call("ForceDashboardSignals", base, 12.0)  # test terminé
	var off: Dictionary = car.call("DescribeDashboardLed", rpm0)
	if off.is_empty() or not off["emission_enabled"] or float(off["energy"]) > 0.001:
		fail("Une LED éteinte doit garder une émission nulle : %s" % [off])
		return
	var half := base.duplicate()
	half["rpm"] = 7600.0  # upshift - 1400 : trois segments
	car.call("ForceDashboardSignals", half, 20.0)  # hors du test de démarrage
	var lit0: Dictionary = car.call("DescribeDashboardLed", rpm0)
	var lit7: Dictionary = car.call("DescribeDashboardLed", rpm7)
	if float(lit0["energy"]) < 1.0 or lit0["emission"].g < 0.5 or lit0["emission"].r > 0.3:
		fail("Le premier segment doit être vert et allumé : %s" % [lit0])
		return
	if float(lit7["energy"]) > 0.001:
		fail("Le dernier segment doit rester éteint à mi-régime : %s" % [lit7])
		return
	var limiter := half.duplicate()
	limiter["rpm"] = 9200.0
	limiter["revLimiter"] = 1.0
	car.call("ForceDashboardSignals", limiter, 30.0)  # phase de clignotement 8 Hz : allumé
	var flash_on: Dictionary = car.call("DescribeDashboardLed", rpm7)
	car.call("ForceDashboardSignals", limiter, 30.0 + 0.0625)  # demi-période
	var flash_off: Dictionary = car.call("DescribeDashboardLed", rpm7)
	if float(flash_on["energy"]) < 1.0 or float(flash_off["energy"]) > 0.001 or flash_on["emission"].r < 0.8:
		fail("Au limiteur la barre doit clignoter en rouge : %s / %s" % [flash_on, flash_off])
		return
	var pit_signals := base.duplicate()
	pit_signals["pitLimiter"] = 1.0
	pit_signals["absActive"] = 1.0
	car.call("ForceDashboardSignals", pit_signals, 40.0)
	var pit_on: Dictionary = car.call("DescribeDashboardLed", pit)
	var abs_on: Dictionary = car.call("DescribeDashboardLed", abs_led)
	car.call("ForceDashboardSignals", pit_signals, 40.3)  # 2 Hz : la moitié de période est passée
	var pit_off: Dictionary = car.call("DescribeDashboardLed", pit)
	if float(pit_on["energy"]) < 1.0 or float(pit_off["energy"]) > 0.001 or float(abs_on["energy"]) < 1.0:
		fail("PIT clignote lentement et ABS s'allume : %s %s %s" % [pit_on, pit_off, abs_on])
		return
	var stopped := base.duplicate()
	stopped["engineRunning"] = 0.0
	car.call("ForceDashboardSignals", stopped, 50.0)
	for node in [rpm0, pit, abs_led, COCKPIT + "LED_LIGHTS_208"]:
		if float(car.call("DescribeDashboardLed", node)["energy"]) > 0.001:
			fail("Contact coupé : %s doit être éteinte." % node)
			return
	car.call("ForceDashboardSignals", {}, 51.0)
	print("PASS  LED Porsche résolues (17, matériaux distincts), émission conforme aux états forcés")
	quit()

# Voiture dont la barre de regime est decrite par dashboardLights (segmentBar) : nombre de LED, noeuds, materiaux distincts,
# test des voyants, segments proportionnels au regime relatif, clignotement au limiteur, extinction contact coupe.
# Retourne false (apres fail) en cas d'echec.
func verify_bar(car: Node, vehicle_id: String) -> bool:
	var lights: Dictionary = Verify.manifest(vehicle_id).get("dashboardLights", {})
	var all_nodes := {}
	var bar: Dictionary = {}
	for element in lights.get("elements", []):
		for key in ["nodes", "gainNodes", "lossNodes"]:
			for node in element.get(key, []):
				all_nodes[node] = true
		if element.get("type", "") == "segmentBar" and bar.is_empty():
			bar = element
	if bar.is_empty():
		fail("%s : dashboardLights doit déclarer une barre de régime (segmentBar)." % vehicle_id)
		return false
	var nodes: Array = bar["nodes"]
	var thresholds: Array = bar["thresholds"]
	if int(car.call("DashboardLedCount")) != all_nodes.size():
		fail("%s doit résoudre %d LED, pas %d." % [vehicle_id, all_nodes.size(), int(car.call("DashboardLedCount"))])
		return false
	var missing: Array = car.call("DashboardMissingNodes")
	if not missing.is_empty():
		fail("Nœuds LED introuvables : %s" % [missing])
		return false
	if not bool(car.call("DashboardMaterialsAreDistinct")):
		fail("Deux LED partagent un matériau : la duplication par LED est cassée.")
		return false
	var first: String = nodes[0]
	var last: String = nodes[nodes.size() - 1]
	# Seuils relatifs à upshiftRpm (relativeTo) ou absolus en tr/min (Cup) : l'origine des seuils suit le manifeste.
	var upshift := 7450.0
	var origin := upshift if String(bar.get("relativeTo", "")) != "" else 0.0
	var base := {"engineRunning": 1.0, "rpm": 3000.0, "upshiftRpm": upshift}
	car.call("ForceDashboardSignals", {"engineRunning": 0.0}, 9.0)
	car.call("ForceDashboardSignals", base, 10.0)  # démarrage : test des voyants, tout est allumé
	for node in nodes:
		if float((car.call("DescribeDashboardLed", node) as Dictionary)["energy"]) < 1.0:
			fail("Le test des voyants doit allumer %s au démarrage." % node)
			return false
	car.call("ForceDashboardSignals", base, 12.0)  # test terminé
	var off: Dictionary = car.call("DescribeDashboardLed", first)
	if off.is_empty() or not off["emission_enabled"] or float(off["energy"]) > 0.001:
		fail("Une LED éteinte doit garder une émission nulle : %s" % [off])
		return false
	var three := base.duplicate()
	three["rpm"] = origin + float(thresholds[2]) + 50.0  # trois segments
	car.call("ForceDashboardSignals", three, 20.0)
	var lit_first: Dictionary = car.call("DescribeDashboardLed", first)
	var lit_third: Dictionary = car.call("DescribeDashboardLed", nodes[2])
	var dark_fourth: Dictionary = car.call("DescribeDashboardLed", nodes[3])
	if float(lit_first["energy"]) < 1.0 or float(lit_third["energy"]) < 1.0 or float(dark_fourth["energy"]) > 0.001:
		fail("Trois segments attendus à ce régime : %s %s %s" % [lit_first, lit_third, dark_fourth])
		return false
	if lit_first["emission"].g < 0.5 or lit_first["emission"].r > 0.3:
		fail("Le premier segment doit être vert : %s" % [lit_first])
		return false
	var limiter := base.duplicate()
	limiter["rpm"] = origin + float(thresholds[thresholds.size() - 1]) + 200.0  # au-dessus du dernier seuil
	limiter["revLimiter"] = 1.0
	car.call("ForceDashboardSignals", limiter, 30.0)  # clignotement 8 Hz : phase allumée
	var flash_on: Dictionary = car.call("DescribeDashboardLed", last)
	var half_period := 0.5 / float(bar.get("frequencyHz", 8.0))  # demi-période du clignotement de ce véhicule
	car.call("ForceDashboardSignals", limiter, 30.0 + half_period)
	var flash_off: Dictionary = car.call("DescribeDashboardLed", last)
	if float(flash_on["energy"]) < 1.0 or float(flash_off["energy"]) > 0.001:
		fail("Au limiteur la barre doit clignoter : %s / %s" % [flash_on, flash_off])
		return false
	var stopped := base.duplicate()
	stopped["engineRunning"] = 0.0
	car.call("ForceDashboardSignals", stopped, 50.0)
	for node in nodes:
		if float((car.call("DescribeDashboardLed", node) as Dictionary)["energy"]) > 0.001:
			fail("Contact coupé : %s doit être éteinte." % node)
			return false
	car.call("ForceDashboardSignals", {}, 51.0)
	print("PASS  [%s] LED résolues (%d, matériaux distincts), barre de régime conforme aux états forcés" % [vehicle_id, all_nodes.size()])
	return true

func fail(message: String) -> void:
	push_error(message)
	quit(1)
