# Chantier « pluie » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-28)

- Physique : chaque véhicule a un profil `tarmacWet` (Porsche : adhérence × 0,31 à 0,38, réglé pour un slick) et un aquaplanage linéaire au-delà de `aquaplaningSpeedMps` (`VehicleSimulator.Tires.cs`, l. 325-327). `TrackSurfaceSample.WaterDepthMeters` existe mais aucune piste ne le remplit. L'eau refroidit la bande (`TireSpatialState.cs`, l. 117).
- Piste : l'asphalte est toujours `TarmacDry` (`FlatBvhTrackQuery.ToSurfaceType`) ; pas de météo dans `StageSetup`. `EnvironmentConfig.AmbientTemperatureC` vaut 20 °C par défaut.
- Essuie-glaces complets (moteur, balais, son), mais frottement « vitre sèche » seulement (`WiperFrictionSpecs`).
- Plan 02 : grille en coordonnées route, perte d'adhérence de la gomme sous la pluie, surcouche de rendu en UV route. Plan 03 : vibreurs et herbe mouillés, `WetFrictionFactor` proportionnel à la hauteur d'eau. Plan 13 : vapeur et gerbe d'eau calculées depuis la hauteur d'eau de l'empreinte, rendues par particules.
- Pas de course à plusieurs voitures aujourd'hui ; un seul solveur.

## Décisions (2026-11-28, réponses de l'utilisateur)

- Météo qui évolue ; intensité de pluie sur une échelle de 0 (sec) à 100, convertie en mm/h par une loi quadratique (50 = forte, 100 = orage).
- Grille d'eau sur la géométrie de grille du plan 02 (`RoadGridLayout`), cellules propres à l'eau (0,5 × 0,25 m) pour diviser le coût par deux. Le plan 02 a été amendé : `GripFactor(material, float wetness, …)`.
- Pneus pluie : second composé par voiture, choisi au menu.
- Flaques : carte calculée automatiquement depuis le terrain (remplissage des cuvettes), sans retouche manuelle.
- Adversaires prévus : l'eau n'a qu'un écrivain et les roues passent par `ApplyWheelPass` ; le pare-brise accepte déjà une entrée « gerbe de la voiture qui précède » (nulle pour l'instant).
- Audio de pluie synthétisé dans la couche audio (comme `WiperAudioSynth`), sans banque FMOD à produire. À revoir si l'utilisateur préfère des sons enregistrés.
- L'accélération de la météo (menu) s'applique aussi à la pluie, au ruissellement et à l'évaporation, jamais aux passages de roues ni à la physique du véhicule.

## Ordres de grandeur

- Échelle : 1 → 0,2 mm/h (bruine), 10 → 1 mm/h, 25 → 5 mm/h, 50 → 20 mm/h, 100 → 80 mm/h.
- Film d'eau d'une chaussée à 2 % de dévers, 6 m de cheminement : environ 1 mm sous 20 mm/h (ordre de grandeur des formules de Gallaway).
- Aquaplanage dynamique (Horne) : `v ≈ 1,76 · √p[kPa]` m/s, soit 24,6 m/s (88 km/h) à 1,95 bar en eau profonde ; beaucoup plus haut en film mince.

## Suite possible

- Course à plusieurs voitures : appliquer les passages de toutes les voitures depuis un seul écrivain de session ; gerbe de la voiture qui précède sur le pare-brise et dans la visibilité.
- Trajectoire « pluie » de l'IA (éviter la gomme) ; température de piste dynamique ; refroidissement des freins sous la pluie ; vent.
