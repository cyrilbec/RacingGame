# Chantier « Launcher » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Historique

- 2026-12-03 : refonte complète avant tout prompt exécuté (29 prompts, numérotation repartie de 01) : « les clients Godot et Unreal ne font que l'image ».
- 2026-12-04 : revue puis seconde refonte, toujours avant tout prompt exécuté (numérotation repartie de 01). Le chantier est découpé en quatre plans fusionnables un par un : **25** hôte et launcher d'avant-partie (ce plan), **43** pause dans le launcher, **44** Unreal, **45** rangement et export. Trois changements de conception (ci-dessous) et le relevé des sources fait à l'écriture.

## Fiche de cadrage

- **Symptôme** : l'interface et les règles d'entrée vivent dans le client Godot : menu de départ (`VehicleSelectionMenu`, 338 lignes), écran des commandes (`ControlsUi/`, 7 fichiers, ~1 900 lignes), panneau FFB (`ForceFeedbackPanel` 301, `ForceFeedbackGraph` 96), touches du rejeu et de la caméra libre, injection FMOD. Unreal devrait tout réécrire. 16 accès directs tolérés (`frontiere-acces.txt`), `ControlsService` exempté de la surface de l'hôte (« plan 23 »).
- **Réussi si** : (1) scénarios « options : », « pause : », « contrôles : », « frontière : », « architecture » verts ; empreinte du solveur inchangée ; `frontiere-acces.txt` supprimé ; le client Godot ne référence que `RacingGame.Host` ; (2) en jeu : depuis le launcher, Porsche 911 GT3 Cup, Imola, pluie, lancer Godot ; aucun menu ni écran de réglage dans Godot ; gain FFB changé en roulant par les boutons du volant, valeur affichée au HUD ; Échap : pause, Échap : décompte puis reprise, Maj+Échap : quitter ; de retour dans le launcher, le gain est celui réglé en roulant.
- **Priorité** : indépendance au moteur avant durée du chantier.
- **Hors périmètre** : solveur, IA, empreinte ; tube et pause dans le launcher (plan 43) ; API C et client Unreal (plan 44) ; déplacement de dossiers (plan 45) ; hôte hors processus ; second écran.

## Architecture retenue

- Deux processus. **Launcher** Avalonia : toute l'interface d'avant-partie (partie, options, commandes, profils, liaisons, calibration, retour de force). **Jeu** (Godot, puis Unreal au plan 44) : charge `RacingGame.Host` en bibliothèque ; l'hôte simule, lit volant et pédales, pilote le FFB et l'audio FMOD, décide de chaque touche ; le moteur affiche la 3D et le HUD et **transmet** touches, focus et souris.
- **Le jeu est seul écrivain des réglages de son moteur tant qu'il tourne** (verrou `session.lock` tenu du démarrage à la sortie). Le launcher n'écrit que quand aucun jeu de ce moteur ne tourne. Aucun passage de verrou. La pause dans le launcher (plan 43) passera par des messages « régler telle option » que le jeu applique lui-même.
- **Un seul objet par dossier de moteur** : `HostUserData` (launcher) ouvre un `ControlsService`, le catalogue d'options et `HostControls` sur les mêmes magasins : une seule copie des profils par processus. En partie, `GameHost.Options` est branché sur le `ControlsService` de la session.
- **Réglages** : un dossier par moteur (décision du 2026-12-03 conservée). À la création du dossier d'un moteur, `controls/` est copié depuis le dossier d'un autre moteur qui en a un (décision du 2026-12-04 : les profils, la calibration et le FFB dépendent du matériel).
- **Réglage en roulant** : quatre actions affectables (« réglage FFB suivant / précédent », « valeur + / − ») ; la valeur s'affiche par une notice du HUD. Remplace le panneau FFB de Godot, qui réglait en roulant à la souris.
- **Pause** : état de l'hôte, « ou » de raisons (édition, rejeu, utilisateur, décompte) ; reprise en deux temps (décompte de 3 s, puis rampe de gain existante du FFB).

## Les trois changements du 2026-12-04

