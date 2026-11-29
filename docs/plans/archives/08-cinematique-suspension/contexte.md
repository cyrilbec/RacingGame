# Chantier « cinématique de suspension » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-27)

- Avec `unsprungWheel`, chaque roue se déplace le long de l'axe vertical du châssis ; ressort, amortisseur et barre antiroulis agissent sur cet axe, des guides transmettent au châssis les efforts transversaux ([`AxleSuspensionSpecs`](../../../../src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs), [README physique](../../../../src/RacingGame.Physics/README.md#terrain-empreinte-des-pneus-et-suspension)). Raideurs données à la roue, sans rapport de levier.
- Aucun centre de roulis, anti-plongée ni anti-cabrage explicite dans le code.
- Géométrie de direction en pentes linéaires du débattement ([`VehicleSimulator.Steering.cs`](../../../../src/RacingGame.Physics/VehicleSimulator.Steering.cs) : `Leverage`, `ToeGainRadiansPerMeter`, `CamberGainRadiansPerMeter`) ; le couple de colonne vaut `Σ moment de pivot × WheelPerColumn`.
- Porsche : `travelMeters` 0,095, ressorts 83 000 / 93 000 N/m, barre avant 24 000 N/m, masse non suspendue avant 37 kg ; `steering.front` : chasse 0,165 rad, inclinaison de pivot 0,14 rad, déport 0,012 m, carrossage -0,04 rad avec pente -0,3 rad/m, Ackermann 0,42. Mercedes-AMG GT3 (fusionnée) : mêmes débattement et architecture, sans pente ni carrossage de direction (chasse 0,14 rad, pivot 0,12 rad, Ackermann 0,35).

## Mise à jour du 2026-11-28

- Physique par défaut à 2 000 Hz (référence 400 Hz, 4 000 Hz retiré du moteur, commit 3fea63e) : contrat et prompt 03 passés de 4 000 à 2 000 Hz.
- Porsche : `steering.front` porte désormais un carrossage et une pente (voir ci-dessus) ; le contrat les déclare incompatibles avec `kinematics`.
- Modèles : Opus retiré des prompts 02 à 04 (Sonnet, effort inchangé ; l'escalade du skill monte l'effort avant tout changement de modèle) ; prompt 01 en thinking low.
- Mercedes fusionnée (plan 04 archivé) : elle reçoit `kinematics` comme la Porsche (prompts 05 et 06).
- Inchangés et vérifiés : chemins des sources, README physique, fiche de vehicles/README.md, `FfbPurityScenarios`, `TireTargetSheetScenarios`, lien vers le plan 07 archivé.
