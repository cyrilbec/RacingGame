# Chantier « architecture au build » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Cadrage : [cadrage-architecture-au-build.md](../etudes/cadrage-architecture-au-build.md) (symptôme, « réussi si », périmètre des règles 1 à 24, options, pré-mortem).

## Faits établis (2026-12-12)

- `ContractLogicAnalyzer` et `NativeParityAnalyzer` ne sont branchés que sur les catégories « contrat » et « natif » de `ProjectGraph.props`.
- Les clients reçoivent déjà `BannedApiAnalyzers` : `DllImport` et `LibraryImport` y sont `RS0030`.
- `GardeFousScenarios.CopyTree` recopie `src/` (fichiers racine et projets, sauf Headless) et le `.editorconfig` racine.
- Le cas `G2` pose `IsAotCompatible=false` sur le client factice : incompatible avec la règle AOT au build.
- `ArchitectureScenarios.VerifyNativeCalls`, `VerifyPhysicsDirection` et `VerifyDeterminism` lisent l'IL ; les analyseurs lisent les opérations.

## Décisions

- 2026-12-12 : plan écrit malgré 7 plans actifs non commencés (demande utilisateur) : les analyseurs contrôleront le code de ces plans.
- Règle 7 en analyseur et non en MSBuild : l'attribut d'assemblage couvre aussi les déclarations écrites en source.
- Règles 19 et 24 par `RS0030` (liste de symboles) : pas de code d'analyseur.
- Règle 6 : étape de pré-build UBT ; l'appel de `tools/unreal/build.ps1` reste.
- Règles 25 à 27 (nouvelles contraintes) hors plan.
- Pas de prompt de revue : chaque règle a sa preuve par build en échec.
