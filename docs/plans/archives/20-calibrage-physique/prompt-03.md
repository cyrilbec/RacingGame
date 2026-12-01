# Prompt 03 — Banc mouillé hauteur × vitesse et QSS mouillé

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Objectif et périmètre : écrire `WetCalibrationBench` (dont le freinage au seuil des voitures sans ABS et `BrakingDistanceMeters`) et `CalibrationQss` selon le contrat, et les brancher dans `--calibrate-real` et le scénario `banc réel`. Mesure seulement : aucun véhicule ni code du solveur modifié.
- Fichiers de départ : `HandlingBench.cs`, `CalibrationBench.Setup.cs` (prompt 02) ; `WetGripScenarios.cs` `Braking` ~l.76-98 (freinage sur hauteur imposée) ; `CalibrationScenarios.cs` : `Braking` ~l.192-214 (critère de blocage à reprendre), `MeasureEnvelope` ~l.383, `Create` ~l.54, `Measure` ~l.26 (`VmaxKph`) ; `LapDriver.cs` (chemin `LAP_QSS_ONLY`, chercher ce nom) ; `AbsModulatorScenarios.Drive` (mise en vitesse).
- `MeasureEnvelope` : paramètre optionnel ou surcharge qui accepte une `TrackWaterState` ; sans eau, résultat identique au bit (contrôle dans le scénario : enveloppe sèche avant/après égale). Ne pas ajouter plus de 15 lignes à `CalibrationScenarios.cs`.
- Scénario `banc réel : <véhicule>`, ajouts : a_y slick à 80 km/h strictement décroissant sur `DepthsMeters` ; décélérations finies ; QSS sec slick à 0,1 s de `LAP_QSS_ONLY` (écart affiché) ; contrôles du freinage au seuil de la Cup (contrat, « Sorties »).
- `--calibrate-real` : groupe `dry` complété (D3 à D5, vitesse de pointe) ; groupe `wet` : tableau mouillé (ratios des deux composés, 5 hauteurs, frein 80/150/220, lat 80) ; groupe `qss` : sec slick, pluie H3, pluie H4, et pour la Cup le rapport à la GT3 R. Option `--wetness-ref-mm <x>` (pose `CalibrationBenchSetup.WetnessReferenceMeters`, banc seulement). Ligne `DUREE` par groupe.
- Scénarios d'itération : `RG_ONLY="banc réel"` ; fin de prompt : headless complet.
- Critère de sortie : `banc réel` vert pour les trois voitures ; Acquis : durée de chaque groupe par voiture, QSS sec, H3, H4 de la GT3 R, pédale au seuil de la Cup à 80 km/h sur le sec, et la mention si l'a_y du slick varie de moins de 3 % entre H2 et H4 à 80 km/h (indice de la saturation de `Wetness`).
