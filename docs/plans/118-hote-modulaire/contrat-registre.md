# Contrat — budgets, registre et verrous

Lu par les prompts 07 et 08.

## Budgets (prompt 07)

- Mesure : `HostOptions.MeasureFeatures` (interne, faux par défaut) ; vrai, `GameHost.Tick` chronomètre chaque `Publish` de `_features` (`Stopwatch.GetTimestamp`, tableau `long[]` préalloué par module, sans allocation) ; faux, un seul test de booléen par `Tick`.
- Banc headless « hôte : coût par module » (`src/RacingGame.Physics.Headless/HoteBudgetScenarios.cs`), sur la séquence de `contrat-reference.md` : moyenne et p99 en µs par module, part moyenne du `Tick`.
- Budgets : `HostFeatureEntry` reçoit `double BudgetMicroseconds` et `double BudgetShare` ; valeurs par formule : absolu = 2 × p99 mesuré, arrondi aux 5 µs supérieurs, au moins 5 ; relatif = 2 × part moyenne, arrondie au pour cent supérieur. Mesure faite au repos (aucun autre build ni Godot), deux passages, le plus bas retenu.
- Dépassement : ligne `AVERT hôte : <module> <µs> > <budget>` dans la sortie du banc (pas d'échec), comme les `AVERT` de cadence ; à confirmer au repos.
- `ControlsService.RefreshSamples` : 0 octet par appel (prompt 06), contrôlé dans le scénario « 0 octet par Tick » de `ControlsHostScenarios`.

## Registre (prompt 08)

Scénario « fonctionnalités complètes » (`src/RacingGame.Physics.Headless/FonctionnalitesRegistreScenarios.cs`) : pour chaque entrée de `HostFeatures.All` :
- `Registry.Data` : « aucune » ou chemin existant sous `content/` (motif accepté : `content/stages/*/x.json`) ;
- module : `Create` non nul pour la session de référence ;
- bloc : `Writes` non vide (sauf module sans bloc, alors `GodotRead` = « dérogation : sans bloc ») ;
- `GodotRead` : fichier existant sous `src/clients/RacingGame.Client.Godot/` qui contient le nom d'un des champs écrits, ou « dérogation : <raison> » ;
- `Scenario` : nom présent dans les `Run("…"` de `Program.cs` ;
- `Doc` : fichier existant contenant l'ancre (titre Markdown normalisé).

## Verrou « architecture : partiels de GameHost » (prompt 08)

Dans `ArchitectureScenarios` : la liste des fichiers `src/RacingGame.Host/GameHost*.cs` est égale à une liste fermée écrite dans le scénario (état en fin de plan) ; aucun champ de `GameHost` (réflexion, champs d'instance) n'a un type qui implémente `IHostFeature`.
