# Contrat — documentation et contraintes d'architecture

Lu par le prompt 23. Objectif : à la fin du plan, aucun document ni règle ne décrit l'ancien état (menu Godot, écran des commandes Godot, panneau de réglages FFB, touches décidées par le client, FMOD injecté par le client, cliquet de frontière). Les chemins ne changent pas dans ce plan (plan 45). Lire chaque document par titres (grep), puis la section utile.

## Règles d'architecture (`docs/ARCHITECTURE.md`) et leurs contrôles

Chaque règle écrite renvoie au scénario qui la vérifie (« vérifié : … ») ; une règle sans contrôle possible est écrite comme telle.

| Règle | Contrôle |
|---|---|
| Table « Modules » : `Launcher` → `Host` ; `Host` → … + `Audio.Fmod` ; `Host.Native` → `Host` seul ; `Client` → `Host` seul | `ArchitectureScenarios.Graph` |
| Les clients affichent et transmettent : ni menu, ni écran de réglage, ni décision sur une touche, ni audio, ni écriture de réglages, ni composition | nouveau scénario « frontière : client image seule » : dans `src/RacingGame.Client`, hors `Controls/ControlsHost.cs`, aucun jeton `InputEventKey`, `InputEventMouse`, `PhysicalKeycode`, `Input.IsPhysicalKeyPressed`, `Input.IsKeyPressed` ; nulle part `AtomicJsonFile`, `SettingsFile`, `FmodCoreAudioBackend`, `OptionCatalog` hors `Assembly/SessionSetup.cs` |
| Frontière stricte pour tous les projets du cœur, sans liste tolérée | « frontière : accès directs » sans `frontiere-acces.txt` (fichier supprimé, lecture retirée) ; « frontière : références du client » = `RacingGame.Host` |
| Surface de l'hôte sans type du cœur, sans exception | « frontière : surface de l'hôte » sans `Plan23` |
| Launcher : `Host` seul, NuGet `Avalonia*` seulement, ni code natif ni lancement de processus | « frontière : launcher », « architecture » (NuGet) |
| Le jeu est seul écrivain des réglages de son moteur tant qu'il tourne ; un dossier par moteur | « options : verrou », « options : lecture seule », « options : dossier utilisateur » |
| Un seul appelant de `RealtimePhysicsLoop.SetPaused` | « pause : arbitre » ; contrôle ajouté à « architecture » : un seul fichier de `src/` hors `RacingGame.Session` contient `.SetPaused(` |
| Le volant n'est jamais ouvert par deux processus | « contrôles : suspension » |

Retirer : « `Host` ne référence pas `Audio.Fmod` (backend FMOD injecté par le client) », « cliquet », « `HostControls` à venir », « plan 22 : … Client référence encore … ». Mettre à jour « Frontière client » (~46 : entrées transmises, contrat-frontiere.md), « Flux d'une commande » (touche transmise, décidée par l'hôte), « Chemins de présentation » (télémétrie FFB, pause), « Points d'extension » (ajouter une option = un descripteur ; un autre moteur = image et transmission des entrées), « Couplages à surveiller ».

## Documents à mettre à jour

- `AGENTS.md` : « Client : aucune lecture hors de `RacingGame.Host` » devient strict et vérifié ; la mention du plan 22 et du contrat de frontière pointe `docs/ARCHITECTURE.md`. `CLAUDE.md` : rien.
- `README.md` (racine) : lancement par le launcher (`dotnet run --project src/RacingGame.Launcher`), jeu seul (dernière partie, Échap, Maj+Échap), réglage du FFB en roulant.
- `docs/ARCHITECTURE-GLOBALE.md` : schémas (deux processus), composants (Launcher, Host, client), « Par où commencer ».
- `docs/portage-moteur.md` : « 1. Ce qui se réutilise » (tout sauf l'image et la transmission des entrées), « 5. Points ouverts ».
- `docs/force-feedback.md` : réglages dans le launcher, test d'effet, actions de réglage au volant, rampe et décompte de reprise. `docs/replay.md` : touches du rejeu décidées par l'hôte. `docs/CONTRIBUTING.md`, `docs/regles-agents.md` : ce qui cite le menu ou l'écran des commandes.
- README de modules : `src/RacingGame.Host/README.md` (options, `HostUserData`, `HostControls`, `EngineSession`, pause, entrées transmises, FMOD, dossiers), `src/RacingGame.Launcher/README.md` (nouveau : rôle, pages, lancement, réglages, lecture seule), `src/RacingGame.Controls/README.md`, `src/RacingGame.Audio/README.md` (FMOD composé par l'hôte), `src/RacingGame.Physics.Headless/README.md` et `CATALOGUE.md` (préfixes « options : », « pause : », « contrôles : »), README du client Godot (ex-`ControlsUi/README.md` et `controls.md` supprimés au prompt 21), `tools/README.md` (scripts supprimés ou migrés).
- Mémoire de l'utilisateur : hors périmètre (pas de fichier du dépôt).

## Contrôles de fin de prompt

- `python -I tools/check_docs.py` sans erreur ; `check_docs_exceptions.txt` sans exception devenue inutile.
- Recherche sans résultat hors `docs/plans/` : `VehicleSelectionMenu`, `ControlsScreen`, `ForceFeedbackPanel` (le HUD restant s'appelle `FfbTelemetryHud`), `frontiere-acces`, `ToggleFfbPanel` (hors l'énumération), « plan 23 ».
