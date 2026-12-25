# Prompt 03 — Profils partagés et parts d'adhérence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parts.md](contrat-parts.md) (§ 1 à 5).

- Objectif et périmètre : `LimitCourse`, le paramètre `grip` de `LimitProfile`, `LimitLevel.ShareForGap`, `DriverStyle.NextLapGap`, et dans `LimitControl` les propriétés `DriverShare` (ρ) et `TrackGrip` (μ), à 1 par défaut. Rien n'est branché sur le niveau ni sur l'eau dans ce prompt.
- Fichiers de départ : `src/RacingGame.AI/Limit/LimitControl.cs` (`LimitControl.GetCommand`), `src/RacingGame.AI/Limit/LimitProfile.cs` (`LimitProfile.Fill`, `LimitProfile.CornerSpeed`, `LimitProfile.Propagate`), `src/RacingGame.AI/Limit/LimitTuning.cs` (`LimitTuning.CreateControl`), `src/RacingGame.AI/Limit/LimitRefiner.cs`, `src/RacingGame.AI/Limit/LimitEnvelope.cs`, `src/RacingGame.AI/DriverStyle.cs` (`DriverStyle.NextLapFactor`), `tests/RacingGame.AI.Tests/Limite/LimitFixtures.cs`.
- Avant de coder : relever les commandes de `Laps_the_oval` sur 1 tour, et les temps de la Cup à Sebring et de l'IndyCar à Long Beach (options « course » du § 8.5 de `docs/mesures/ia-rythme-reel.md`, cache d'enveloppes neuf). Attendu pour la Cup : 121,956 s au meilleur, 122,516 s de moyenne (pilote en révision 2, commit 911fea1f ; les chiffres du § 8.1 datent de la révision 1).
- Tests, écrits d'abord, dans `tests/RacingGame.AI.Tests/Limite/LimitCourseGripTests.cs` et `tests/RacingGame.AI.Tests/Limite/LimitLevelTests.cs` :
  - tous les cas numériques des § 2, 4 et 5, à 1e-3 près ;
  - `LapSeconds` croît quand l'adhérence baisse ; en ligne droite à haute vitesse, la vitesse ne baisse pas entre `g = 1` et `g = 0,7` ;
  - à μ = ρ = 1, commandes identiques au bit à celles de l'ancien constructeur sur 1 tour d'ovale ;
  - les vingt premiers `NextLapFactor` d'une graine sont inchangés ;
  - 0 octet dans le pas à `g` variable (collection `Allocations`).
- Règles : ne pas modifier les tests existants de `tests/RacingGame.AI.Tests/Limite` ni leurs seuils. Le résultat à `g = 1` étant identique, seule l'empreinte des sources change dans `limit-revisions.json`, pas les révisions. Ajouter `LimitCourse` aux sources de `Pilot`.
- Mesure à rapporter : durée de construction d'un `LimitCourse` complet à Sebring, et coût du pas par `--limit-lab --cost` avant et après.
- Scénarios d'itération : `./tools/test.ps1 -Palier unit -Only Limit` ; `-Palier unit -Only Style` ; `-Palier architecture -Only LimitRevision`.
- Critère de sortie : tests passés ; temps des deux relais identiques au millième.
