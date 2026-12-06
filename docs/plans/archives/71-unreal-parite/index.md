# Chantier « unreal-parite » — index

Orchestrateur : Haiku, thinking low

Objectif : le client Unreal atteint le niveau de Godot fonction par fonction (HUD FFB, suspensions, écrans amg et generic, pneus, porte-clés, sol, bord de piste, rubans, abri de pluie, vue, adversaires), sur des données publiées par l'hôte (FrameView 12, API 16 ; FrameView 13 et API 17 après le complément des prompts 11 à 13).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 71-unreal-parite

## Règles communes

- Démarre après l'intégration des plans 69 et 70 dans la branche de campagne (rebase au prompt 01). Une seule instance d'Unreal à la fois, y compris face aux plans 69 et 70.
- Le client applique, il ne calcule pas : une donnée manquante s'ajoute au contrat de l'hôte (`Bloqué (contrat : …)`), jamais dans le client.
- Chaque effet coûteux ajouté garde un interrupteur, actif par défaut. Rien sous `Content/` n'est commité ; aucune capture ouverte.
- Validation : exception au règlement de `AGENTS.md` ; prompts hôte : `RG_ONLY` ; prompts Unreal : `build.ps1` et `test.ps1` ; banc, suite complète et `verify-quick.ps1 -Client all` au prompt 10.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71.
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 et v17 plan 71 (v17 : complément de contrat natif, prompt 11) ; le plan 76 passe à v18 ; le plan 70 n'en change pas.
- Complément de contrat natif (prompts 11 à 14) : exécuté avant le prompt 05, qui est `Bloqué (contrat)` sans lui ; ordre 11 → 12 → 13 → 14 puis 05. Godot et Unreal passent par la même interface : Godot lit les nouveaux champs quand il affiche la fonction ; sinon exception transitoire « plan 73 » (`Keychain.LengthMeters`), demandée à l'utilisateur avant le prompt 11, jamais ajoutée seul.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 72 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION`, `FrameView.CurrentVersion`) se vérifie sur elle.
- Une seule instance d'Unreal à la fois dans toute la campagne : les prompts Unreal des plans 69, 70 et 71 ne tournent jamais en parallèle entre eux.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.
## Contrats figés

- [contrat-publication.md](contrat-publication.md) : données nouvelles publiées par l'hôte, versions.
- [contrat-portage.md](contrat-portage.md) : fonction par fonction, source Godot, données, cible Unreal.
- [contrat-complement.md](contrat-complement.md) : complément du contrat natif (FrameView 13 puis 14, API 17 puis 18) : géométrie des pneus, rayon de jante, longueur du porte-clés, échantillon FFB complet, billes et débris, dégâts des adversaires.
- [exceptions-restantes.md](exceptions-restantes.md) : exceptions de `FrontiereClientScenarios` qui restent, pour décision de l'utilisateur.

## Acquis

