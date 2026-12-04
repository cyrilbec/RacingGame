# Chantier « Launcher » — index

Orchestrateur : Haiku, thinking low

Objectif : toute l'interface d'avant-partie (partie, options, commandes, retour de force) est dans un launcher Avalonia ; l'hôte décide de chaque touche, met en pause, compose FMOD et règle le FFB au volant ; le client Godot n'affiche que l'image et transmet les entrées. Suites : plans 43 (pause dans le launcher), 44 (Unreal), 45 (rangement).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 25-launcher

## Règles communes

- Branche `feature/launcher` tirée de `main` à jour. Noms de l'hôte : ceux des contrats, jamais réinventés ; toute règle (bornes, défaut, visibilité, capture, pause, lancement) est dans `Host`.
- Le client transmet touches, focus et souris et affiche ce que `Host` publie ; le jeu est seul écrivain des réglages de son moteur tant qu'il tourne.
- Scénarios écrits d'abord (prompts 01, 02) : valeurs attendues et seuils intouchables ; un prompt d'implémentation peut corriger la mécanique d'un scénario (préparation, dossier, délai, ordre d'appel) qui contredit le contrat, et le dit dans son compte rendu.
- Porte d'essai (prompts marqués « essai en jeu ») : le sous-agent prépare l'essai puis rend `Bloqué (information manquante : essai — commandes et attendus)` sans commit ; relancé avec la réponse de l'utilisateur, il corrige ou conclut. Les autres prompts ne demandent aucun essai à l'utilisateur.
- Validation : exception au règlement de `AGENTS.md` : prompt 16 validé par ses scripts Godot ; headless complet au prompt 21 (frontière devenue stricte).

## Contrats figés

- [contrat-options.md](contrat-options.md) : `IOptionCatalog`, table des options, réglage FFB au volant, lecteur du launcher.
- [contrat-session.md](contrat-session.md) : `HostPaths`, migration et copie des commandes, `SessionRequest`, verrou, `HostUserData`, `EngineSession`.
- [contrat-frontiere.md](contrat-frontiere.md) : entrées transmises, `HostKeys`, pause et reprise, rejeu et caméra libre.
- [contrat-controles.md](contrat-controles.md) : `HostControls`, capture, périphériques simulés, lectures de présentation, télémétrie FFB.
- [contrat-launcher.md](contrat-launcher.md) : projet Avalonia, règles, pages.
- [contrat-documentation.md](contrat-documentation.md) : règles d'architecture et leurs contrôles, documents à mettre à jour.

## Acquis

