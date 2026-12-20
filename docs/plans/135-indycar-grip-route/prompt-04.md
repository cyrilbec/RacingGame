# Prompt 04 — Chaîne de bout en bout et activation sur l'IndyCar

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-relief.md](contrat-relief.md).

- Objectif : vérifier, sans recalage, que la bosse de R1 et de R2 arrive au volant par la seule physique. Puis activer `physicsModel.roadProfile.sampling: "patch"` sur l'IndyCar si les preuves sont réunies.
- Contrôles à ajouter dans `IndyGripRouteScenarios.cs`, avec un nouveau `[Fact]` `ReliefChain` dans `IndyGripRouteTests.cs` : pour R1 à 10 mm et 30 m/s sous AVG, répartition du résidu de colonne entre les sources `Mz`, `Fy`, `Fz`, `Fx`, torsion et gyroscope (comme `FfbColumnReport.Sources`), avec une somme égale à la colonne à 0,001 N·m. Signe opposé sous AVD. Sortie de `ForceFeedbackProcessor.Update` égale à la colonne × gain global à 0,001 N·m, gains de composantes à 1 et lissage à 0.
- Activation : dans `content/vehicles/indycar_2026_road/vehicle.json`, seulement si les tests du prompt 02 et `ReliefChain` sont verts. Repasser R3 (le RMS doit baisser, sans seuil) puis R1 et R2 : les exigences du contrat doivent tenir. Sinon, ne pas activer et consigner pourquoi.
- Fichiers de départ : `src/RacingGame.Harness/FfbColumnReport.cs` (`Sources.From`), `src/RacingGame.ForceFeedback/ForceFeedbackProcessor.cs` (`Update`).
- Ne pas modifier les tests existants ni leurs seuils ; un seuil faux donne `Bloqué (échec : …)`.
- Scénarios d'itération : `./tools/test.ps1 -Palier reference -Only IndyGripRoute`, puis `-Only FfbColumn` et `-Only FfbIndy`.
- Critère de sortie : `ReliefChain` vert, décision d'activation et R1, R2 et R3 avant/après dans le compte rendu, et une ligne dans `content/vehicles/indycar_2026_road/SPECIFICATIONS.md`.