| Changement | Remplace | Pourquoi |
|---|---|---|
| Le jeu reste seul propriétaire pendant la pause ; le launcher télécommande | Verrou passé de main en main, rechargement à la reprise, volant pris par le launcher pendant la pause | Deux copies des profils dans le launcher (catalogue et `HostControls`), verrou à partager dans un même processus, passage du Moza d'un processus à l'autre (risque n° 1). Coût accepté : liaisons, calibration et test d'effet hors partie seulement. |
| Les moteurs transmettent touches, focus et souris ; l'hôte décide | Clavier lu par l'hôte (`GetAsyncKeyState`), table de codes virtuels | Godot stocke des positions physiques (`PhysicalKeycode`), la table `rg_win_keys.h` des lettres : liaisons déplacées sur AZERTY ; les scripts Godot injectent leurs touches par `Input.parse_input_event` (Godot lancé en `--headless`) ; `GameHost.NotifyKeyPress` et `SetFocused` existent déjà. Revient sur la décision du 2026-12-03 « l'hôte lit le clavier ». |
| Launcher d'avant-partie d'abord, pause ensuite | Essai matériel bloquant en tête, tube dès le premier plan | Le premier plan n'a ni tube ni changement de fenêtre et apporte seul l'indépendance au moteur. |

## Options étudiées

| Option | Verdict |
|---|---|
| Plan 25 d'origine : lecteur d'options générique dans Godot, plan 23 à part | Écartée : chaque moteur garde un lecteur 2D, l'écran des commandes reste à porter dans Unreal. |
| Hôte hors processus, mémoire partagée, menus rendus hors écran | Écartée : coût sans besoin actuel. Reste possible plus tard. |
| Launcher par-dessus le jeu, verrou passé, clavier lu par l'hôte (refonte du 2026-12-03) | Écartée le 2026-12-04 (tableau ci-dessus). |
| Launcher d'avant-partie, jeu seul écrivain, entrées transmises, pause par télécommande au plan suivant | **Retenue**. |
| Interface web (WebView2, Ultralight) | Écartée (2026-11-30) : moteur web dans le jeu. |

Technologie du launcher : Avalonia (décision du 2026-11-30), exception NuGet limitée à `RacingGame.Launcher` et aux paquets `Avalonia*`.

## Décisions de l'utilisateur

- 2026-12-03 : jeu lancé sans launcher (F5, scripts) : démarre la dernière requête de session du dossier du moteur (défauts sinon) ; Échap = pause ou reprise ; Maj+Échap = quitter. Les scripts de vérification passent par `SessionSetup`.
- 2026-12-03 : FMOD : `RacingGame.Host` référence `Audio.Fmod` et compose le backend ; la règle « Host ne référence pas Audio.Fmod » est retirée.
- 2026-12-04 : changements 1, 2 et 3 retenus ; actions de réglage FFB au volant ajoutées ; copie de `controls/` de Godot à l'initialisation du dossier d'un autre moteur ; branche tirée du `main` distant.

## Décisions de conception à confirmer en jeu

- **Édition immédiate des liaisons, sans brouillon** : l'écran Godot travaillait sur un brouillon validé par « Appliquer » ; `HostControls` écrit chaque modification si `ProfileValidation.Validate` l'accepte, et propose « Remplacer » en cas de conflit. Les valeurs du profil (transmission, embrayage, FFB) sont des options écrites aussitôt, comme le faisait déjà le panneau en jeu.
- **`ffb.nominalGain` borné à 0–1** : le panneau en jeu le bornait à 1, l'onglet à 100 (`Validate` accepte 100). Le défaut est 0,19.
- **Décompte de reprise de 3 s** en conduite, aucun en rejeu.

## Faits établis (relevés le 2026-12-04 sur `racinggame-github/main`, 51aea05)

