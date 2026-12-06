# Chantier « host-contract » — index

Orchestrateur : Haiku, thinking low

Objectif : Godot et Unreal ne voient l'hôte que par `RacingGame.Host.Contract` (données et interfaces) ; toute entorse devient impossible à compiler, et un scénario échoue si un client ou l'adaptateur natif référence autre chose.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 77-host-contract

## Règles communes

- Démarre après l'intégration des plans 71, 73, 74, 75 et 76 dans la branche de campagne (rebase au prompt 01), avant le plan 72. Ni version d'API ni export nouveau : l'ABI C, `FrameView` et les empreintes ne changent pas ; une disposition qui bouge est un `Bloqué (décision : disposition <type>)`.
- Contrat sans logique ni référence au cœur ; clients et adaptateur ne référencent que lui ; interfaces appelées une fois par image, vues par `ref`, 0 octet par `Tick` ([contrat-regles.md](contrat-regles.md)). Aucun test Godot ni Unreal : builds de csproj et `tools/unreal/build.ps1` seulement ; essais dans « Essai final ».
- Les scénarios du prompt 02 ne sont pas affaiblis ; ils passent au vert aux prompts 08 (interfaces), 13 (clients) et 14 (adaptateur). Seules les retouches de tables listées au prompt 13 sont admises.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; banc à la fin du prompt 08 (`exclusif machine`) ; suite complète, banc et `verify-quick.ps1 -HeadlessOnly` au prompt 16 seulement.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle, 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 73 après 71 ; 74 et 75 après 73 ; 76 après 71 et 73 (idéalement 74 et 75) ; 77 après 71, 73, 74, 75 et 76 ; 72 en dernier (il contrôle aussi le contrat et le client de référence).
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; les plans 70, 72, 73, 75 et 77 n'en changent pas ; le plan 76 prend la suivante libre (v17 attendue) une seule fois. Le plan 77 n'en réserve aucune.
- « Branche de campagne » : la branche d'intégration où les plans de la campagne s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version se vérifie sur elle.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot, launcher : passé au contrat après la recette.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.

## Contrats figés

- [contrat-regles.md](contrat-regles.md) : contenu autorisé du contrat, interfaces, références autorisées par projet, exceptions, scénarios.
- [contrat-interfaces.md](contrat-interfaces.md) : interfaces proposées (création, session, réglages, rejeu, présentation) ; corrigé par l'inventaire.
- [contrat-inventaire.md](contrat-inventaire.md) : types et membres de l'hôte appelés par Godot et l'adaptateur, devenir, fuites, risques (écrit au prompt 01).
- [contrat-preuves.md](contrat-preuves.md) : preuves par critère et « Essai final ».

## Acquis

