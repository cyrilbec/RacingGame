# Prompt 05 — Pneus pluie

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-pneus.md](contrat-pneus.md).

**But.** Plusieurs composés par voiture, dont un pneu pluie pour la Porsche et l'AMG, choisis à la création de la simulation.

**Fichiers.** Modifiés : `src/RacingGame.Physics/Configuration/VehicleComponentConfigurations.cs`, `VehicleConfigLoader.cs`, `Contracts/VehicleSpecs.cs`, `src/RacingGame.Client/vehicles/vehicle.schema.json`, les deux `vehicle.json`, `src/RacingGame.Session/StageSetup.cs` (`TireCompound`). Nouveau : `src/RacingGame.Physics.Headless/WetTireScenarios.cs`. Existants à garder verts : `TireCompoundScenarios`, `VehicleContractScenarios`.

**Travail.**
1. Bloc `compounds` selon le contrat ; sans bloc, chargement identique au bit près. `modelOverrides` remplace seulement les champs cités dans `frontModel`/`rearModel`.
2. Résolution des specs pour un nom de composé ; `EvacuationMeters` et `TireCompoundName` portés par les specs, utilisés par l'aquaplanage du prompt 04.
3. Porsche et AMG : composés `slick` (valeurs actuelles déplacées) et `wet` (estimations du contrat, signalées comme telles dans `SPECIFICATIONS.md` de chaque voiture).

**Scénarios (`WetTireScenarios.cs`).**
- Manifeste sans `compounds` : specs identiques au manifeste actuel ; `compound` de premier niveau avec `compounds` → erreur claire ; nom inconnu → erreur.
- Rayon constant sous I 50 à l'équilibre : pneu pluie au moins + 25 % d'accélération latérale par rapport au slick.
- Sec : pneu pluie entre − 10 % et − 25 % ; après 120 s en appui stabilisé, bande du pneu pluie au-dessus de `optimalMaxC`, slick dans sa fenêtre.
- Aquaplanage à 1,5 mm : pneu pluie neuf λ < 0,1 à 200 km/h ; usé à 70 % (bande restante 0,3), début d'aquaplanage au moins 15 % plus bas que neuf.

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : `src/RacingGame.Client/vehicles/README.md` (bloc `compounds`), `docs/tire-model.md` (tableau des composés), `docs/vehicle-calibration.md` (cibles pluie).

**Hors périmètre.** Menu (prompt 06), changement de pneus en cours de session.
