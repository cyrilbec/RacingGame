# Chantier « cinématique de suspension » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Faits établis (2026-11-27)

- Avec `unsprungWheel`, chaque roue se déplace le long de l'axe vertical du châssis ; ressort, amortisseur et barre antiroulis agissent sur cet axe, des guides transmettent au châssis les efforts transversaux ([`AxleSuspensionSpecs`](../../../src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs), [README physique](../../../src/RacingGame.Physics/README.md#terrain-empreinte-des-pneus-et-suspension)). Raideurs données à la roue, sans rapport de levier.
- Aucun centre de roulis, anti-plongée ni anti-cabrage explicite dans le code.
- Géométrie de direction en pentes linéaires du débattement ([`VehicleSimulator.Steering.cs`](../../../src/RacingGame.Physics/VehicleSimulator.Steering.cs) : `Leverage`, `ToeGainRadiansPerMeter`, `CamberGainRadiansPerMeter`) ; le couple de colonne vaut `Σ moment de pivot × WheelPerColumn`.
- Porsche : `travelMeters` 0,095, ressorts 83 000 / 93 000 N/m, barre avant 24 000 N/m, masse non suspendue avant 37 kg ; `steering.front` sans carrossage ni pente (chasse 0,165 rad, inclinaison de pivot 0,14 rad, déport 0,012 m, Ackermann 0,42).
