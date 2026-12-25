# Prompt 05 — Hors de la ligne : départ, décalage, tête-à-queue, mur

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-hors-ligne.md](contrat-hors-ligne.md), [contrat-parts.md](contrat-parts.md) (§ 1, 4 et 6), [contrat-scenarios.md](contrat-scenarios.md) (conditions communes, H1 à H6).

- Objectif et périmètre : `LimitControl.Impose`, le retour sur la ligne, le repérage, les trois états, les reculs successifs et les pneus froids. L'évitement entre voitures n'est pas traité : seul le point d'entrée existe.
- Fichiers de départ : `src/RacingGame.AI/Limit/LimitControl.cs` (`LimitControl.GetCommand`, `LimitControl.Reset`), `src/RacingGame.AI/AiDriver.Limit.cs`, `src/RacingGame.AI/AiDriver.cs` (`MaxRecoverySeconds`, `StuckSeconds`, `IsRecovering`), `src/RacingGame.AI/LapSimulation.cs` (`LapRunOptions`), `src/RacingGame.Session/Hosting/GridSpawns.cs` (`GridSpawns.Behind`), `src/RacingGame.Physics/Contracts/TireStartConditions.cs`, `src/RacingGame.Physics/Contracts/TireModelSettings.cs` (`ColdGripFloor`).
- Ordre de travail :
  1. écrire `LapRunOptions.Spawn` et les scénarios H1 à H6, les lancer sur le pilote actuel et noter ce qui échoue ;
  2. mesurer `D_f` pour les 4 voitures à Sebring, à 20 °C sans couvertures, et poser la constante ;
  3. coder le contrat, un paragraphe à la fois, dans l'ordre : pneus froids, retour sur la ligne, repérage, états, reculs, consignes.
- Tests `unit`, dans `tests/RacingGame.AI.Tests/Limite/LimitRecoveryTests.cs` : cas numériques des § 1 et 2, cas des pneus froids, passages d'un état à l'autre avec des observations écrites à la main, signe du volant dans `Turn` des deux côtés, repérage après un saut de 40 m en arrière, `Impose` au neutre identique au bit.
- Règles :
  - sans `Limit`, `AiDriver` ne change pas d'un bit : `UpdateRecovery` garde son calcul quand `Limit` est nul ;
  - scénarios et seuils intouchables ; un seuil faux = `Bloqué (échec : …)` ;
  - aucune allocation dans le pas.
- Le pilote change au premier tour : augmenter `Pilot` dans `LimitRevisions.Current`, mettre à jour le test de garde, puis relancer `--ai-limit --import` pour les deux couples livrés.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only LimitRecovery` ; `-Palier reference -Only IaLimite` ; `-Palier reference -Only LimitLong` ; `-Palier reference -Only AiOptimalReplay` ; `-Palier architecture -Only LimitRevision`.
- Critère de sortie : H1 à H6 passent. Le compte rendu donne `D_f`, le plus grand temps de reprise de H3 et H4, et les temps des deux couples avant et après.
