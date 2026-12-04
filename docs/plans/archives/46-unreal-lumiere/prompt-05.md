# Prompt 05 — Mode capture du client

Modèle : Sonnet, thinking medium (séquence sur plusieurs images, caméra, captures et mesures).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-export.md](contrat-export.md), [contrat-environnement.md](contrat-environnement.md), [contrat-capture.md](contrat-capture.md).

- Objectif : `ARacingCaptureDirector` et le forçage de caméra, côté C++ seulement (sections « Tâche de capture », « ARacingCaptureDirector » et « Pose d'une vue » du contrat de capture). Le script PowerShell est le prompt 06.
- Comportement existant touché : sans `-rgcapture=`, rien ne change (hôte créé avec la fenêtre et l'audio comme aujourd'hui).
- Fichiers de départ, dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/` :
  - Nouveaux `RacingCapture.h` et `.cpp`.
  - `RacingGameMode.cpp`, `StartPlay` (l.~73-104) : lecture de `-rgcapture=` par `FParse::Value`, création de l'hôte sans fenêtre ni audio, création du directeur.
  - `RacingCarPawn.h` et `.cpp` : `SetCameraOverride`, `ClearCameraOverride` ; bloc caméra de `Present` (l.~353-364).
  - `RacingHud.cpp` : rien dessiné en mode capture.
  - `RacingHostSubsystem.h` : `RoadFrame`, `GetSessionInfo`, `GetLastView`.
- Lecture du JSON : modèle `LoadNodes` de `RacingCarPawn.cpp` (l.~51-93).
- Test à ajouter : `RacingGame.Capture.Pose` (`Tests/CaptureTest.cpp`, sans rendu) : une fonction pure `RacingCapture::ComputePose(ici, devant, offset, height, pitchDeg)` vérifie les deux cas de référence du contrat et, pour avant `(1, 0, 0)`, `offset` 2, `height` 1 et un centre devant à 4 000 cm : œil = centre + `(0, −200, 100)`, lacet 0 à 0,2° près.
- Vérification : build, tests, puis une capture à la main. Écrire dans le dossier temporaire une tâche à deux vues (`depart` et `aerien` d'Imola, valeurs de `tools/godot/capture_track_views.json`) et une requête de session « sec » (modèle dans le contrat), lancer la commande du contrat en 1280×720.
- Scénarios d'itération : aucun.
- Critère de sortie : deux PNG non vides, `gpu.txt` à deux lignes, ligne `RG_CAPTURE fin vues=2 echecs=0`, code de sortie 0, tests à 0.
- Acquis à proposer : temps GPU relevés, durée d'une capture, noms exacts des API de capture d'écran utilisées.