- Prompt 01 : inventaire mesuré (251 types : 120 D, 11 I, 18 S, 102 H ; membres, fuites, risques) dans contrat-inventaire.md.
- Prompt 02 : cinq scénarios « contrat d'hôte » écrits (non lancés : mode rapide), enregistrés dans Program.cs.
- Prompt 03 : projet RacingGame.Host.Contract créé ; vues (FrameView*), SessionInfo, SceneInfo, VehicleConfigurationInfo (données), HostEvent/Utf8Text, SkidPointView, HostFfbPoint, HostPointerEvent et HostPauseState déplacés ; DashboardSignalIds reste dans l'hôte (Physics) ; constantes de pages copiées. Builds Host, Native, Godot, Headless, Launcher OK.
- Prompt 04 : commandes, options, réglages (vues), rejeu, catalogues, énumérations, données de présentation et du pare-brise déplacés dans le contrat ; HostLaunch, SessionStart, IContentSource créés ; HostOptionsMapping dans l'hôte (égalité des champs non testée : mode rapide) ; HostConditions.ToReplay devient une extension de l'hôte. Décision : IContentSource est la seule interface implémentée par un client.
- Prompt 05 : IGameSession, IHostBuffers, IWindscreenBuffer, IHostEvents créées et implémentées (GameHost, HostBuffers, WindscreenBuffer, HostEvents) ; clients non rebranchés ; scénarios non lancés.
- Prompt 06 : IHostCommands et IHostSimulatedControls créées et implémentées (dans le lot du prompt 05) ; IHostControls non créée (aucun appel client, décision dans contrat-interfaces.md).
- Prompt 07 : IHostSettings, IHostCatalog, IHostFactory, IHostServices (CreateSession + callbacks HostCallbacks), IContentSource (SceneExists, Warn) ; HostFactory, HostServices, HostCatalog sealed dans l'hôte ; VehicleChanged remplacé par IHostSettings.VehicleRevision (le client relit par image, prompt 11) ; Replays/UserData/Presentation au prompt 08.
- Prompt 08 : IHostReplays, IHostUserData, IHostMenuOptions, IPresentationServices et interfaces par objet créées et implémentées (PresentationServices, HostReplayService, HostUserDataService) ; configuration des voyants en données du contrat (validation dans l'hôte) ; SceneConstants et HostBufferLimits ; banc NON lancé (suspendu par la consigne : non vérifié).
- Prompt 09 : RacingGame.Composition (HostComposer : IHostFactory, ajouté à la solution, au Graph d'architecture et à Headless) ; scénario « composition » et chargeur de test écrits (non lancés) ; à prévoir au prompt 13 : copie de RacingGame.Composition.dll et de l'hôte à côté de l'assembly du client Godot (le csproj du client ne les référence pas).
- Prompt 10 : Godot lot 1 : racine, rejeu, contrôles, caméra rebranchés sur IGameSession/IHostBuffers/IHostCommands/IHostEvents/IHostReplays ; ClientHost et HostComposerLoader (fabrique chargée par nom) ; SessionStart/HostLaunch remplacent HostOptions ; VehicleChanged remplacé par VehicleRevision lue par image ; Godot non lancé.
- Prompt 11 : Godot lot 2 : Assembly et Track rebranchés (GodotContentStore : IContentSource avec SceneExists/Warn, catalogues et réglages par IHostCatalog/IHostSettings, SessionSetup par IHostMenuOptions, SceneConstants, ScatterUnit/HashChunk/BuildVergeMap par IPresentationServices) ; Godot non lancé.
- Prompt 12 : Godot lot 3 : Vehicle et racine rebranchés sur les créations de IPresentationServices (keychain, driver, windowNet, windscreen, dashboard, wiper) ; conversions de repère par IPresentationServices ; Godot non lancé.
- Prompt 13 : csproj Godot sur Contract seul (cible CopyHostComposition) ; ExpectedReferences, Graph et surface élargie retouchés ; RacingGame.Client.Probe créé ; scénario « 0 octet par Tick » écrit (non lancé). ReadElsewhere/ZeroAllowed NON vidées : entrées permanentes sans plan résorbant, scénario « aucune exception sans plan » reste rouge (décision utilisateur requise).
- Prompt 14 : adaptateur natif sur le contrat seul : RacingGame.Composition.Native (module initializer, NativeAOT), IHostDescriptions, ToEngineDirection, publish-host renomme la DLL, smoke-host.py, scenario adaptateur natif (non lancés)
- Prompt 15 : revue du diff (mode rapide, sans test) : deplacements sans champ modifie, versions et en-tetes natifs inchanges, aucune reflexion cachee ; non corrige : tables ReadElsewhere/ZeroAllowed non vidées (sans plan qui les résorbe), 33 exports et non 31
- Prompt 16 : finalisation en mode rapide : docs ARCHITECTURE et AGENTS, builds Release (Composition.Native, Headless, Godot, Launcher) et check_plans ; suite, banc, smoke, Godot et Unreal non lances ; plan non archive

## Prompts

- [Prompt 01 — Inventaire mesuré et découpage du contrat](prompt-01.md) — Fait
- [Prompt 02 — Scénarios « contrat d'hôte » (en échec)](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Contrat : projet, vues, événements, session](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Contrat : commandes, réglages, rejeu, contenu, création](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Interfaces, lot A : session, image, événements](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Interfaces, lot B : commandes, entrées, contrôles](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Interfaces, lot C : réglages, catalogues, contenu, fabrique](prompt-07.md) — Fait — dépend de 06
- [Prompt 08 — Interfaces, lot D : rejeu, dossier utilisateur, présentation](prompt-08.md) — Fait — dépend de 07 — exclusif machine (banc)
- [Prompt 09 — Racine de composition et chargement](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Godot, lot 1 : racine, rejeu, contrôles, caméra](prompt-10.md) — Fait — dépend de 09 — essai en jeu
- [Prompt 11 — Godot, lot 2 : assemblage, piste, catalogues, réglages](prompt-11.md) — Fait — dépend de 10 — essai en jeu
- [Prompt 12 — Godot, lot 3 : véhicule, tableau de bord, pare-brise](prompt-12.md) — Fait — dépend de 11 — essai en jeu
- [Prompt 13 — Godot : référence unique au contrat, client factice](prompt-13.md) — Fait — dépend de 12 — essai en jeu
- [Prompt 14 — Adaptateur natif : scission et racine NativeAOT](prompt-14.md) — Fait — dépend de 13 — essai en jeu
- [Prompt 15 — Revue du diff de la branche](prompt-15.md) — Fait — dépend de 14
- [Prompt 16 — Finalisation](prompt-16.md) — Fait — dépend de 15 — exclusif machine (banc)
