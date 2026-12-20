# Prompt 01 — Indicateur de saturation et scénarios de relief

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesures.md](contrat-mesures.md).

- Objectif : mesurer l'état actuel, sans toucher à la physique. Écrire les cas G1, R1, R2 et R3 du contrat dans `IndyGripRouteScenarios.cs` et `IndyGripRouteTests.cs`, verts sur le code actuel.
- Fichiers de départ : `src/RacingGame.Harness/FfbColumnReport.cs` (`FfbPhysicsScenarios.ColumnReport`, à reprendre sans le modifier), `src/RacingGame.Harness/FfbReliefScenarios.cs` (`PassOver`, `TriangulatedStrip`, `SmallRelief`), `tests/RacingGame.Reference.Tests/Lents/FfbColumnTests.cs` (montage d'un test). Le sous-agent ne cherche rien d'autre.
- Interdit : aucun fichier sous `src/RacingGame.Physics`, aucun `vehicle.json`, aucun seuil existant modifié. Une exigence du contrat qui échoue sur le code actuel donne `Bloqué (échec : <cas, valeur>)`, sans ajuster le seuil.
- Scénarios d'itération : `./tools/test.ps1 -Palier reference -Only IndyGripRoute`.
- Critère de sortie : quatre tests verts. Le compte rendu donne `ratio98`, `delay98_s` et `recovery_s` de G1 ; pic et impulsion de R1 à 10 mm et 30 m/s ; `ratio98` de R2 avec et sans bosse ; `rms_Nm` de R3 avec et sans rugosité.
