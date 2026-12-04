# Contrat — projet launcher

Lu par les prompts 17, 18, 19, 20. Le launcher est la seule interface d'avant-partie : partie, options, commandes, retour de force. La pause en jeu arrive au plan 43, Unreal au plan 44.

## Projet (prompt 17)

- `src/RacingGame.Launcher/RacingGame.Launcher.csproj` : `WinExe`, `net10.0` (hérité de `Directory.Build.props`), une seule `ProjectReference` : `RacingGame.Host`. `AvaloniaUseCompiledBindingsByDefault` vrai.
- Paquets : `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, version stable la plus récente (`dotnet package search Avalonia --exact-match`), épinglée exactement, identique pour les quatre. Aucun autre paquet (pas de boîte à outils MVVM).
- Ajouté à `RacingGame.sln`. Non référencé par `Physics.Headless`.
- `tools/rg-only-map.txt` : ligne `src/RacingGame.Launcher/**<TAB>frontière : launcher|architecture` avant `**/*.csproj`.

## Règles d'architecture (prompt 17)

- `ArchitectureScenarios.Graph` : `RacingGame.Launcher` → `RacingGame.Host`.
- NuGet : `PackageReference` permis seulement dans `RacingGame.Launcher`, noms commençant par `Avalonia` ; ailleurs, interdit comme avant.
- AOT : `RacingGame.Launcher` exclu du contrôle `IsAotCompatible` (application, comme le client Godot).
- Scénario « frontière : launcher » : aucun jeton `RacingGame.Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`, `Host.Native`, ni `DllImport`, `LibraryImport`, `Process.Start` dans `src/RacingGame.Launcher` (hors `obj/`, `bin/`), sans liste tolérée ; `ProjectReference` = `RacingGame.Host` seul.
- 500 lignes par fichier, `.axaml` compris. Modèles de vue écrits à la main (`INotifyPropertyChanged`).
- **Aucune règle ni séquence dans le launcher** : bornes, visibilité, unités et mentions viennent de `IOptionCatalog` ; capture, validation et conflits de `HostControls` ; lancement et état de la partie d'`EngineSession`. Un modèle de vue appelle une méthode de `Host` et affiche ce qu'elle publie.

## Fenêtre (prompts 18 à 20)

- `MainWindow`, thème Fluent sombre. En haut : moteur (« Godot » ; « Unreal » ajouté au plan 44) et état de la partie (`EngineSessionState` : « Prêt », « Partie en cours »). À gauche, les pages :
  - **Partie** : groupes `session`, `weather`, `car`, `view`, `render`, `simulation` (lecteur générique, contrat-options.md) ; bouton « Lancer » (`EngineSession.CanLaunch`, `Launch`, `Error`) ;
  - **Commandes** : quatre volets de l'écran d'origine : « Affectations » (groupe `controls`, assistant, actions, détail d'une action, capture), « Périphériques », « Profils », « Aperçu » (`HostControls`, contrat-controles.md) ;
  - **Retour de force** : groupe `ffb`, état du volant, sortie et actionneur, test d'effet (`HostControls`).
- En bas : chemin de l'exécutable du moteur (`TextBox` + « Parcourir »).
- Réglages du launcher : `<HostPaths.UserDataRoot()>/launcher/launcher-settings.json` : moteur choisi et un `EngineLaunchSettings` par moteur ; absent → défauts de développement (contrat-session.md, racine par `EngineLaunch.FindRepositoryRoot(AppContext.BaseDirectory)`) ; racine ou moteur introuvable → champs vides et « Lancer » inactif. Le launcher n'écrit rien d'autre hors du dossier du moteur affiché.
- Ouverture : `HostUserData.Open(new DirectoryHostContent(content, HostPaths.UserDataDirectory(engine), engine), fenêtre, isKeyDown)` ; fenêtre = `TryGetPlatformHandle()`. Minuterie d'interface (16 ms) : `HostUserData.Update(delta)` puis `EngineSession.Update()`. Changer de moteur : `Flush`, `Dispose`, ouverture du dossier de l'autre moteur.
- Touches et focus : le launcher est un client comme un autre. `KeyDown` → `HostControls.NotifyKeyPress(code)` ; `Activated` / `Deactivated` → `HostControls.SetFocused` ; `isKeyDown` lit l'ensemble des touches tenues (suivi par `KeyDown` / `KeyUp`). Seule table permise : `LauncherKeys` (`PhysicalKey` d'Avalonia → code de `HostKeys`, positions physiques), un fichier, sans autre logique.
- Partie en cours (`IsReadOnly`) : pages grisées pour ce moteur ; volet « Périphériques » vide et mention « périphériques rendus au jeu » tant que `HostControls.IsSuspended`.
