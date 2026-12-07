# Prompt 14 — G6 et G7 : frontière Unreal, garde-fous actifs partout

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-gardes.md](contrat-gardes.md).

- Objectif G6 : `tools/unreal/check-boundary.ps1` (inclusions autorisées : en-têtes Unreal, fichiers du module, `rg_*.h` de `src/RacingGame.Host.Native/include` ; refus de toute lecture de `content/` par chemin littéral) appelé en tête de `tools/unreal/build.ps1` ; en-tête `RacingGameStrict.h` inclus en premier par chaque `.cpp` du module (`#pragma warning(error: 4061 4062)` sous MSVC), contrôlé par `check-boundary.ps1`.
- Objectif G7 : partie du scénario « garde-fous » qui lit tous les csproj, `Directory.Build.*`, sources C# (`NoWarn`, `WarningsNotAsErrors`, `#pragma warning disable`, `SuppressMessage` sur `RG*`/`RS0030`, `ImportDirectoryBuild*`) et le nombre de lignes de dettes (maximum : Acquis du prompt 13).
- Fichiers de départ : `tools/unreal/build.ps1`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingGame.Build.cs`.
- Scénarios d'itération : `RG_ONLY=garde-fous` ; `./tools/unreal/build.ps1`.
- Critère de sortie : scénario « garde-fous » entièrement vert ; build Unreal vert.
