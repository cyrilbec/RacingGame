# Chantier « Launcher » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Refonte du 2026-12-03

Le plan a été entièrement réécrit avant tout prompt exécuté (aucun `Fait`) : la numérotation repart de 01. Il absorbe le plan 23 (jamais écrit) et le rangement du dépôt en un seul chantier : « les clients Godot et Unreal ne font que l'image ».

## Fiche de cadrage

- **Symptôme** : l'interface et les entrées vivent dans le client Godot : menu de départ (`VehicleSelectionMenu`, 338 lignes), écran des commandes (`ControlsUi/`, 7 fichiers, ~1 900 lignes), panneau FFB (`ForceFeedbackPanel` 301, `ForceFeedbackGraph` 96), transmission du clavier, injection FMOD. Unreal devrait tout réécrire. 16 accès directs tolérés (`frontiere-acces.txt`), `ControlsService` exempté de la surface de l'hôte (« plan 23 »). Le contenu commun (`vehicles/`, `stages/`, `surfaces/`) est rangé dans le projet Godot (115 références dans 52 fichiers).
- **Réussi si** : (1) scénarios « options : », « lien : », « entrées : », « contrôles : », « natif : », « frontière : », « architecture » verts ; empreinte du solveur inchangée ; `frontiere-acces.txt` supprimé ; le client Godot ne référence que `RacingGame.Host` ; (2) en jeu : depuis le launcher, Porsche 911 GT3 Cup, Imola, lancer Godot ; Échap → launcher plein écran, gain FFB et ABS changés, Reprendre → appliqués, volant repris ; pendant ce temps Unreal (Mercedes-AMG GT3) lancé et piloté de même ; Godot et Unreal sans aucun menu ni écran de commandes.
- **Priorité** : indépendance au moteur avant durée du chantier.
- **Hors périmètre** : solveur, IA, empreinte ; hôte hors processus et mémoire partagée ; second écran ou tablette ; renommage du module C++ Unreal (`RacingGame`, `RACINGGAME_API`, `.uproject`).

## Architecture retenue

- Deux processus. **Launcher** Avalonia : toute l'interface (partie, options, commandes, profils, liaisons, calibration, retour de force). **Jeu** (Godot ou Unreal) : charge `RacingGame.Host` en bibliothèque (C# pour Godot, DLL NativeAOT pour Unreal) ; l'hôte simule, lit volant, pédales et clavier, pilote le FFB et l'audio FMOD ; le moteur affiche la 3D et le HUD.
- **Lien** : tube nommé entre l'hôte du jeu et le launcher, écrit une fois dans `Host` (contrat-lien.md). Échap ou l'action `FfbSettings` : pause, le launcher passe au premier plan en plein écran ; « Reprendre » : retour au jeu. Changer voiture, circuit ou météo = relancer le jeu.
- **Entrées** : l'hôte lit le clavier (`GetAsyncKeyState` quand sa fenêtre est au premier plan) et le focus lui-même. Le volant suit le premier plan (DirectInput `ExclusiveForeground` existant) : le launcher le prend pendant la pause.
- **Réglages** : un dossier par moteur (décision du 2026-12-03 conservée) ; un seul écrivain à la fois, celui qui a la main (verrou passé au lien).
- **Rangement** : `content/` à la racine (jonctions depuis le projet Godot), `src/clients/RacingGame.Client.Godot`, `src/clients/RacingGame.Client.Unreal`, outils par moteur, `verify-quick -Client`.

## Options étudiées

| Option | Verdict |
|---|---|
| Plan 25 d'origine : lecteur d'options générique dans Godot (menu de départ, panneau Échap), plan 23 à part | Écartée : chaque moteur garde un lecteur 2D, l'écran des commandes reste à porter dans Unreal. |
| Hôte hors processus, mémoire partagée, menus rendus hors écran en texture | Écartée : seqlock à plusieurs lecteurs, compteur de vie, rendu Avalonia hors écran, FFB DirectInput en arrière-plan à valider ; coût sans besoin actuel. Reste possible plus tard. |
| Fenêtre du launcher par-dessus le jeu, hôte dans le jeu, lien par tube | **Retenue** : aucun menu dans les moteurs, aucun canal lourd, l'existant (hôte en bibliothèque, API C) conservé. |
| Interface web (WebView2, Ultralight) | Écartée (2026-11-30) : moteur web dans le jeu. |

Technologie du launcher : Avalonia (décision du 2026-11-30), exception NuGet limitée à `RacingGame.Launcher` et aux paquets `Avalonia*`.

## Décisions de l'utilisateur (2026-12-03)

- Jeu lancé sans launcher (F5, scripts) : démarre la dernière requête de session du dossier du moteur (défauts sinon) ; Échap = pause ou reprise ; Maj+Échap = quitter. Les scripts de vérification passent par `SessionSetup` (sans interface).
- FMOD : `RacingGame.Host` référence `Audio.Fmod` et compose le backend ; le client ne passe qu'une option. La règle « Host ne référence pas Audio.Fmod » est retirée.
- Rangement avec renommage : `RacingGame.Client` → `RacingGame.Client.Godot` (projet, assembly, espaces de noms) ; dossier Unreal → `RacingGame.Client.Unreal` (module C++ inchangé).
- Le critère « réussi si » ci-dessus est l'essai de finalisation.
- Un prompt dédié met à jour toute la documentation et les contraintes d'architecture (règles écrites et scénarios qui les vérifient).

