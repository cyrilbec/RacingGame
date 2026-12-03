# Contrat — documentation et contraintes d'architecture

Lu par le prompt 27. Objectif : à la fin du plan, aucun document ni règle ne décrit l'ancien état (menus Godot, écran des commandes Godot, clavier transmis par le moteur, FMOD injecté par le client, contenu dans le projet Godot, cliquet de frontière, anciens chemins). Lire chaque document par titres (grep), puis la section utile.

## Règles d'architecture (`docs/ARCHITECTURE.md`) et leurs contrôles

Chaque règle écrite renvoie au scénario qui la vérifie (« vérifié : … ») ; une règle sans contrôle possible est écrite comme telle.

| Règle | Contrôle |
|---|---|
| Table « Modules » : `Launcher` → `Host` ; `Host` → … + `Audio.Fmod` ; `Host.Native` → `Host` seul ; `Client.Godot` → `Host` seul ; `Physics.Headless` à jour | `ArchitectureScenarios.Graph` |
| Les clients ne font que l'image : ni menu, ni lecture d'entrée, ni audio, ni écriture de réglages, ni composition | nouveau scénario « frontière : client image seule » : dans `src/clients/RacingGame.Client.Godot` aucun jeton `AtomicJsonFile`, `SettingsFile`, `FileAccess.Open(` en écriture vers le dossier utilisateur, `Input.IsPhysicalKeyPressed`, `NotifyKeyPress`, `OptionCatalog` hors `SessionSetup`, `FmodCoreAudioBackend` ; dans `src/clients/RacingGame.Client.Unreal/Source` aucun `GetAsyncKeyState`, `rg_host_notify_key`, `rg_host_set_focused`, `FMOD` |
| Frontière stricte pour tous les projets du cœur, sans liste tolérée | « frontière : accès directs » sans `frontiere-acces.txt` (fichier supprimé, lecture retirée) ; « frontière : références du client » = `RacingGame.Host` |
| Surface de l'hôte sans type du cœur, sans exception | « frontière : surface de l'hôte » sans `Plan23` |
| Launcher : `Host` seul, NuGet `Avalonia*` seulement, pas de `DllImport` | « frontière : launcher », « architecture » (NuGet) |
| Code natif : `Session`, `Audio.Fmod`, `Controls.DirectInput` (dont `WindowFocus`, `KeyboardPoller`) | `ArchitectureScenarios` (`NativeCallers`) |
| Un écrivain de réglages à la fois (verrou passé), un dossier par moteur | « options : verrou passé », « options : dossier utilisateur » |
| Lien jeu ↔ launcher : tube, protocole versionné, mode autonome | « lien : … » |
| Contenu commun dans `content/`, jamais dans un projet de client | nouveau contrôle « architecture » : aucun `vehicle.json` ni `stage.json` sous `src/` (hors jonctions ignorées) |

Retirer : « `Host` ne référence pas `Audio.Fmod` (backend FMOD injecté par le client) », « cliquet », « `HostControls` à venir », « plan 22 : … Client référence encore … ». Mettre à jour « Flux d'une commande » (clavier lu par l'hôte), « Threads » (tâche de lecture du tube, file vers le thread principal), « Chemins de présentation », « Points d'extension » (ajouter une option = un descripteur ; un autre moteur = image seule, contrat de `FrameView`), « Couplages à surveiller ».

## Documents à mettre à jour

- `AGENTS.md` : « Lecture » (`src/` : projets `RacingGame.*` et `src/clients/`, `content/`), « Client : aucune lecture hors de `RacingGame.Host` » (désormais vérifié strictement), chemins d'outils (`tools/godot/`), `verify-quick -Client`. `CLAUDE.md` : rien sauf chemin cité.
- `README.md` (racine) : lancement par le launcher, jeu seul (dernière partie, Échap, Maj+Échap), arborescence, `content/`.
- `docs/ARCHITECTURE-GLOBALE.md` : schémas global et des modules (deux processus, lien), description des composants (Launcher, Host, clients image seule), « Les données du jeu » (`content/`), « Outils et validation », « Par où commencer ».
- `docs/portage-moteur.md` : « 1. Ce qui se réutilise » (tout sauf l'image), « 3. Intégration Unreal (état réel) » (API 2, `-session=`, `-link=`, clavier et FMOD dans l'hôte, mode d'affichage), « 5. Points ouverts » (retirer ce qui est fait).
- `docs/CONTRIBUTING.md`, `docs/force-feedback.md` (réglages dans le launcher, test d'effet), `docs/replay.md`, `docs/import-circuit-assetto-corsa.md`, `docs/integration-circuit-toolkit.md`, `docs/PHYSICS.md`, `docs/aerodynamics.md`, `docs/tire-model.md`, `docs/vehicle-calibration.md`, `docs/degats.md`, `docs/regles-agents.md` : chemins (`content/`, `tools/godot/`, `src/clients/…`).
- README de modules : `src/RacingGame.Host/README.md` (options, lien, pause, `HostControls`, clavier, FMOD, dossiers), `src/RacingGame.Host.Native/README.md` s'il existe (sinon section du README de `Host`), `src/RacingGame.Launcher/README.md` (nouveau : rôle, pages, lancement, pause, réglages, lecture seule), `src/RacingGame.Controls/README.md` et `src/RacingGame.Controls.DirectInput/README.md` (`KeyboardPoller`, `WindowFocus`), `src/RacingGame.Audio/README.md` (FMOD composé par l'hôte), `src/RacingGame.Physics.Headless/README.md` et `CATALOGUE.md` (nouveaux préfixes « lien : », « entrées : », « contrôles : », « options : »), README du client Godot (ex-`ControlsUi/README.md` supprimé ; `controls.md` déplacé vers la documentation du launcher ou supprimé), `src/clients/RacingGame.Client.Unreal/README.md`, `content/*/README.md` (chemins), `tools/README.md`, `tools/native/README.md`, `tools/assetto_corsa/README.md`, `tools/road_uv/README.md`.
- Mémoire de l'utilisateur : hors périmètre (pas de fichier du dépôt).

## Contrôles de fin de prompt

- `python -I tools/check_docs.py` sans erreur ; `check_docs_exceptions.txt` sans exception devenue inutile.
- Recherche sans résultat hors `docs/plans/archives/` et historique explicite : `src/RacingGame.Client/`, `src/RacingGame.Unreal/`, `VehicleSelectionMenu`, `ControlsScreen`, `ForceFeedbackPanel`, `frontiere-acces`, `user://` comme dossier de réglages, `rg_host_notify_key`, `rg_host_set_focused`, « plan 23 ».
