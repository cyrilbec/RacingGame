# Contrat — projet launcher

Lu par les prompts 10, 11, 12.

## Projet

- `src/RacingGame.Launcher/RacingGame.Launcher.csproj` : `WinExe`, `net10.0` (hérité de `Directory.Build.props`), une seule `ProjectReference` : `RacingGame.Host`. `AvaloniaUseCompiledBindingsByDefault` vrai.
- Paquets : `Avalonia`, `Avalonia.Desktop`, `Avalonia.Themes.Fluent`, `Avalonia.Fonts.Inter`, version stable la plus récente (`dotnet package search Avalonia --exact-match`), épinglée exactement, identique pour les quatre. Aucun autre paquet (pas de boîte à outils MVVM).
- Ajouté à `RacingGame.sln`. Non référencé par `Physics.Headless`.

## Règles d'architecture (prompt 10)

- `ArchitectureScenarios.Graph` : `RacingGame.Launcher` → `RacingGame.Host`.
- NuGet : `PackageReference` permis seulement dans `RacingGame.Launcher`, noms commençant par `Avalonia` ; ailleurs, interdit comme avant.
- AOT : `RacingGame.Launcher` exclu du contrôle `IsAotCompatible` (application, comme `Client`).
- Frontière : scénario « frontière : launcher » : aucun jeton `RacingGame.Physics`, `Session`, `Frontend`, `Controls`, `ForceFeedback`, `Audio` dans `src/RacingGame.Launcher` (hors `obj/`, `bin/`), sans liste tolérée ; `ProjectReference` = `RacingGame.Host` seul.
- 500 lignes par fichier, `.axaml` compris.

## Fenêtre (prompt 11)

- `MainWindow` : thème Fluent sombre ; à gauche la liste des groupes (`OptionCatalog.Groups`, libellés du contrat d'options) ; à droite les lignes du groupe (lecteur générique, `DataTemplate` par `OptionKind`) ; en bas : état (« Prêt », « Partie en cours »), chemin de l'exécutable (`TextBox` + « Parcourir »), bouton « Lancer ».
- Modèles de vue écrits à la main (`INotifyPropertyChanged`) : `OptionRowViewModel` (une ligne, `Set` vers le catalogue, relit `GetState` après), `MainViewModel`.
- Réglages du launcher : `<UserData>/launcher-settings.json` (`EngineLaunchSettings`) ; absent → défaut de développement (contrat-session.md) ; racine introuvable → champs vides et « Lancer » inactif.
- Lancer : `Flush`, `BuildRequest().Save(<UserData>/session-request.json)`, `EngineLaunch.Build`, `Process.Start` (sans shell). Pendant la partie : lignes grisées, « Lancer » inactif. Toutes les secondes : `UserDataLock.IsHeld` ; à la sortie du processus et verrou libéré : `Reload`, retour en écriture.
- Catalogue ouvert par `OptionCatalog.Open(new DirectoryHostContent(content, userData), owner: false)`.