- Frontière : `GameHost.NotifyKeyPress(int, long)` (`GameHost.cs` ~250) et `SetFocused(bool)` (~252) existent ; Godot appelle encore `ControlsService` directement (`ControlsHost.cs` ~91-100). Sans `HostOptions.Controls`, `GameHost.Compose` (~28-44) crée le `ControlsService` et en est propriétaire. `HostOptions` expose `KeyboardElements` (~80), `DefaultKeyboard` (~96), `IsKeyDown` (~98), `EscapeKeyCode` (~99), `Controls`.
- Pause : trois appelants de `RealtimePhysicsLoop.SetPaused` : `ControlsService.BeginEditing`/`EndEditing` (~262, ~277) et `ReplayDirector.Present` (~85, à chaque image). L'audio suit `loop.IsPaused` (`GameHost.Tick.cs` ~219). `ForceFeedbackProcessor.Update` (~101-112) repart d'un gain nul après toute sortie de l'état `Ready` et le ramène en `GainRampSeconds` (0,14 s par défaut) : la rampe de reprise existe.
- Panneau FFB : `ForceFeedbackPanel` règle en roulant sans pause (`SetGain`, `SetFeedbackSettings`, `SetFeedbackProcessor`, ~66, ~175, ~194) ; ouvert par `HostAction.ToggleFfbPanel`.
- Écran des commandes : brouillon appliqué par `ControlsService.Apply` (~280) après `ProfileValidation.Validate` ; machine d'états de capture dans `ControlsScreen.Capture.cs` (phases `Baseline`, `Listen`, `Choose`, `Measure`, `Behavior`) ; aucun onglet de pneus ; les réglages du véhicule (champ de vision, rétroviseurs, dégâts) y sont écrits directement.
- Réglages du véhicule hors partie : `HostSettings.Open(dossier)` ne les donne pas ; ils passent par `ControlsService.Cockpit` (`VehicleSettingsSession`).
- Rejeu et caméra libre : touches lues par le client (`ReplayController.cs` ~116-128, `ChaseCamera.Free.cs` ~58-113) ; la pose de la caméra libre est déjà calculée par l'hôte (`CameraRig.PresentFree` ~356). Le bandeau du rejeu annonce « R : début » mais la touche traitée est Retour arrière.
- Scripts : 20 scripts `tools/*.gd` instancient `VehicleSelectionMenu.tscn` ; `verify.ps1` isole `APPDATA` par essai (`Invoke-GodotTest` ~44) et lance Godot en `--headless` (~48).
- Dossier utilisateur : `controls/controls-profiles.json`, `vehicle-settings.json`, `simulation-settings.json`, `weather-settings.json`, `rubber-levels.json`, `replays/`, plus `user://render_quality.cfg`.
- `main` local du poste : 26 commits de retard sur le distant et des modifications non commitées (gomme piste) sur `GameHost.cs`, `rg_frame_view.h`, `verify_imola_stage.gd`, `verify_stage_replay.gd` : à commiter ou remiser avant de tirer `feature/launcher`.

## Faits antérieurs conservés

- Plan 22 : façade `HostSettings`, catalogues `Vehicles`/`Stages`, `HostConditions`, `HostContent.UserDataDirectory`.
- Plan 38 : `RacingGame.Host.Native`, client Unreal réglé par `DefaultGame.ini`.
- Qualité de rendu (plans 36-37) : `RenderQualitySettings`, `--quality` prioritaire, `user://render_quality.cfg`.

## Pré-mortem

- Scénarios écrits d'abord et faux → règle commune : mécanique corrigeable, valeurs et seuils intouchables.
- Écran des commandes moins complet dans le launcher → surface de `HostControls` relevée zone par zone ; porte d'essai au prompt 20 **avant** la suppression de l'écran Godot (prompt 21).
- Réglage en roulant perdu → actions au volant (prompt 12), essai à la porte du prompt 15.
- Pause du rejeu annulée par un autre propriétaire du drapeau → arbitre unique, scénario « pause : arbitre ».
- Reprise mains hors du volant → décompte, scénario « pause : reprise ».
- Deux écrivains de réglages → verrou tenu par le jeu, launcher en lecture seule, scénario « options : verrou ».
- Volant ouvert par deux processus → le launcher relâche ses périphériques dès qu'un verrou de moteur est tenu, scénario « contrôles : suspension ».
- Scripts Godot cassés par la disparition du menu → prompt 16 ; touches toujours injectées par `Input.parse_input_event`.
- Essais en jeu sans procédure → portes d'essai (règle commune) aux prompts 15, 20 et 24 seulement.

## Suite

- Plan 43 : tube, pause dans le launcher, options réglées à distance.
- Plan 44 : API C version 2, client Unreal, disposition du clavier par scancodes.
- Plan 45 : `content/`, `src/clients/`, outils par moteur, export Godot.
- Second écran ou tablette : le catalogue à distance du plan 43 en est la base.
