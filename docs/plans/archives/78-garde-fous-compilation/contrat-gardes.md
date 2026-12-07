# Contrat — garde-fous de compilation

Lu par les prompts 09 à 15. Un garde-fou = une erreur de build (code de diagnostic ou erreur MSBuild nommée), jamais un avertissement ; aucun `NoWarn`, `WarningsNotAsErrors`, `#pragma warning disable`, `[SuppressMessage]` sur ces codes.

## Catégories de projets (`src/ProjectGraph.props`, source unique)

| Catégorie | Projets | Références autorisées |
|---|---|---|
| contrat | `RacingGame.Host.Contract` | aucune (bibliothèque standard seule) |
| chargeur | `RacingGame.Host.Loader` (nouveau) | contrat |
| client | `RacingGame.Client.Godot`, `RacingGame.Client.Probe`, `RacingGame.Launcher` | contrat, chargeur ; paquets : Avalonia* (launcher seul) |
| cœur, hôte, composition, natif, outils | tous les autres | ce que la table `Graph` de `ArchitectureScenarios.cs` autorise aujourd'hui |

`ProjectGraph.props` déclare des items `<RgProject Include="RacingGame.X" Category="…" References="A;B" Packages="P;Q" />`. `ArchitectureScenarios` le lit (XDocument) au lieu de sa table `Graph`.

## Garde-fous

| Id | Règle | Mécanisme | Code |
|---|---|---|---|
| G1 | Références conformes au graphe ; pas de `Reference`/`HintPath`, pas de `Compile Include` hors du dossier du projet, pas de paquet non listé | cible `RgCheckProjectGraph` dans `src/Directory.Build.targets` (`BeforeTargets="ResolveProjectReferences"`) | `RG0001` (erreur MSBuild) |
| G2 | Clients : ni réflexion ni chargement natif ni fichier | `Microsoft.CodeAnalysis.BannedApiAnalyzers` sur la catégorie client, `src/BannedSymbols.Clients.txt` : `System.Reflection.Assembly.Load*`, `System.Type.GetType(System.String…)`, `System.Activator`, `System.Runtime.Loader.AssemblyLoadContext`, `System.Runtime.InteropServices.NativeLibrary`, `DllImportAttribute`, `LibraryImportAttribute`, `System.IO.File`, `System.IO.Directory`, `System.IO.FileStream` | `RS0030` |
| G3 | Parité contrat ↔ API C : tout membre d'une interface publique du contrat porte `[NativeExport("rg_…")]` et ce nom est un `EntryPoint` de `RacingGame.Host.Native` | analyseur `RacingGame.Analyzers` exécuté sur `RacingGame.Host.Native` | `RG1003` |
| G4 | En-têtes : chaque `EntryPoint` est déclaré dans `rg_host.h` et réciproquement ; `rg_frame_view.h` régénéré au build de `Host.Native` et comparé au fichier suivi | analyseur (`rg_host.h` en `AdditionalFiles`) ; cible MSBuild qui lance le générateur | `RG1004`, `RG0004` |
| G5 | Contrat sans logique : seuls interfaces, énumérations, types de données (champs, propriétés automatiques, constructeurs), constantes, attributs ; méthode à corps seulement dans une liste fermée de types utilitaires (`src/contrat-utilitaires.txt`) | analyseur sur `RacingGame.Host.Contract` | `RG1005` |
| G6 | Unreal n'inclut que `rg_*.h` du dossier `include/` généré ou suivi, ne lit aucun fichier de `content/` ; `switch` sur une énumération du contrat sans `default` et C4061/C4062 en erreur | étape préalable de `tools/unreal/build.ps1` (`tools/unreal/check-boundary.ps1`) ; en-tête forcé du module | code de sortie ≠ 0 |
| G7 | G1-G6 actifs partout : `Directory.Build.targets` importé (aucun `ImportDirectoryBuild*`), analyseurs référencés par chaque projet de sa catégorie, aucune suppression de `RG*`/`RS0030`, dettes en baisse | scénario headless « garde-fous » | échec du scénario |

G2, seule exception : le projet Godot peut appeler `NativeLibrary.SetDllImportResolver`, parce que le code généré par son SDK (`GodotPlugins.Game.generated.cs`) l'appelle ; les autres membres de `NativeLibrary` y restent interdits (`src/BannedSymbols.Godot.txt`), les autres clients gardent le type interdit (`src/BannedSymbols.NativeLibrary.txt`) et « architecture » refuse ce membre dans les sources C# écrites du client Godot.

## Dettes (`src/garde-fous-dettes.txt`)

- Une ligne : `<code> <symbole ou chemin> [plan NN-slug] <raison>` ; `NN` ∈ {79, 80}. Lue en `AdditionalFiles` par l'analyseur et par la cible G1.
- Une violation listée est tolérée ; une entrée qui ne correspond plus à aucune violation est une erreur `RG1000` (le fichier ne peut que rétrécir) ; une ligne mal formée aussi.
- G7 vérifie que le plan cité existe hors `archives` et que le nombre de lignes ne dépasse pas le maximum (249, constante `MaximumDebts` du scénario, valeur inscrite dans l'index du plan 78 : « Acquis » du prompt 13).

## Preuves (prompt 09)

Scénario « garde-fous » : pour chaque code, un projet temporaire (sous `Path.GetTempPath()`, copiant `Directory.Build.props/targets` et `ProjectGraph.props`) qui viole la règle ; `dotnet build` doit échouer et sa sortie contenir le code. Un projet témoin conforme doit réussir. Cas Godot : un projet `Godot.NET.Sdk` dans la catégorie client (G1, G2). Cas Unreal : un fichier `.cpp` temporaire qui inclut un en-tête interdit passé à `check-boundary.ps1`.
