# Chantier « Pause dans le launcher » — index

Orchestrateur : Haiku, thinking low

Objectif : en partie, Échap ou le bouton « réglages FFB » du volant fait passer le launcher devant le jeu ; les options s'y règlent à distance, appliquées par le jeu, puis « Reprendre » rend la main avec le décompte. Suites : plans 44 (Unreal), 45 (rangement).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 43-pause-launcher

## Règles communes

- Préalable : plan 25 fusionné dans `main` ; branche `feature/pause-launcher` tirée de `main` à jour. Noms de l'hôte : ceux du contrat, jamais réinventés.
- Le jeu reste seul écrivain de ses réglages et seul à tenir le volant ; le launcher règle par `set` ; lien, pause et séquence de fenêtre sont dans `Host`, jamais dans le launcher ni dans le client.
- Scénarios écrits d'abord (prompt 02) : valeurs attendues et seuils intouchables ; un prompt d'implémentation peut corriger la mécanique d'un scénario (préparation, délai, ordre d'appel) qui contredit le contrat, et le dit dans son compte rendu.
- Porte d'essai (prompts marqués « essai en jeu ») : le sous-agent prépare l'essai puis rend `Bloqué (information manquante : essai — commandes et attendus)` sans commit ; relancé avec la réponse de l'utilisateur, il corrige ou conclut. Prompt 01 en échec : le plan s'arrête.
- Validation : scénarios ciblés de chaque prompt ; prompt 01 validé par son essai, sans scénario ni commit.

## Contrats figés

- [contrat-lien.md](contrat-lien.md) : tube et messages, types, premier plan, pause liée, côté launcher, scénarios « lien : ».

## Acquis

- Prompt 01 : essai confirmé par l'utilisateur avec le **passage direct** : le processus qui tient le premier plan y met lui-même la fenêtre de l'autre (`SetForegroundWindow` sur la poignée échangée dans `hello`/`welcome`), le jeu à Échap avant `paused`, le launcher à « Reprendre » avant `resume`.
- Prompt 01 : Godot en `--fullscreen` ; fenêtre du launcher en `FullScreen` dès le lancement, laissée derrière le jeu, jamais réduite ni `Topmost`. Contrat et prompt 05 mis à jour en conséquence.
- Prompt 01 : écartés, ne pas y revenir : `AllowSetForegroundWindow` puis `Activate()` (échoue au premier Échap), `SW_RESTORE`, `Hide()`, `AttachThreadInput`, `Topmost` sans activation, Godot fenêtré sans bordure.
- Prompt 02 : surfaces du contrat déclarées (stubs) et 8 scénarios « lien : » dans `LinkScenarios.cs` ; 7 rouges par `NotImplementedException`, « autonome » déjà vert.
- Prompt 02 : signatures à garder aux prompts 03 à 05 : `LauncherLink.Create(name, window)`, `GameLink.TryConnect(name, engine, window, timeoutMs)`, `Update()` et `TryRead(out ILinkMessage)` des deux côtés, `RemoteOptionCatalog(LauncherLink)` avec `Accept`, `LinkProtocol.Serialize/Parse`, messages en records internes (`HelloMessage`…`QuitMessage`, `WireOption`).
- Prompt 02 : `PauseScenarios.Rig(replay, linkName)` sert aux scénarios liés ; « 0 octet par Tick » mesuré en `PausedInLauncher`.
- Prompt 03 : `LinkEndpoint` (base commune de `LauncherLink` et `GameLink`) porte lecture de fond, `Update`/`TryRead` et `Send` ; `GameHost.Link.cs` : connexion dans `Start`, `PumpLink` dans `Tick` (applique `set`, renvoie `setResult` puis `state`).
- Prompt 03 : écart au contrat : pas de table statique de descripteurs, `StateMessage.Descriptors` (optionnel) les transporte ; ajouts `GameLink.Welcomed` et paramètre `log` sur `Create` / `TryConnect`.
- Prompt 03 : `PumpLink` ignore encore `resume`, `restart`, `quit`, et `ended` n'est pas envoyé dans `Dispose` : à faire au prompt 04.
- Prompt 04 : `PausedInLauncher` = drapeau `_pausedInLauncher` posé sur la raison `User`, retombé en `Paused` quand le lien n'est plus utilisable (vérifié à chaque `PumpLink`) ; `TryPauseInLauncher(page)` partagé par Échap et `FfbSettings`, avec `WindowFocus.BringToFront` avant `paused`.
- Prompt 04 : sans lien utilisable, en rejeu ou en édition : comportement du plan 25. `ended` part dans `DisposeCore` ; `--link <nom>` lu dans `RacingGameRoot.ReadLinkName` ; bandeau dans `MinimalHud.Fault.cs`.
- Prompt 04 : à vérifier en jeu (prompt 05 ou 08) : `restart` rejoue `QueueReset` puis le décompte, `quit` sort par `QuitRequested`.
- Prompt 05 : `EngineSession` porte toute la séquence : lien créé seulement si les arguments contiennent `{link}`, `Resume`/`Restart` appellent `BringToFront(GameWindow)` avant l'envoi, `Quit` rend `Ready` à la sortie ou après 10 s, `NewSession` relance dès `Ready` ; hors lien ou lien rompu, `Options` est un `ReadOnlyOptionCatalog`.
- Prompt 05 : fenêtre du launcher en `FullScreen` dès que `State` n'est plus `Ready`, état d'avant rendu au retour en `Ready` ; pages reliées par `BindOptions` ; arguments Godot par défaut : `--path <client> --fullscreen -- --session {session} --link {link}`.
- Prompt 05 : essai en jeu validé par l'utilisateur. Limite connue, hors plan : des réglages du launcher déjà enregistrés gardent leurs anciens chemins et arguments (sans `{link}` : partie non liée).
- Prompt 06 : revue du diff sans écart à corriger, aucun commit ; build de la solution, `publish-host` et scénarios lien, pause, options, frontière, architecture verts.
- Prompt 06 : limite connue, hors plan : à l'expiration des 10 s de `Quit`, `EngineSession` libère le processus sans le tuer.
- Prompt 07 : lien, pause liée et `EngineSession` documentés dans les README de Host, Launcher, Client (créé) et Physics.Headless, `ARCHITECTURE.md`, `portage-moteur.md`, `force-feedback.md` et le README racine ; `check_docs` sans erreur.
- Prompt 07 : reste hors plan : section « Règles » d'`ARCHITECTURE.md` à découper (1187 mots, avertissement préexistant aggravé).
- Prompt 08 : essai final validé par l'utilisateur (depuis le launcher, puis Godot seul : pause autonome du plan 25) ; plan archivé.
- Prompt 08 : écart : suite headless complète, `verify-quick` complet, `publish-host` et build Unreal non relancés, décision de l'utilisateur.

## Prompts

- [Prompt 01 — Essai matériel : premier plan et retour](prompt-01.md) — Fait — essai en jeu
- [Prompt 02 — Scénarios « lien : » et surfaces vides](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Lien : tube, messages et options à distance](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Pause liée dans l'hôte](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Launcher : pause en jeu](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Revue du diff](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Documentation](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Finalisation](prompt-08.md) — Fait — dépend de 07 — essai en jeu