- Prompt 01 : `OptionCatalog.Open(HostContent)` ajouté hors contrat pour créer le catalogue hors partie ; `OptionsScenarios` expose une méthode par scénario, `Verify` les enchaîne.
- Prompt 01 : références figées de la requête de session : véhicule `2024_porsche_992_gt3_r`, spéciale `imola_2024`, conditions Dry 40 1 1 FromWeather « slick ». Le scénario « réglage au volant » lève NotImplementedException jusqu'au prompt 12.
- Prompt 02 : `PauseScenarios.Rig` (hôte de vérification, replay 60 s via `WriteReplay`) réutilisable par les prompts 07 à 09. Le prompt 10 remplit `HostUserData.Open(content, 0, null, backends)` (surcharge interne) ; `GameHost.Loop` (interne) sert aux tests de pause et de couple.
- Prompt 02 : identifiants simulés `simulated:<fixture>` ; `ffb.mode` écrit par `nameof(FfbMode.…)` ; actions = noms de `ControlActionKind`.
- Prompt 03 : `HostPaths.EngineDirectory(engine)` interne (sans création ni seed) ; `UserDataDirectory` appelle `SeedControls` à chaque fois (sans effet si le fichier existe). `GodotContentStore` lit tout via `DirectoryHostContent` ; `ResPath` reste pour le visuel.
- Prompt 03 : `verify_ffb_ui.gd`, `verify_stage_replay.gd`, `verify_fuel_menu.gd` lisent encore `user://` (non migrés).
- Prompt 04 : `OptionCatalog` est une table d'`OptionEntry` (un fichier par groupe). `Open(content, ControlsService)` est interne ; `Controls` est nul hors `HostUserData` ; le prompt 05 ajoute ses groupes par `Add` dans `OptionCatalog.<Groupe>.cs`. `HostUserData.Controls` lève NotImplementedException jusqu'au prompt 10 ; `IsReadOnly` est faux jusqu'au prompt 06.
- Prompt 04 : `HostSettings` expose `Simulation`, `SetSimulationRate`, `RenderQuality`, `DisplayMode`, `SetRenderQuality`, `SetDisplayMode`, `ImportRenderQuality` (`render-settings.json`). `weather.scale`/`weather.water` ont pour ids l'indice ; `session.rubber` a `new`, `practice`, `race`. `HostJsonContext` est prêt pour `SessionRequest` (prompt 06).
- Prompt 04 : `session-request.json` n'est pas encore écrit ; les choix véhicule et spéciale ne survivent à une réouverture que s'ils valent le défaut.
- Prompt 05 : hors partie, `OptionCatalog.Open(content)` crée son `ControlsService` ; `OpenInGame(content, controls, GameBinding)` sert `GameHost.Options`. `BindCockpit` règle `Controls.Cockpit` sur `session.vehicle`.
- Prompt 05 : `CockpitAdjustments.SetAbs/SetTc/SetBrakeBias/SetThrottle/SetEngineMap` sont la logique unique (appelée par `Adjust` et `VehicleSettingsSession.Set*`) ; `OptionBounds` porte `FfbGain*` et `WheelRange*`.
- Prompt 06 : `OptionCatalog.IsReadOnly` a un setter interne posé par `HostUserData` ; `Set` réécrit `session-request.json` pour toute option `session.*`, `weather.*` ou `InRequest`. `HostJsonContext` inclut `SessionRequest`.
- Prompt 06 : `GameHost.Create` = verrou puis `CreateCore` ; `Dispose` = `DisposeCore` puis libération du verrou. `EngineSession` a un constructeur interne à démarreur `Func<string,string,IEngineProcess>`.
- Prompt 07 : `HostKeys.Elements` et `HostKeys.DefaultKeyboard` sont publics ; les options du service sont nullables (absent = valeurs de `HostKeys`, `[]` = clavier vide).
- Prompt 07 : `ControlsHost.Game` (interne) est posé par `RacingGameRoot` ; en partie, touches et focus passent par `GameHost.NotifyKeyPress` et `SetFocused`.
- Prompt 08 : `PauseArbiter` (interne, raisons Editing/Replay/User/Countdown) est créé dans `Compose` et posé sur `ControlsService.Arbiter` ; `ResumeCountdownSeconds` = 3 ; `HandleEscape` traite Échap avant `ControlsService`.
- Prompt 08 : `FrameView` passe en version 6 (`PauseState`, `ResumeCountdown`) ; `HostEvents.EnqueueQuitRequested` ; `ControlsService.IsKeyHeld` ; `MinimalHud.PresentPause`. Le Maj de Maj+Échap reste à vérifier en jeu.
- Prompt 09 : `InputRouter` (interne) traite les touches du rejeu et de la caméra libre ; son `Tick` est appelé au début de `GameHost.Tick`. `HostCommands.FreeCameraDragging` dit au client quand capturer la souris ; `ControlsHost.PointerBlocked` relâche les boutons quand un panneau FFB est ouvert.
- Prompt 09 : `HostCommands.SetFreeCamera` et `HostCommands.Replay` restent publics (encore appelés par `ChaseCamera` et `ReplayController`). À contrôler en jeu : souris pendant un glisser, Tab en vol, relâchement des boutons avec le panneau FFB ouvert.
- Prompt 10 : `HostControls` est dans `Controls/` (cinq partials). `HostUserData.Update` fait la suspension (sonde 0,05 s) puis `HostControls.Update`. Capture, calibration, assistant : stubs (Idle) jusqu'au prompt 11 ; FFB : NotImplemented jusqu'au prompt 12.
- Prompt 10 : identifiant d'action = nom de `ControlActionKind` (un rapport = `Gear:<n>`) ; périphérique = `<Backend>:<InstanceId>` ; zones mortes en fractions 0 à 0,49. `RefreshSamples` et `UserDataLock.IsAnyHeld` allouent encore à chaque image (règle « aucune allocation » non tenue).
- Prompt 10 : la suspension libère seulement la sortie FFB ; le `DirectInputWheelService` du launcher reste vivant. Le client Godot n'a pas été compilé (échec de configuration du `.sln`, sans rapport) : à vérifier.
- Prompt 11 : `CaptureSession` (interne) porte la machine d'états ; `HostControls.Capture.cs` valide, détecte les conflits et écrit. Capture et assistant sont annulés sur perte de focus, suspension, débranchement et Échap.
- Prompt 11 : délai de choix après mouvement porté de 0,2 à 0,4 s dans les scénarios (mécanique alignée sur l'écran d'origine, 0,32 s). Pas de phase « comportement » ni de bouton « étape précédente » (absents du contrat).
- Prompt 12 : `FfbTuner` (interne, créé à la demande) traite les actions `FfbTune*` et `FfbSettings`, qui n'émet plus `ToggleFfbPanel`. `HostControls.ProfileChanged` appelle `OptionCatalog.Touch()`.
- Prompt 12 : « test d'effet » attend 900 ms réelles (`Thread.Sleep`) ; « frontière » ne teste plus `FfbSettings` → `ToggleFfbPanel`. Client Godot non compilé.
- Prompt 13 : `FrameView` passe en version 7 (`Transmission`, bloc `Ffb` = `FfbView`) ; `HostCommands.SetTelemetryVisible` ; en-tête natif régénéré.
- Prompt 24 : suite headless verte (405 PASS, 0 FAIL) selon le sous-agent ; verify-quick (11 FAIL avant correction) non relancé, à la demande de l'utilisateur. Essai en jeu non confirmé. Publication Unreal non lancée.
- Prompt 23 : `frontière : client image seule` et `architecture : un seul SetPaused` ajoutés ; `Host.Native` ne référence que `Host` ; lecture clavier du client uniquement dans `ControlsHost.IsKeyDown`. Documents alignés sur le launcher.
- Prompt 22 : revue sans écart de règle (un seul appelant de `SetPaused`, verrou sur `Create` et `Dispose`, client sans décision de touche, launcher sans jeton interdit). Écart connu : `ControlsService.RefreshSamples` alloue encore à chaque image.
- Prompt 21 : le client ne référence que `RacingGame.Host` ; `ControlsUi/` supprimé ; `verify_controls_simulator.gd` et `verify_tires_ui.gd` supprimés. `verify_imola_stage.gd` et `verify_dashboard_display.gd` passent désormais par `ControlsHost` → `GameHost`. Natif : commandes composées par l'hôte. À contrôler en jeu : télémétrie FFB (seuil « périmé » 0,25 s).
- Prompt 20 : page Retour de force (`FeedbackPage`, 3e page) ; `Leave()` coupe le test d'effet au changement de page. Essai Moza R12 validé par l'utilisateur.
- Prompt 19 : page Commandes en 4 onglets (`ControlsPage`) et `CapturePanel` dans `RacingGame.Launcher` ; pages rafraîchies par `HostControls.Revision` et `Tick`. Scénarios `contrôles|frontière|architecture` et `dotnet build RacingGame.sln` à lancer en fin de plan ; launcher à ouvrir une fois. Zones mortes sans borne côté launcher (refus affichés via `Messages`).
- Prompt 18 : `OptionReader(IOptionCatalog, groupes)` lit le catalogue (relu à chaque `Revision` ou `IsReadOnly`) ; `LauncherModel` porte réglages, moteur et touches tenues ; `LauncherSettings` lit `<UserDataRoot>/launcher/launcher-settings.json`. Page Partie : lancement, grisage en lecture seule, Maj+Échap à vérifier à l'écran. Pages Commandes et Retour de force à ajouter (prompts 19, 20).
- Prompt 17 : projet `RacingGame.Launcher` (Avalonia 12.2.1 épinglé) dans `RacingGame.sln` ; non chargé par `Assembly.Load` ni contrôlé en AOT dans « architecture ». Fenêtre à ouvrir à la validation finale.
- Prompt 16 : 20 scripts `tools/*.gd` passent par `SessionSetup` (via `Verify.start`) ; `VehicleSelectionMenu` retiré ; `verify_controls_ui.gd` et `verify_ffb_ui.gd` supprimés. À exécuter en fin de plan : `verify_fuel_menu` (météo non exposée), `verify_stage_replay`, `session.compound` « wet ».
- Prompt 15 : le jeu n'a plus de menu ; la scène principale démarre `--session` ou `SessionRequest.LoadLast`. `Assembly/SessionSetup.cs` est le seul lecteur du catalogue côté client (`SetOption`, `GetOptionValue`, `StartSession`, `StartReplay`, `Status`). Essai validé par l'utilisateur. Non suivis : `.import` et deux `.uid` hors prompt.
- Prompt 14 : `HostOptions.Audio` (`HostAudio` None/Fmod) fait créer `FmodCoreAudioBackend` par `GameHost.CreateAudioBackend`. `Host` référence `Audio.Fmod` ; le client ne référence plus `Audio`. Son (moteur, vibreurs, essuie-glaces) à vérifier au prompt 15. Scénarios architecture, frontière, natif et audio non exécutés ; client Godot non compilé.
- Prompt 13 : scénarios « contrôles : télémétrie FFB », « contrôles : présentation » et « frontière : champs consommés » jamais exécutés. `ForceFeedbackPanel` garde `ControlsHost`/`Runtime` jusqu'au prompt 21 ; `ControlsScreen.Preview` lit encore l'ancien état de vitesse. Écart préexistant corrigé : `RequireSize<FrameView>` 19512 → 19588.