## Faits établis (relevés le 2026-12-03)

- Codes de touche : espace des codes Godot partout (profils `DigitalBinding.Code`, `rg_keys.h`, `NativeKeys`) ; Unreal convertit en VK par `tools/native/bench/rg_win_keys.h` (`rg_win_vk_from_key`, `rg_win_key_table`) dans `RacingKeyboard.cpp`. Pas de migration des profils : les codes Godot restent l'espace neutre.
- Pause : `RealtimePhysicsLoop.SetPaused` (~127) existe, `ForceFeedbackRuntime` cesse d'alimenter en pause (~146), `StopForce` existe (DirectInput ~112-123). Échap est réservé (`ControlsService` ~287, ~474) ; Godot l'intercepte dans `RacingGameRoot._UnhandledKeyInput` (~227) ; Unreal ne le traite pas.
- Fenêtre : `HostOptions.WindowHandle` (~62), fournie par `ControlsHost` (~54-61) ; FFB en `ExclusiveForeground` (0x05, `DirectInputDevices.ForceFeedback.cs` ~13, ~66) ; `WindowsWheelPlatform.IsForeground` (~19) utilise déjà `GetForegroundWindow`.
- `ArchitectureScenarios` : `Graph` ~15-32, `NativeCallers` ~35 (`Session`, `Audio.Fmod`, `Controls.DirectInput`). Aucune trace de `System.IO.Pipes` dans `Host`.
- `project.godot` : aucun réglage de fenêtre ; scène principale `res://VehicleSelectionMenu.tscn` (~14), `assembly_name` ~23. Unreal : Alt+Entrée et F11 basculent le plein écran (`DefaultInput.ini` ~64-65).
- Outils : 32 `tools/verify_*.gd`, listés un par un dans `verify.ps1` (~329-367) ; `verify_controls_ui`, `verify_ffb_ui`, `verify_tires_ui`, `verify_controls_simulator` dépendent de l'écran des commandes ou de son simulateur.
- `Physics.Headless.csproj` (~19, ~21) copie `surfaces.json` et les données de spéciale depuis `..\RacingGame.Client` ; `HeadlessOptions` (~165) et `Program` (~52) ont `src/RacingGame.Client/vehicles` par défaut.

## Faits antérieurs conservés

- Plan 22 : façade `HostSettings`, catalogues `Vehicles`/`Stages`, `HostConditions`, `HostContent.UserDataDirectory`. Manques : écriture d'ABS, TC, répartition, cartographie ; fréquence de simulation ; cartes moteur hors partie ; bornes de masse du pilote.
- Plan 38 : `RacingGame.Host.Native` (exports `rg_*`, `rg_host.h` écrit à la main, `rg_frame_view.h` généré), client Unreal réglé par `DefaultGame.ini`, `user_data_dir` NULL → dossier de Godot aujourd'hui.
- Qualité de rendu (plans 36-37) : `RenderQualitySettings`, `--quality` prioritaire, `user://render_quality.cfg`.

## Pré-mortem

- Le passage au premier plan échoue (Windows refuse, clignotement en plein écran exclusif) ou le Moza ne passe pas de l'un à l'autre → prompt 01 : essai matériel jetable avant tout ; échec = arrêt du plan.
- Godot n'importe pas à travers une jonction → même essai au prompt 01 ; repli : copie par `sync-assets.ps1`.
- Le jeu reste figé si le launcher plante pendant la pause → tube rompu = mode autonome (Échap reprend), scénario « lien : rupture ».
- Deux écrivains de réglages → verrou passé de main en main, scénario « options : verrou passé ».
- Clavier mal traduit (VK) → scénario « entrées : table des touches » comparé à `rg_win_keys.h`.
- Écran des commandes moins complet dans le launcher → relevé exhaustif au prompt 02 (onglets, actions, réglages FFB) ; essais en jeu aux prompts 17 et 18.
- Scripts Godot cassés par la disparition du menu et des écrans → prompts 14 et 20 ; `verify.ps1` sur un dossier de réglages temporaire.
- Déplacements de dossiers en conflit avec d'autres branches → rangement en fin de plan (prompts 23-25), commits de `git mv` purs.
- Documentation et règles en retard sur le code → prompt 27 dédié, `check_docs.py` et scénarios d'architecture.

## Suite

- Second écran ou tablette : WebSocket local sur `OptionCatalog` et `HostControls`.
- Hôte hors processus si un besoin réel apparaît (isolation des plantages du rendu, affichage simultané d'une partie par deux moteurs).
- Empaquetage Unreal de `content/` (`DirectoriesToAlwaysStageAsNonUFS`).
