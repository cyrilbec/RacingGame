# Cadrage : échec du build en cas d'entorse à l'architecture

**Statut** : décidé (A + B, règles 1 à 24)
**Date** : 2026-12-12

## Symptôme
Une partie des règles de `docs/ARCHITECTURE.md` n'est vérifiée qu'aux scénarios headless : une entorse compile. Certains garde-fous du build semblent aussi contournables (constat de lecture, non essayé).

## Réussi si
- Scénario : dans « garde-fous », une violation injectée par règle fait échouer le build avec un code identifié ; le dépôt propre compile.
- Chaque règle remontée au build quitte `ArchitectureScenarios` : pas de contrôle en double.
- `./tools/verify-quick.ps1` complet réussit ; `docs/ARCHITECTURE.md` (« Règles ») cite le contrôle de chaque règle.
- Essai : une violation dans le client Godot bloque la compilation depuis l'éditeur ; une violation de frontière bloque une compilation Unreal lancée sans `tools/unreal/build.ps1`.

## Périmètre

**A. Contournements** (le build échoue si…)
1. un `.editorconfig` ou `.globalconfig` abaisse `RS0030` ou un `RG*` ;
2. un projet désactive les analyseurs (`RunAnalyzers*`) ;
3. `NoWarn` ou `WarningsNotAsErrors` vise un de ces codes ;
4. un `#pragma warning disable` ou un `SuppressMessage` vise un de ces codes ;
5. un projet contient `ImportDirectoryBuild*` (le scénario reste) ;
6. la frontière Unreal est violée, quel que soit le lanceur du build.

**B. Règles de projet (MSBuild)**
7. `InternalsVisibleTo` seulement vers `Physics.Headless` ;
8. SDK Godot seulement pour le client Godot ;
9. tâches MSBuild de construction seulement pour les cas autorisés ;
10. propriétés AOT sur les projets de production ;
11. 500 lignes au plus par fichier, hors `Physics.Headless` et liaisons FMOD ;
12. aucune donnée de jeu sous `src/`.

**B. Règles de code (analyseur Roslyn)**
13. code natif seulement dans `Session`, `Audio.Fmod`, `Controls.DirectInput` ;
14. le solveur n'utilise de la présentation que des données ;
15. la présentation n'atteint pas le solveur ;
16. un composant `*Model` ne référence pas `VehicleSimulator` ;
17. `SetPaused` de la boucle appelé seulement par `PauseArbiter` ;
18. `GearboxKind` seulement dans `GearboxBehavior` pour le pas ;
19. aucun `ConfigFile` dans `src/` ;
20. aucune conversion de repère à la main hors des fichiers prévus ;
21. ni horloge murale ni hasard sans graine hors des types autorisés ;
22. pas de `SetDllImportResolver` dans le code écrit du client Godot ;
23. pas de lecture clavier ou souris dans le client Godot hors `ControlsHost.cs` ;
24. ni code natif ni `Process.Start` dans le launcher.

Hors périmètre : `lock` dans le solveur et le DSP, LINQ et fermetures dans `Step`, identifiants de véhicule dans les clients ; scénarios « frontière » (non examinés en détail) ; déterminisme au bit, 0 allocation mesurée, empreintes.

## Priorité et contraintes dures
- Priorité : garantie (aucun contournement connu), puis durée du build.
- Aucune violation tolérée, aucun fichier de dettes.
- Aucun changement de comportement du jeu : empreintes du solveur inchangées.
- L'analyseur n'entre pas dans les assemblages publiés ; compatibilité NativeAOT conservée.

## État existant
- Graphe : `src/ProjectGraph.props`, tâche `RgProjectGraphTask` de `src/Directory.Build.targets` (`RG0001`), exception `guardTool` pour les références d'outils.
- Analyseurs : `ContractLogicAnalyzer` (`RG1005`), `NativeParityAnalyzer` (`RG1003`, `RG1004`), branchés sur les seules catégories « contrat » et « natif » ; diagnostics `NotConfigurable`.
- `BannedApiAnalyzers` (`RS0030`, `src/BannedSymbols.*.txt`) sur la catégorie « client » ; `RS0030` reste configurable.
- `RG0004` : cible `RgCheckFrameViewHeader`.
- `ArchitectureScenarios` : `Verify` (règles 7 à 10, 13 à 20, 22), `VerifyFileSizes`, `VerifyContentOutsideSrc`, partie déterminisme avec sa liste de types autorisés.
- `GardeFousScenarios` : cas de preuve `G1`-`G7` ; `Violations` (règles 3 à 5, au test seulement, sans lire les `.editorconfig`).
- Règles 23 et 24 : scénarios « frontière » (à localiser).
- Unreal : `tools/unreal/check-boundary.ps1`, appelé par `tools/unreal/build.ps1` seulement.

## Options
| Option | Gain sur « réussi si » | Coût | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Fermer les contournements | Garde-fous actuels fiables | faible | faible | Non |
| B. Remonter les règles en MSBuild et analyseur | Erreur au build, dans l'IDE pour les règles de code | 6 à 10 prompts avec A | analyseur à écrire juste | Non |
| C. Lancer « architecture » après le build | Partiel : un projet seul ne déclenche rien | faible | build plus long | Oui : garantie partielle |
| D. Découper les projets (solveur, présentation) | Le plus fort, pour les règles de dépendance | élevé | refonte | Oui : disproportionné |

## Option retenue et pourquoi
A puis B : chaque entorse désigne sa règle et son fichier, y compris quand un seul projet est compilé.

## Mesures préalables (premier prompt du plan)
- Essayer les contournements 1 à 4 et confirmer qu'ils passent aujourd'hui.
- Mesurer la durée d'un build propre et incrémental, pour comparer après.

## Pré-mortem : causes et contre-mesures
- L'analyseur est plus laxiste que le scénario retiré (il lit les sources, plusieurs règles lisent l'IL) : une preuve par règle, scénario retiré seulement après elle.
- La liste des types autorisés (règle 21) se transpose mal : prompt distinct ; garder le scénario si l'équivalence n'est pas démontrée.
- Un projet ne charge pas l'analyseur : « garde-fous actifs partout » étendu à tous les projets.
- Build ou IDE nettement plus lents : comparaison avec la mesure initiale.
- Contrôle Unreal sauté (makefile en cache) : essai sans `build.ps1`.

## Questions ouvertes
Aucune.
