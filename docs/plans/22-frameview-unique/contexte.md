# Chantier « FrameView unique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-11-29)

- **Symptôme** : le plan 19 a rendu le client « mince » (composition, cycle de vie, repères), mais `FrameView` ne porte que la pose (caisse, roues, caméra), le volant, le chrono et les révisions des tampons. Le client Godot lit aussi `GameHost.Presented` (`VehicleFrame`, `VehiclePresentation`, `StageStatus`), `Weather`, `Buffers`, `Conditions`, `Water`, `Specs`, `Stage`, `Camera`, `Replay`, `Controls`, et appelle des calculs de `Physics`, `Frontend` et `Session`. Un client Unreal ou Unity ne pourrait pas s'y brancher par une DLL native avec `FrameView` seul. Six champs sont à 0 faute de source ; la moitié des champs n'est lue par personne.
- **Réussi si (mesure)** : (1) `Client.csproj` ne référence que `RacingGame.Host` et son projet de plateforme ; aucun type de `Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio` dans le client (scénarios « frontière : accès directs » et « frontière : références du client », liste du cliquet vide) ; (2) un client factice headless, qui n'utilise que les types de `RacingGame.Host`, construit le véhicule et affiche toute une session ; (3) chaque champ de `FrameView` est écrit par l'hôte et lu par le client (« frontière : champs consommés ») ; (4) empreinte du solveur inchangée, 0 octet par `Tick`.
- **Réussi si (essai en jeu)** : voiture et circuit par défaut, comparaison avec `main` : conduite, HUD pneus et tableau de bord, vues caméra et rétroviseurs, pluie (ciel, essuie-glaces, piste mouillée), gomme et traces, dégâts, rejeu, écrans de commandes et FFB, identiques.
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

`FrameView` (avec `HostBuffers`) est l'unique canal des données par image. Le chargement (`SessionInfo`) et les entrées (`HostCommands`, `HostEvents`, `HostControls`) sont deux autres surfaces, de nature différente (une fois, ou à la demande), dans le même projet `RacingGame.Host` et soumises à la même règle : types plats ou DTO sans type du solveur. La règle vérifiable est : le client ne dépend que de `Host` (et du projet de plateforme qui fournit FMOD et DirectInput).

## Pré-mortem

- Comportement Godot changé par un déplacement de calcul → chaque domaine commence par un scénario « frontière : équivalence <domaine> » qui compare la valeur publiée à l'ancien calcul transcrit, avant suppression de l'ancien accès ; essai en jeu en finalisation.
- `FrameView` grossit (cellules 768 o, moyeux ~1,3 ko, tableau de bord ~128 o, émissions) → ~4 ko recopiés par image : 0 octet alloué par `Tick` reste vérifié (scénario « host : gamehost »).
- `RubberOverlayGeometry.Build` tourne dans une `Task` du client → le déplacement dans l'hôte garde un seul écrivain et un `TripleBuffer`, aucun verrou nouveau (règle « Threads »).
- Écrans de commandes et FFB (le plus gros morceau, prompts 14 à 16) : si la façade `HostControls` s'avère trop lourde, ces prompts se détachent dans un plan 23 sans toucher aux prompts 01 à 13 ; le cliquet garde alors `Controls` et `ForceFeedback` listés.
- Retour en arrière silencieux (un nouvel `using` dans le client) → le cliquet échoue sur toute entrée nouvelle ET sur toute entrée devenue inutile.
- Champ ajouté « au cas où » → « frontière : champs consommés » (écrit et lu, sinon exception motivée dans `contrat-frameview.md`).
- Conflit avec le plan 21 (pluie simulée, `feature/pluie-simulee`, non mergé) : il modifie `Physics/Presentation` (pare-brise, gouttes) et le rendu de pluie du client ; démarrer ce plan après son merge dans `main`, puis `git rebase main`. Le prompt 01 relit l'état du code à ce moment.
- Fiabilité des inventaires : les trois relevés ont été faits par grep, sans ouvrir tous les types (`WiperPresentation`, `WeatherInputs`, `ReplayStatus`, sorties de `WeatherLookModel`) : le prompt 01 les complète avant de figer la disposition.

## Décisions

- 2026-11-29 : le verrou est un cliquet (liste `frontiere-acces.txt`) : la liste ne fait que décroître ; elle part de l'état réel et chaque prompt de migration retire ses lignes. Le prompt 18 ajoute la vérification stricte, la réflexion sur la surface publique de l'hôte et le client factice.
- 2026-11-29 : `IContentStore`, `EngineCoordinates`, fabriques de backends sont des types d'autres projets : la façade de l'hôte en offre des équivalents dans `RacingGame.Host` (adaptateurs) pour que le client ne les importe pas.
- 2026-11-29 : FMOD et DirectInput sortent du client dans un projet de plateforme `RacingGame.Host.Platform` (prompt 17), seul autre projet que le client peut référencer.
- 2026-11-29 : les règles d'architecture et `AGENTS.md` reçoivent la règle de frontière dès la création du plan (commit séparé) ; le prompt 19 les met en conformité avec le code final.
