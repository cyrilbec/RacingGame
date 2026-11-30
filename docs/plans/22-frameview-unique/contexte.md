# Chantier « FrameView unique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-29)

- **Symptôme** : le plan 19 a rendu le client « mince » (composition, cycle de vie, repères), mais `FrameView` ne porte que la pose (caisse, roues, caméra), le volant, le chrono et les révisions des tampons. Le client Godot lit aussi `GameHost.Presented` (`VehicleFrame`, `VehiclePresentation`, `StageStatus`), `Weather`, `Buffers`, `Conditions`, `Water`, `Specs`, `Stage`, `Camera`, `Replay`, `Controls`, et appelle des calculs de `Physics`, `Frontend` et `Session`. Un client Unreal ou Unity ne pourrait pas s'y brancher par une DLL native avec `FrameView` seul. Six champs sont à 0 faute de source ; la moitié des champs n'est lue par personne.
- **Réussi si (mesure)** : (1) `Client.csproj` ne référence plus `Physics`, `Session`, `Frontend` ; aucun de leurs types dans le client (scénarios « frontière : accès directs » et « frontière : références du client », stricts pour ces trois projets) ; `Controls`, `ForceFeedback`, `Audio` restent au cliquet pour le plan 23 ; (2) un client factice headless, qui n'utilise que les types de `RacingGame.Host`, construit le véhicule et affiche toute une session ; (3) chaque champ de `FrameView` est écrit par l'hôte et lu par le client (« frontière : champs consommés ») ; (4) empreinte du solveur inchangée, 0 octet par `Tick`.
- **Réussi si (essai en jeu)** : voiture et circuit par défaut, comparaison avec `main` : conduite, HUD pneus et tableau de bord, vues caméra et rétroviseurs, pluie (ciel, essuie-glaces, piste mouillée), gomme et traces, dégâts, rejeu, réglages et menus, identiques ; deux essais intermédiaires (prompts 06 et 12).
- **Priorité** : exhaustivité de la frontière avant la durée (chantier long accepté), comportement Godot inchangé.
- **Hors périmètre** : solveur `RacingGame.Physics` (code, empreinte) ; export C et NativeAOT effectif ; client Unreal ou Unity ; changement de fréquence des moteurs temps réel.

## Faits établis (2026-11-29, trois Explore Haiku et lectures ciblées)

- Le client référence Physics, Session, ForceFeedback, Controls, Controls.DirectInput, Audio, Audio.Fmod, Frontend, Host. Une quarantaine de fichiers client utilisent `RacingGame.Physics`, une vingtaine `Session`, une douzaine `Frontend`, une quinzaine `Controls`.
- Membres de `GameHost` lus par le client : `Presented` (`Latest.Vehicle.State`, `.Presentation`, `.Stage`, `AttemptChanged`), `Weather`, `Buffers`, `Conditions`, `Water`, `Stage`, `Specs`, `Spawn`, `StaticSagMeters`, `FuelDensityKgPerLiter`, `ForwardGears`, `Rubber`, `Camera` (`CameraRig` entier), `Anchors`, `Controls`, `Replay`, `IsRunning`, `Notice`, `CockpitMessage`, `TryDequeueAction`, `SendAction`, `SetFreeCameraInput`, `SetViewerPose`. Jamais lus : `Definition`, `LatestStep`, `AudioProfile`, `Terrain`, `SkidMarks`, `RequestedAttempt`, `StoppedCleanly`, `CockpitSpecs`.
- `VehiclePresentation` lu par le client : `Dashboard` (29 signaux et masque, ~128 o), `TireTemperatureC`, `TirePressureBar`, `TireWear01`, `BrakeDiscTemperatureC`, `TireOptimalTemperatureC`, `TireFlatSpotDepthMm`, `TireCells` (96 `Vector2`, 768 o), `ActiveAero`, `SuspensionHub` (~1,3 ko), `WheelSpeedsRadPerSec`, `WheelCamberAnglesRad`, `WheelSteeringAnglesRad`, `CenterOfMassFromAxleMidpointMeters`, `BackfireActive`, `BrakeLightOn`, `TireDeformations`, `TireEmissions`, `Wipers`, `Damage`. Non lus : `SlipRatio`, `CompressionMeters`, `TireDeflectionMeters` (la compression passe déjà par `FrameView`).
- Calculs faits dans le client : `RainHudStatus` (classification, tendance, profondeur R8), `RainIntensity.ToMillimetersPerHour`, `WeatherLookModel` (Compute, Target, Smooth), `RubberOverlayGeometry` (Build dans une `Task`, FoldRubber, FoldWater), `TireDeformationVisualizer`, `VehicleBodyMotion`, `VehicleDamageVisualizer`, `CameraRig`.
- Les écrans de commandes et le panneau FFB tiennent un `ControlsHost` (type client) qui relaie vers `ControlsService` (`RacingGame.Controls`), pas vers `GameHost`.
- Plan 19 (archivé) : `FrameView` v1, `HostBuffers`, `GameHost`. Son prompt 11 a explicitement laissé les lectures directes « via un accesseur de `GameHost` » ; aucun prompt ne les a retirées, aucun critère n'exigeait que `FrameView` suffise.

