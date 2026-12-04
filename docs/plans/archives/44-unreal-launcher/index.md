# Chantier « Unreal lancé par le launcher » — index

Orchestrateur : Haiku, thinking low

Objectif : le client Unreal démarre la partie préparée par le launcher, sur son propre dossier de réglages amorcé par les commandes de Godot, avec les mêmes touches physiques, la même pause et le même lien que Godot ; API C version 2. Suite : plan 45 (rangement).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 44-unreal-launcher

## Règles communes

- Préalable : plans 25 et 43 fusionnés dans `main` ; branche `feature/unreal-launcher` tirée de `main` à jour ; Unreal 5.5 ou plus trouvé par `tools/unreal/find-unreal.ps1` pour les prompts 04, 05 et 09.
- `Host.Native` traduit des options, le client Unreal transmet et affiche : toute règle (partie, dossier, verrou, lien, pause, sens d'une touche) reste dans `Host`. Noms : ceux du contrat.
- Scénarios écrits d'abord (prompt 01) : valeurs attendues et seuils intouchables ; un prompt d'implémentation peut corriger la mécanique d'un scénario qui contredit le contrat, et le dit dans son compte rendu.
- Porte d'essai (prompts marqués « essai en jeu ») : le sous-agent prépare l'essai puis rend `Bloqué (information manquante : essai — commandes et attendus)` sans commit ; relancé avec la réponse de l'utilisateur, il corrige ou conclut.
- Validation : exception au règlement de `AGENTS.md` : prompts 04 et 05 validés par `tools/unreal/build.ps1` et `test.ps1` ; une seule instance d'Unreal ou de Godot à la fois, sauf l'essai du prompt 09.

## Contrats figés

- [contrat-natif.md](contrat-natif.md) : `rg_host.h` version 2, touches par positions physiques, client Unreal, moteur Unreal du launcher, scénarios.

## Acquis

- Prompt 01 : `EngineLaunch` est dans `src/RacingGame.Host/Session/EngineSession.cs` ; surcharge de test `FindUnrealEditor(string? unrealVariable, IReadOnlyList<string> epicGamesRoots)` ; exports C# `Exports.SessionResolve`, `NotifyPointer`, `RenderQuality`, `DisplayMode` (stubs `RG_E_INTERNAL`) ; champs `RgHostOptions.OwnsUserData`, `SessionPath`, `LinkName`.
- Prompt 01 : 6 scénarios `natif :` dans `NativeHostScenarios.Api2.cs` et `options : moteur Unreal`, rouges par leur attendu (étapes suivantes seulement compilées) ; `rg_win_keys.h` doit avoir des entrées `{0xCODE, RG_KEY_X}` (regex), `rg_host.h` des `#define` à valeur entière avec 17 lignes `RG_API`.
- Prompt 01 : le scénario `lien` lit le hello par un serveur de tube brut ; `Build(s, session, link)` doit mettre `-link="…"` entre guillemets ; « dossier et verrou » crée un hôte dans le dossier Godot réel tant que `user_data_dir` NULL n'est pas câblé.
- Prompt 02 : `NativeHost.Create` ne fait que traduire en `HostOptions` ; le choix de la partie est dans `NativeHost.Choose` (session_path, sinon dernière partie, sinon identifiants, un seul identifiant → -1), partagé avec `NativeHost.Resolve` (`rg_session_resolve`). `NativeHostOptions.VehicleId` et `StageId` sont nullables ; `rg_host.h` est en version 2 (104 octets, 17 exports dont `rg_diag_solver_hash`, constantes RG_*).
- Prompt 02 : `rg_host_render_quality` et `rg_host_display_mode` lisent `Host.Settings` à l'appel (donc le fichier de réglages) ; `rg_host_notify_pointer` refuse un `kind` hors de 0 à 5 par -1. Scénarios `lien` (tampon de tube 4096 octets, attente du premier `state`) et `souris` (60 images avant la caméra libre) corrigés dans leur mécanique.
- Prompt 02 : le client Unreal ne compile plus contre `rg_host.h` (attendu jusqu'au prompt 04) ; `rg_win_keys.h` et `rg_keys.h` (62 lignes au lieu de 66) restent à faire au prompt 03, seul rouge restant : `natif : positions physiques`.
- Prompt 03 : `rg_win_keys.h` a la table `{scan, RG_KEY_*}` (66 entrées, étendues `0xE000|code`, Shift/Ctrl/Alt = codes gauche), `rg_win_vk_from_key` (MapVirtualKeyW VSC_TO_VK_EX), `rg_win_vk_at(index)` et `rg_win_key_count` ; le client Unreal (prompt 05) doit les utiliser.
- Prompt 03 : `rg_win_key_from_vk` est supprimée, remplacée par `rg_win_key_from_lparam(LPARAM)` (balayage + bit étendu de WM_KEYDOWN) ; `rg_bench.cpp` adapté ; `rg_keys.h` a 66 lignes, tous les scénarios `natif :` sont verts.
- Prompt 04 : `URacingHostSubsystem::ResolveSession` et `FillOptions` (privé) portent `-session=`, `-link=` et les identifiants vides → NULL. `owns_user_data` = 1 seulement avec une fenêtre. `GetStatusMessage` / `SetStatusMessage` alimentent le HUD (contenu non importé, verrou refusé). `ApplyDisplaySettings()` est appelée par `ARacingGameMode::StartPlay` après `StartHost`.
- Prompt 04 : les tests Unreal passent leurs identifiants par `Tests/HostTestSettings.h` (`FScopedHostSettings`, dossier temporaire) ; 3 tests verts (Lifecycle, Alignment, SessionPath). `Content/` est ignoré par git : `import-content.ps1` est un préalable local à `RacingGame.Host.Alignment` (déjà lancé dans ce worktree).
- Prompt 04 : `RacingKeyboard.cpp` déjà adapté à `rg_win_keys.h` (`PollPressed` lit `rg_win_vk_at(i)`) pour compiler ; le reste du prompt 05 (souris, événements, HUD de pause) n'est pas fait. Fenêtre, verrou, `OpenLevel` et affichage non contrôlés en jeu.
- Prompt 05 : `RacingKeyboard` met en cache les codes virtuels (`rg_win_vk_at`), recalculés sur changement de `GetKeyboardLayout(0)` (contrôle 1 fois par seconde). `URacingHostSubsystem` expose `NotifyPointer`, `GetLastView`, `GetNotice` (2 s). `TickHost` gère `QUIT_REQUESTED` (`RequestExit`) et `NOTICE`.
- Prompt 05 : la souris (delta, molette, fronts droit/milieu) est transmise dans `ARacingCarPawn::Tick` sous focus, et `ARacingHud` affiche notice, pause, décompte et pause launcher. Essai en jeu validé par l'utilisateur (911 Cup, Imola) : sortie propre, physique ~1000 Hz, ~180 images/s ; `bThrottleCPUWhenNotForeground` inchangé.
- Prompt 05 : avertissement au démarrage sous Unreal, non traité : « FMOD Core audio is unavailable; continuing silently: getSoftwareFormat failed: ERR_INVALID_HANDLE ».
- Prompt 06 : `FindUnrealEditor` (variable prioritaire sans contrôle de version, sinon plus haute UE_5.x ≥ 5.5 sous les racines Epic) ; `Build(s, session, link)` met `{link}` entre guillemets, y compris pour Godot ; `LinkScenarios.cs` lit le nom du tube avec `Trim` des guillemets.
- Prompt 06 : `LauncherSettings.Load` ajoute l'entrée Unreal (`DevelopmentUnreal`, champs vides si éditeur introuvable, recalculée tant que l'exécutable est vide) ; entrée Godot intacte ; le launcher bascule de moteur par `LauncherModel.OpenEngine` (ComboBox inactif en partie).
- Prompt 06 : partie Unreal lancée depuis le launcher non essayée (reste à faire au prompt 09).
- Prompt 07 : revue du diff sans défaut de frontière ; `ApplyDisplaySettings` borne la qualité par `RG_QUALITY_LOW` et `RG_QUALITY_ULTRA` ; `build-bench.ps1` corrigé (chemin vswhere), `run-bench.ps1` : empreintes JIT = AOT.
- Prompt 07 : à surveiller en finalisation : « natif : empreinte du solveur » a échoué une fois au premier `run-bench.ps1` (cause non identifiée), puis réussi seul et dans `run-bench.ps1` relancé, sans modification.
- Prompt 07 : non traité, HUD Unreal : une `FString` copiée par image pendant notice ou pause (sans effet mesurable).
- Prompt 08 : docs mises à jour (portage-moteur §3-4, ARCHITECTURE, Host README « Racine native », README Unreal et Launcher, scénarios natif dans Physics.Headless README, tools/native README, README racine) ; dossier Unreal = `%APPDATA%\RacingGame\unreal`.
- Prompt 08 : README Unreal corrigé (`UserDataDir` est vide dans `DefaultGame.ini`, la mention `Saved/RacingHost` était fausse) ; la phrase d'accès exclusif au volant a été retirée, aucun code ne la confirme.
- Prompt 08 : avertissement de `check_docs.py` restant, ARCHITECTURE « Règles » 1212 mots (préexistant, hors périmètre).
- Prompt 09 : validation complète (suite headless complète, `verify-quick`) non relancée, décision de l'utilisateur. Contrôles faits après fusion de `main` dans la branche (`77bd42d`) : scénarios ciblés (`natif :`, options, launcher, frontière, architecture, lien, crissement) 71 verts, 1 rouge préexistant sur `main` (architecture : `VehiclePackageDefinition.cs` 501 lignes > 500, non corrigé) ; `publish-host.ps1` 17 exports ; build Unreal réussi, 3 tests Unreal verts.
- Prompt 09 : essai en jeu depuis le launcher (moteur Unreal, Imola) validé par l'utilisateur, sans détail par geste. Un véhicule non importé dans Unreal donne un monde sans piste ni voiture avec le message « Contenu non importé » ; `tools/unreal/import-content.ps1 -Vehicle <id>` le règle (911 GT3 R importée pendant l'essai, Mercedes-AMG GT3 et Sebring non importés).
- Prompt 09 : restes : avertissement FMOD au démarrage sous Unreal ; `Content/` et le build Unreal ne sont pas suivis par git, à refaire dans le dépôt principal après fusion (`publish-host.ps1`, `tools/unreal/build.ps1`, `import-content.ps1`).

## Prompts

- [Prompt 01 — Scénarios « natif : » de l'API 2 et surfaces vides](prompt-01.md) — Fait
- [Prompt 02 — API C version 2 : requête, verrou, lien, souris, affichage](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Clavier par positions physiques](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Unreal : démarrage par requête de session](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Unreal : clavier, souris, pause et sortie](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Launcher : moteur Unreal](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Revue du diff](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Documentation](prompt-08.md) — Fait — dépend de 07
- [Prompt 09 — Finalisation](prompt-09.md) — Fait — dépend de 08 — essai en jeu