## Prompts

- [Prompt 01 — Scénarios « options : » et surfaces vides](prompt-01.md) — Fait
- [Prompt 02 — Scénarios « pause : », « contrôles : », entrées et surfaces vides](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Dossier utilisateur et contenu hors moteur](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Catalogue : partie, météo, rendu, simulation](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Catalogue : voiture, vue, commandes, retour de force](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Requête de session, verrou et lancement](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Entrées transmises et clavier composé par l'hôte](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Pause autonome et reprise en deux temps](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Touches du rejeu et de la caméra libre dans l'hôte](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Commandes dans l'hôte : périphériques, profils, liaisons](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Commandes dans l'hôte : capture, calibration, assistant](prompt-11.md) — Fait — dépend de 10
- [Prompt 12 — Retour de force : réglage au volant et test d'effet](prompt-12.md) — Fait — dépend de 11
- [Prompt 13 — Lectures de présentation et télémétrie FFB](prompt-13.md) — Fait — dépend de 12
- [Prompt 14 — FMOD composé par l'hôte](prompt-14.md) — Fait — dépend de 13
- [Prompt 15 — Godot : démarrage sans menu](prompt-15.md) — Fait — dépend de 14 — essai en jeu
- [Prompt 16 — Scripts Godot sur SessionSetup et retrait de l'ancien menu](prompt-16.md) — Fait — dépend de 15
- [Prompt 17 — Projet launcher et règles](prompt-17.md) — Fait — dépend de 16
- [Prompt 18 — Launcher : page Partie et lancement](prompt-18.md) — Fait — dépend de 17
- [Prompt 19 — Launcher : page Commandes](prompt-19.md) — Fait — dépend de 18
- [Prompt 20 — Launcher : page Retour de force](prompt-20.md) — Fait — dépend de 19 — essai en jeu
- [Prompt 21 — Godot réduit à l'image](prompt-21.md) — Fait — dépend de 20
- [Prompt 22 — Revue du diff](prompt-22.md) — Fait — dépend de 21
- [Prompt 23 — Documentation et contraintes d'architecture](prompt-23.md) — Fait — dépend de 22
- [Prompt 24 — Finalisation](prompt-24.md) — Fait — dépend de 23 — essai en jeu (validation complète non relancée, décision de l'utilisateur)
