# Contrat — projet launcher

Lu par les prompts 15, 16, 17, 18, 19. Le launcher est la seule interface du jeu : partie, options, commandes, retour de force, pause.

## Projet (prompt 15)

- `src/RacingGame.Launcher/RacingGame.Launcher.csproj` : `WinExe`, `net10.0` (hérité de `Directory.Build.props`), une seule `ProjectReference` : `RacingGame.Host`. `AvaloniaUseCompiledBindingsByDefault` vrai.
- Paquets : `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, version stable la plus récente (`dotnet package search Avalonia --exact-match`), épinglée exactement, identique pour les quatre. Aucun autre paquet (pas de boîte à outils MVVM).
- Ajouté à `RacingGame.sln`. Non référencé par `Physics.Headless`.
- `tools/rg-only-map.txt` : ligne `src/RacingGame.Launcher/**<TAB>frontière : launcher|architecture` avant `**/*.csproj`.

## Règles d'architecture (prompt 15)

- `ArchitectureScenarios.Graph` : `RacingGame.Launcher` → `RacingGame.Host`.
- NuGet : `PackageReference` permis seulement dans `RacingGame.Launcher`, noms commençant par `Avalonia` ; ailleurs, interdit comme avant.
- AOT : `RacingGame.Launcher` exclu du contrôle `IsAotCompatible` (application, comme le client Godot).
- Scénario « frontière : launcher » : aucun jeton `RacingGame.Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`, `Host.Native` dans `src/RacingGame.Launcher` (hors `obj/`, `bin/`), sans liste tolérée ; `ProjectReference` = `RacingGame.Host` seul. Le code natif (premier plan) passe par `Host` (contrat-lien.md), jamais par un `DllImport` du launcher.
- 500 lignes par fichier, `.axaml` compris. Modèles de vue écrits à la main (`INotifyPropertyChanged`), aucune règle métier : bornes, visibilité, unités viennent de `OptionCatalog` et `HostControls`.

## Fenêtre (prompts 16 à 19)

- `MainWindow`, thème Fluent sombre. En haut : choix du moteur (« Godot », « Unreal ») et état de la partie de ce moteur (« Prêt », « Partie en cours », « En pause »). À gauche, les pages :
  - **Partie** : groupes `session`, `weather`, `car`, `view`, `render`, `simulation` du catalogue (lecteur générique, contrat-options.md) ; bouton « Lancer » (hors partie) ;
  - **Commandes** : périphériques, profils, liaisons, capture, calibration (`HostControls`, contrat-controles.md) ;
  - **Retour de force** : groupe `ffb` du catalogue, état du volant, test d'effet (`HostControls`).
- En bas : chemin de l'exécutable du moteur (`TextBox` + « Parcourir »).
- Réglages du launcher : `<HostPaths.UserDataRoot()>/launcher/launcher-settings.json` : moteur choisi et un `EngineLaunchSettings` par moteur ; absent → défauts de développement (contrat-session.md) ; racine ou moteur introuvable → champs vides et « Lancer » inactif. Le launcher n'écrit rien d'autre hors du dossier du moteur affiché.
- Catalogue : `OptionCatalog.Open(new DirectoryHostContent(content, HostPaths.UserDataDirectory(engine), engine), owner: false)` ; `HostControls.Open` sur le même contenu (contrat-controles.md). Changer de moteur : `Flush`, ouverture du dossier de l'autre moteur.

## Lancer et pause (prompts 16 et 19)

- Lancer : `Flush`, `BuildRequest().Save(<UserData du moteur>/session-request.json)`, création du serveur de lien (`LauncherLink`, contrat-lien.md), `EngineLaunch.Build(…, sessionPath, link.Name)`, `Process.Start` (sans shell). Pendant la partie, hors pause : pages grisées pour ce moteur (verrou tenu par le jeu), fenêtre normale.
- Message `paused` : `TryTakeOwnership()` du catalogue et de `HostControls`, ouverture de la page demandée (`session` → Partie, `ffb` → Retour de force), `WindowState.FullScreen`, `Topmost` puis `Activate()` (le jeu a autorisé le premier plan). Boutons de pause en bas : « Reprendre », « Recommencer », « Nouvelle partie », « Quitter le jeu ».
- « Reprendre » : `ReleaseOwnership()` du catalogue et de `HostControls`, `LauncherLink.AllowGameForeground()`, envoi `resume`, fenêtre ramenée à `WindowState.Normal` puis `WindowState.Minimized`. « Recommencer » : même chose avec `restart`. « Quitter le jeu » : `quit`, attente de la sortie (10 s), retour à la page Partie. « Nouvelle partie » : `quit`, attente, puis Lancer avec la requête courante.
- Fin du processus du jeu ou tube rompu : état « Prêt », `Reload`, fenêtre normale.
- Deux moteurs : un `LauncherLink` par partie ; Godot et Unreal peuvent tourner et se mettre en pause chacun de son côté ; le launcher affiche le moteur qui vient de demander la pause.
