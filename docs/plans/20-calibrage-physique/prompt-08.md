# Prompt 08 — Calage mouillé des deux voitures

Modèle : Sonnet, thinking high (cause des écarts à chercher entre hauteur d'eau, vitesse et aquaplanage)

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : faire entrer les deux voitures dans W1 à W15 par les leviers mouillés de `contrat-calage.md`, dans l'ordre : multiplicateurs `tarmacWet` (W1–W7, W15), puis effet de la vitesse (W8–W11), puis validation (W12–W14). Les bandes D, P, M restent dans leurs bandes.
- Fichiers de départ : les deux `vehicle.json` (blocs `tires.compounds.list[].surfaces`) et `SPECIFICATIONS.md` ; `src/RacingGame.Physics/Track/TrackWaterSettings.cs` (`WetnessReferenceMeters` ~l.9) ; `src/RacingGame.Physics/Simulation/Aquaplaning.cs` (lecture seule : comprendre la portance) ; `src/RacingGame.Client/surfaces/surfaces.json` (`wetFrictionFactor`, lecture seule sauf source).
- Règle : mêmes multiplicateurs pour les deux voitures (même classe de pneu) ; `WetnessReferenceMeters` ne change qu'avec une référence de littérature citée dans `docs/calibration-references.md`.
- Bande inatteignable (typiquement W3/W5 ou W8–W10 si la saturation de `Wetness` rend 0,5 et 2,5 mm identiques sous 150 km/h) : ne pas forcer ; consigner pour le prompt 09 levier essayé, valeur atteinte, bande qui sort.
- Ne pas modifier `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY="calibrage réel|banc réel|pneus pluie|mouill|IA"` ; fin de prompt : headless complet.
- Critère de sortie : W1–W15 dans leurs bandes pour les deux voitures, ou écarts irréductibles documentés ; Acquis : multiplicateurs finaux, bandes encore hors avec valeur. — essai en jeu