- Prompt 01 : FrameView 12 (DriverMotionView, ViewSettingsView, KeychainView, OpponentExtras surface seule, CameraSheltered01), API 16 (32 exports, rg_host_copy_ffb_telemetry vide), 5 scénarios en échec sur valeur ; peluche = état du pendule ; assertion kind 2 devient kind 4.
- Prompt 02 : l'hôte publie pilote, vue, rétroviseurs, peluche, abri de pluie, télémétrie FFB et champs au sol ; Godot lit Driver, ViewMotionPercent et CameraSheltered01 ; PendingPlan71 remplacée par 21 exceptions transitoires « plan 73 » (Keychain, OpponentExtras, View.Mirrors) ; scénario d'abri recâblé par FrameInputs.Shelters (autorisé).
- Prompt 03 : HUD Unreal (panneau FFB et graphe, vue des suspensions, bandeau de rejeu) ; rg_host_copy_ffb_telemetry lié ; écart : rg_ffb_sample sans horodatage, saturation, statut ni couple mesuré (graphe par échantillon, sans pourcentage de saturation) : champs ajoutés par le complément v17 (prompts 11 et 12).
- Prompt 04 : mises en page amg et generic de l'écran de bord tracées par Unreal depuis view.dash_screen ; écart : largeur maximale du texte Godot non appliquée.
- Prompt 11 : complément de contrat natif (API 17, FrameView 13, 33 exports) : rg_host_set_tire_geometry, rim_radius_meters, length_meters du porte-clés, rg_ffb_sample 56 octets ; scénarios FrontiereContratNatifScenarios.cs ; Godot lit le rayon de jante ; aucune exception ajoutée ; NativeHostScenarios rg_api_version 15 corrigé en 17.
- Prompt 12 : liaison Unreal de rg_host_set_tire_geometry et HUD FFB (axe temps par age_seconds, saturation orange, statut, pas sautés, couple mesuré) ; écart : libellés de statut recopiés en constantes côté Unreal (à publier par l'hôte, plan 72/73).
- Prompt 13 : import de la peluche sous Unreal (import_keychain, 9 objets par voiture) ; écart : lit visual.keychain dans vehicle.json, pas dans la description publiée (à ajouter à rg_content_describe_vehicle : plan 72/76).
- Prompt 14 : la description de véhicule publie `keychain` {enabled, model} et `tireDeformation` {enabled, tireMeshes} à plat (commits 0bd7f687 docs, 84fc18de code) ; pivot déjà dans `nodes` ; `import_keychain` lit la description ; DLL à republier.
- Prompt 05 : M_RgCarTire (déplacement de sommets), FRacingCarTires (géométrie mesurée envoyée par rg_host_set_tire_geometry, forme publiée appliquée, interrupteur rg.TireDeformation), FRacingCarKeychain (peluche et ficelle depuis view.keychain, keychain.json écrit par l'import), description lue par RacingVehicleScene ; non vérifié (mode rapide, aucun build ni import Unreal) : couleurs de poils de la peluche non reprises, matériaux à regénérer (build-materials), import à relancer.
- Prompt 06 : textures d'herbe écrasée et d'ornières relues par révision (FRacingGroundFields, interrupteur rg.GroundFields), brins couchés ou arrachés (M_RgGrassBlade), sol (M_RgGroundSimple : herbe couchée, terre à nu, ornières en teinte et normale) ; écart : bas-côtés (Verge) non portés, la carte n'est ni publiée par la description ni exportée (SceneRules.BuildVergeMap) : contrat à ajouter (plan 72/76) ; sans relief procédural ni parallaxe de SoilGround ; non vérifié (aucun build ni matériau Unreal). Complément : carte des bas-côtés publiée par l'hôte (kinds 4 et 5 de rg_host_copy_road_texture, style d'herbe 2) et appliquée par M_RgGroundSimple et M_RgGrassBlade ; débris, billes et dégâts des adversaires renvoyés au plan 76 (API 18), voir contrat-complement.md.
- Prompt 07 : abri de pluie (camera_sheltered01 coupe ARacingRain), bord de piste (ARacingTrackside, import rg_trackside_import.py, LOD0, rg.Trackside), rubans (ARacingRibbons, M_RgRibbon, rg.Ribbons ; la description publie meshWidth et lift en plus, JSON v1 additif) ; débris et billes : posés par l'hôte (ScatterPublisher, FrameView.Scatter, kind 6 de rg_host_copy_road_texture, FrameView 14) et instanciés par Godot (RoadScatter) et Unreal (ARacingScatter, rg.Scatter), plus aucun tirage côté client ; écarts : teinte des débris par données personnalisées d'instance (matériau M_RgDebris à créer), eau et normale des rubans non portées ; non vérifié (aucun build, import ni matériau Unreal ; scénarios non lancés).
- Prompt 08 : torse et tête lus dans view.driver (plus d'intégration locale du harnais, tête renvoyée à l'hôte par les ancrages), mouvements de vue à l'intensité de l'hôte, rétroviseurs réglés par view.view.mirrors (gauche, droit, central, écran) ; filet de vitre resté local (non publié). Non compilé ni testé (mode rapide).
- Prompt 09 : surface (saleté, mouillé, poussière de frein) et dégâts des adversaires lus dans view.opponent_extras (poids de zone, roues cassées, aileron et splitter arrachés ; la session publie OpponentState.CrushMeters etc., modèle VisualOnly, FrameView 14, OpponentExtraView 64 octets), sous Godot (OpponentVehicleView.Present, VehicleDamageVisualizer.Apply) et Unreal (ARacingOpponentPawn, URacingCarDamage). Non compilé côté Unreal, scénarios non lancés.
- Prompt 10 : documentation à jour (README Host et Unreal, portage-moteur.md, contrat-complement.md, degats.md), cohérence des versions (API 18, FrameView 14, rg_scene.py, client de référence), exceptions de FrontiereClientScenarios résorbées sauf 52 ZeroAllowed (exceptions-restantes.md). Non lancés par consigne : banc, suite headless complète, verify-quick, builds et tests Unreal, Godot ; seuls les builds Release (Physics.Headless, Composition.Native, client Godot, Launcher, Probe) ont tourné. Pas d'archivage.

## Prompts

- [Prompt 01 — Vues vides, versions et scénarios (en échec)](prompt-01.md) — Fait
- [Prompt 02 — L'hôte publie, Godot lit](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — HUD Unreal : télémétrie FFB, suspensions, rejeu](prompt-03.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 04 — Écrans amg et generic](prompt-04.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 11 — Complément de contrat natif (API v17)](prompt-11.md) — Fait — dépend de 02
- [Prompt 12 — Liaison Unreal et HUD FFB du complément v17](prompt-12.md) — Fait — dépend de 11, 03 — essai en jeu
- [Prompt 13 — Import de la peluche sous Unreal](prompt-13.md) — Fait — dépend de 12
- [Prompt 14 — Description du véhicule : pneus déformés et porte-clés](prompt-14.md) — Fait — dépend de 13
- [Prompt 05 — Déformation des pneus et porte-clés](prompt-05.md) — Fait — dépend de 02, 13, 14 — essai en jeu
- [Prompt 06 — Herbe écrasée, ornières et bas-côtés](prompt-06.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 07 — Bord de piste, débris, rubans, abri de pluie](prompt-07.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 08 — Tête, mouvements de vue et rétroviseurs](prompt-08.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 09 — Adversaires : surface et dégâts](prompt-09.md) — Fait — dépend de 02 — essai en jeu
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 03, 04, 05, 06, 07, 08, 09, 11, 12, 13, 14
