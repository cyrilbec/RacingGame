# Prompt 08 — Calage mouillé des trois voitures

Modèle : Sonnet, thinking high (cause des écarts à chercher entre hauteur d'eau, vitesse et aquaplanage)

Contrats à lire : [contrat-references.md](contrat-references.md), [contrat-calage.md](contrat-calage.md).

- Objectif et périmètre : faire entrer les trois voitures dans W1 à W16 par les leviers mouillés de `contrat-calage.md`. Les bandes D, P, M, C restent dans leurs bandes.
- Ordre : GT3 R d'abord, puis report sur la Mercedes (mêmes valeurs) et sur la Cup (mêmes rapports `tarmacWet` ÷ `tarmacDry`), puis mesure des deux autres.
  1. Progressivité (W16) : si `mesures-depart.md` dit « Faisabilité W16 : oui, x = … », poser `WetnessReferenceMeters` à cette valeur (commit séparé, règle du contrat) ; si « non », ne pas y toucher et consigner W16 pour le prompt 09.
  2. Multiplicateurs `tarmacWet` (W1 à W7, W15).
  3. Effet de la vitesse (W8 à W11).
  4. Validation (W12 à W14, groupe `qss` en dernier).
- Fichiers de départ : les trois `vehicle.json` (blocs `tires.compounds.list[].surfaces`) et `SPECIFICATIONS.md` ; `src/RacingGame.Physics/Track/TrackWaterSettings.cs` (`WetnessReferenceMeters` ~l.9) ; `src/RacingGame.Physics/Simulation/Aquaplaning.cs` (lecture seule : comprendre la portance) ; `src/RacingGame.Client/surfaces/surfaces.json` (`wetFrictionFactor`, lecture seule sauf source).
- Boucle : `--calibrate-real <véhicule> --group wet` ; essais de constante d'eau par `--wetness-ref-mm` avant de toucher au code.
- Cup : ratios « frein » mesurés au seuil ; un écart propre à la Cup sur les seuls ratios « frein » renvoie à sa répartition de freinage, pas aux multiplicateurs.
- Bande inatteignable : ne pas forcer ; consigner pour le prompt 09 levier essayé, valeur atteinte, bande qui sort.
- Ne pas modifier `CalibrationTargets.cs`, `HandlingBench.cs`, `WetCalibrationBench.cs`, `CalibrationQss.cs`, `CalibrationTargetScenarios.cs` ni leurs seuils ; un seuil faux = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY="calibrage réel|banc réel|pneus pluie|mouill|IA"` ; fin de prompt : headless complet (échecs admis : bandes W consignées comme inatteignables).
- Critère de sortie : W1 à W16 dans leurs bandes pour les trois voitures, ou écarts irréductibles documentés ; Acquis : `WetnessReferenceMeters` final, multiplicateurs finaux, bandes encore hors avec valeur. — essai en jeu
