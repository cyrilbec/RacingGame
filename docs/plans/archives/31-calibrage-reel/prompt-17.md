# Prompt 17 — Mouillé

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : recaler le mouillé des trois voitures après le sec : pneu pluie, slick sur le mouillé, aquaplanage. Résultat attendu : cibles W1-W16 bloquantes dans leurs bandes, forme de courbe du pneu pluie cohérente avec celle du slick. Comportements touchés : adhérence mouillée, aquaplanage, pilote automatique sous la pluie, couple au volant dans l'eau.
- Fichiers de départ :
  - `vehicle.json` des trois voitures : `physics.tires.compounds` (composé pluie : adhérence sèche et mouillée, `evacuationMm`, fenêtre thermique).
  - `src/RacingGame.Client/surfaces/surfaces.json` : profil `TarmacWet` (`tractionSlip`, raideurs).
  - `src/RacingGame.Physics/Simulation/Aquaplaning.cs`, `src/RacingGame.Physics/Track/TrackWaterSettings.cs` (`WetnessReferenceMeters`), `TrackDrainageMap.cs`.
  - `src/RacingGame.Physics.Headless/WetCalibrationBench.cs`, `WetCalibrationBenchScenarios.cs`, `WetTireScenarios.cs`, `WetAiScenarios.cs`.
  - `docs/vehicle-calibration.md`, « Cibles du pneu pluie » (l.120-129) ; `docs/calibration-references.md`, « Mouillé » (l.32) et « Constante d'eau » (l.55).
- Les cibles mouillées sont des rapports au sec de la même voiture : le sec ayant bougé, tout se remesure. Ordre :
  1. Mesure des W pour les trois voitures (groupe `wet`), `--limit` avec le composé pluie si l'option le permet, sinon l'ajouter au banc (paramètre de composé).
  2. Recherche web de sources pour les bandes W encore `estimate` (rapport d'adhérence mouillé / sec d'un slick et d'un pneu pluie de compétition, vitesse d'aquaplanage selon la hauteur d'eau et la profondeur de sculpture : Horne, Gallaway, manufacturiers). Mise à jour de `targets/*.json` pour le groupe `wet` seulement, selon les règles de confiance. Recherche indisponible : continuer avec les cibles existantes et le noter.
  3. Pneu pluie : adhérence sèche et mouillée, puis sculptures (`evacuationMm`), puis fenêtre et capacité thermique (ordre de la doc).
  4. Slick sur le mouillé et aquaplanage : W3, W5, W11 ; `WetnessReferenceMeters` ne change que sur preuve (W16 et W1 ensemble), valeur dans [0,15 ; 2] mm.
  5. Forme : L1, L2, L6, L7 du pneu pluie sur le mouillé (dérive au pic plus grande, plateau plus plat que le slick sec) ; noter les mesures, sans cible bloquante.
  6. Tour d'Imola sous la pluie avec le pilote (contrôle `IA mouillée`) : bouclé sans sortie.
- Modèle d'eau : modifiable seulement selon « Droit de modifier le solveur ».
- Ne pas modifier les groupes autres que `wet` dans `targets/*.json`, ni les contrôles `Run`.
- Scénarios d'itération : `RG_ONLY="calibrage réel|pneus pluie|IA mouillée|aquaplan"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : cibles `wet` bloquantes des trois voitures dans leur bande ou écart au journal ; cibles sèches remesurées et inchangées ; 0 `FAIL`.
