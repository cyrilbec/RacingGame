# Prompt 03 — Modèle de nuit dans l'hôte

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-nuit-modele.md](contrat-nuit-modele.md).

- Objectif : implémenter `NightSkyModel` et l'extension de `SkyLightModel` (`src/RacingGame.Frontend/Sky/`) : formules 1 à 8 du contrat, `EvFloor` = 5.
- `SkyLightModel.Compute` reçoit l'élévation et l'angle de phase de la lune (paramètres ajoutés avec valeurs par défaut « pas de lune », pour que les appels du plan 87 compilent).
- Ne pas modifier `NightSkyScenarios.cs`, `SkyLightScenarios.cs` ni leurs tolérances ; un cas faux = `Bloqué (échec : <cas>)`.
- Aucune allocation par appel.
- Scénarios d'itération : `RG_ONLY=ciel :`.
- Critère de sortie : tous les contrôles « ciel : » verts.
