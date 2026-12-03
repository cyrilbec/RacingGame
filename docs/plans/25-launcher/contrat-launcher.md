# Contrat — projet launcher

Lu par les prompts 10, 11, 12, 18.

## Projet

- `src/RacingGame.Launcher/RacingGame.Launcher.csproj` : `WinExe`, `net10.0` (hérité de `Directory.Build.props`), une seule `ProjectReference` : `RacingGame.Host`. `AvaloniaUseCompiledBindingsByDefault` vrai.
- Paquets : `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, version stable la plus récente (`dotnet package search Avalonia --exact-match`), épinglée exactement, identique pour les quatre. Aucun autre paquet (pas de boîte à outils MVVM).
- Ajouté à `RacingGame.sln` (14 projets avec `Host.Native`). Non référencé par `Physics.Headless`.
- `tools/rg-only-map.txt` : ligne `src/RacingGame.Launcher/**<TAB>frontière : launcher|architecture` avant `**/*.csproj`.

## Règles d'architecture (prompt 10)

- `ArchitectureScenarios.Graph` : `RacingGame.Launcher` → `RacingGame.Host`.
- NuGet : `PackageReference` permis seulement dans `RacingGame.Launcher`, noms commençant par `Avalonia` ; ailleurs, interdit comme avant.
- AOT : `RacingGame.Launcher` exclu du contrôle `IsAotCompatible` (application, comme `Client`).
- Frontière : scénario « frontière : launcher » : aucun jeton `RacingGame.Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio`, `Host.Native` dans `src/RacingGame.Launcher` (hors `obj/`, `bin/`), sans liste tolérée ; `ProjectReference` = `RacingGame.Host` seul.
- 500 lignes par fichier, `.axaml` compris.

## Fenêtre (prompt 11)

- `MainWindow` : thème Fluent sombre ; en haut le choix du moteur (« Godot », « Unreal » ; prompt 18, Godot seul au prompt 11) ; à gauche la liste des groupes (`OptionCatalog.Groups`, libellés du contrat d'options) ; à droite les lignes du groupe (lecteur générique, `DataTemplate` par `OptionKind`) ; en bas : état (« Prêt », « Partie en cours »), chemin de l'exécutable (`TextBox` + « Parcourir »), bouton « Lancer ».
- Modèles de vue écrits à la main (`INotifyPropertyChanged`) : `OptionRowViewModel` (une ligne, `Set` vers le catalogue, relit `GetState` après), `MainViewModel`.
- Réglages du launcher : `<HostPaths.UserDataRoot()>/launcher/launcher-settings.json` : moteur choisi et un `EngineLaunchSettings` par moteur ; absent → défauts de développement (contrat-session.md) ; racine ou moteur introuvable → champs vides et « Lancer » inactif. Le launcher n'écrit rien d'autre hors du dossier du moteur choisi.
- Lancer : `Flush`, `BuildRequest().Save(<UserData du moteur>/session-request.json)`, `EngineLaunch.Build`, `Process.Start` (sans shell). Pendant la partie : lignes grisées, « Lancer » inactif pour ce moteur. Toutes les secondes : `UserDataLock.IsHeld` du dossier du moteur affiché ; à la sortie du processus et verrou libéré : `Reload`, retour en écriture.
- Changer de moteur (prompt 18) : `Flush` du catalogue courant, ouverture du catalogue du dossier de l'autre moteur, état et « Lancer » recalculés. Une partie Godot en cours n'empêche pas de régler et lancer Unreal, et inversement.
- Catalogue ouvert par `OptionCatalog.Open(new DirectoryHostContent(content, HostPaths.UserDataDirectory(engine), engine), owner: false)`.
