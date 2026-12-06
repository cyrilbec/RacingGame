# Prompt 13 — Godot : référence unique au contrat, client factice

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-preuves.md](contrat-preuves.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif 1 : dans `RacingGame.Client.Godot.csproj`, remplacer la référence à `RacingGame.Host` par `RacingGame.Host.Contract` ; si la racine n'est pas copiée à côté de l'assembly du jeu, ajouter la copie de `RacingGame.Composition.dll` et de ses dépendances (cible MSBuild de copie, sans `ProjectReference` ni `Reference`) ; relever ce qu'exigent `tools/verify.ps1`, `tools/godot` et l'export. Build vert sans aucune entrée de l'hôte.
- Objectif 2 : retirer des scénarios existants les seules lignes imposées par ce changement : `ExpectedReferences` de « frontière : références du client » (Contract), `Graph` d'`ArchitectureScenarios.cs` (Godot : Contract) ; élargir « frontière : surface de l'hôte » à l'assemblage Contract. Rien d'autre, aucun seuil.
- Objectif 3 : créer `src/RacingGame.Client.Probe/` (référence Contract seule) avec le contenu de `ProbeClient.cs` du harnais (même scénario « frontière : client factice », sans `RacingGame.Host`) ; le harnais le référence et obtient la fabrique par la racine (prompt 09). Écrire « contrat d'hôte : 0 octet par Tick » : 10 s en pluie, collision, remise à zéro, `GC.GetAllocatedBytesForCurrentThread` constant par `Tick` et par lecture de vue, lecture des événements et des tampons.
- Vider `ReadElsewhere` et `ZeroAllowed` : toute entrée restante se justifie par `[plan NN-slug]` ou se corrige dans le code (`Bloqué (décision : …)` si c'est une règle).
- Ne pas affaiblir ni retirer d'autre scénario ni seuil.
- Fichiers de départ : `RacingGame.Client.Godot.csproj`, `src/RacingGame.Physics.Headless/ProbeClient.cs`, `FrontiereScenarios.cs` (`ExpectedReferences`, ~64-71), `FrontiereClientScenarios.cs` (~331, ~363), `ArchitectureScenarios.cs` (~15).
- Scénarios d'itération : `RG_ONLY=contrat d'hôte|frontière|architecture|champs consommés`. Build du client Godot (commande du prompt 10).
- Critère de sortie : « assemblage », « interfaces », « aucune exception », « composition » et « 0 octet par Tick » PASS ; « références » et « jetons » ne signalent plus que l'adaptateur natif (prompt 14) ; les csproj du client et du factice ne contiennent que le contrat ; commit. Rouge avant vert sur « 0 octet » : le noter.