## Options (étape C)

| Option | Décision |
|---|---|
| 1. Compléter seulement `FrameView` avec les champs manquants, garder les accès directs | Écartée : ne change pas la règle, la frontière reste contournable |
| 2. Image seule (`FrameView` + `HostBuffers`), chargement et entrées laissés au client | Écartée par l'utilisateur : le client garderait `VehicleSpecs`, `ControlsService` |
| **3. Trois surfaces dans `RacingGame.Host` (image, chargement, entrées), client sans référence au reste, verrou à cliquet puis client factice** | **Retenue (choix de l'utilisateur : « tout »)** |

Décisions de la fiche : blocs variables par `HostBuffers` (pointeur et longueur) ; calculs de présentation déplacés dans l'hôte ; pas d'export C.

## Interprétation de « unique adhérence »

`FrameView` (avec `HostBuffers`) est l'unique canal des données par image. Le chargement (`SessionInfo`) et les entrées (`HostCommands`, `HostEvents`, `HostSettings` ; `HostControls` au plan 23) sont deux autres surfaces, de nature différente (une fois, ou à la demande), dans le même projet `RacingGame.Host` et soumises à la même règle : types plats ou DTO sans type du solveur. La règle vérifiable est : le client ne dépend que de `Host` (et du projet de plateforme qui fournit FMOD et DirectInput).

## Pré-mortem

- Comportement Godot changé par un déplacement de calcul → chaque domaine commence par un scénario « frontière : équivalence <domaine> » qui compare la valeur publiée à des valeurs de référence relevées sur le code actuel et figées en constantes, avant suppression de l'ancien accès ; essai en jeu en finalisation.
- `FrameView` grossit (cellules 768 o, moyeux ~1,3 ko, tableau de bord ~128 o, émissions) → ~4 ko recopiés par image : 0 octet alloué par `Tick` reste vérifié (scénario « host : gamehost »).
- `RubberOverlayGeometry.Build` tourne dans une `Task` du client → le déplacement dans l'hôte garde un seul écrivain et un `TripleBuffer`, aucun verrou nouveau (règle « Threads »).
- Écrans de commandes et FFB : détachés dans un plan 23 dès la mise à jour du 2026-11-29 (voir « Reporté au plan 23 ») ; le cliquet garde `Controls`, `ForceFeedback`, `Audio` listés.
- Vingt migrations sans voir le jeu → essais en jeu intermédiaires aux prompts 06 (caisse, roues) et 12 (HUD, caméra, météo, rejeu), par `Bloqué (information manquante)`.
- Retour en arrière silencieux (un nouvel `using` dans le client) → le cliquet échoue sur toute entrée nouvelle ET sur toute entrée devenue inutile.
- Champ ajouté « au cas où » → « frontière : champs consommés » (écrit et lu, sinon exception motivée dans `contrat-frameview.md`).
- Conflit avec le plan 21 (pluie simulée, `feature/pluie-simulee`, non mergé) : il modifie `Physics/Presentation` (pare-brise, gouttes) et le rendu de pluie du client ; démarrer ce plan après son merge dans `main`, puis `git rebase main`. Le prompt 01 relit l'état du code à ce moment.
- Fiabilité des inventaires : les trois relevés ont été faits par grep, sans ouvrir tous les types (`WiperPresentation`, `WeatherInputs`, `ReplayStatus`, sorties de `WeatherLookModel`) : le prompt 01 les complète avant de figer la disposition.

## Décisions

- 2026-11-29 : le verrou est un cliquet (liste `frontiere-acces.txt`) : la liste ne fait que décroître ; elle part de l'état réel et chaque prompt de migration retire ses lignes. Le prompt 16 ajoute la vérification stricte (`Physics`, `Session`, `Frontend`), la réflexion sur la surface publique de l'hôte et le client factice.
- 2026-11-29 : `IContentStore`, `EngineCoordinates`, fabriques de backends sont des types d'autres projets : la façade de l'hôte en offre des équivalents dans `RacingGame.Host` (adaptateurs) pour que le client ne les importe pas.
- 2026-11-29 : FMOD et DirectInput sortiront du client dans un projet de plateforme `RacingGame.Host.Platform` (plan 23), seul autre projet que le client pourra référencer.
- 2026-11-29 : les règles d'architecture et `AGENTS.md` reçoivent la règle de frontière dès la création du plan (commit séparé) ; le prompt 17 les met en conformité avec le code final.
- 2026-11-29 (mise à jour, revue du plan) : (1) prompts « contrôles : profils », « contrôles : calibration et FFB » et « backends de plateforme » sortis vers un plan 23 : coût élevé (façade d'environ 55 membres, DTO jumeaux) pour un gain nul tant qu'aucun autre client n'existe, et un client Unreal referait ses écrans de réglage ; le plan passe de 21 à 18 prompts. (2) Les scénarios d'équivalence figent des valeurs de référence relevées au lieu de recopier l'ancien calcul, qui resterait dupliqué après la migration. (3) « champs consommés » cherche le chemin depuis le bloc (`Body.Position`), le nom seul (`Tick`) donnant de faux positifs. (4) Les réglages et menus passent par `HostSettings` (prompt 14), distinct du futur `HostControls`.

## Reporté au plan 23 (commandes, FFB, plateforme)

À rédiger après la clôture du plan 22. Contenu repris des prompts 14, 15 et 17 de la première version (commit `d4ae5be`) :
- `HostControls` : périphériques, profils, liaisons, catalogue d'actions, calibration, panneau et graphe FFB, essai du menu ; DTO jumeaux (`DeviceView`, `ProfileView`, `BindingView`, `ActionView`, `TransmissionMode`, `ForceFeedbackTelemetryView`) ; `ControlsService` passe `internal`, `GameHost.Controls` aussi.
- Télémétrie FFB : produite à 360 Hz par le thread FFB ; le client la lit aujourd'hui par `Runtime.History.CopyLatest(_points)` (`ForceFeedbackPanel.cs` ~221), copie depuis un historique existant, sans verrou nouveau. `HostControls.Feedback` doit réutiliser ce même mécanisme (copie dans un tableau préalloué fourni par le client, jumeau de `ForceFeedbackTelemetry`), sans nouveau tampon partagé ni changement de cadence. Lacune du prompt 15 initial, qui ne nommait pas le mécanisme.
- `RacingGame.Host.Platform` (FMOD, DirectInput, `StudioBankLocator`) ; client limité à `Host` et `Host.Platform` ; `frontiere-acces.txt` vidé et supprimé ; « surface de l'hôte » sans exception.
- Essai matériel Moza R12 V2 : écran de commandes, liaisons, calibration, gain, plafond, essai du menu.
