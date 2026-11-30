# Prompt 09 — Pneus et calage au temps au tour

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-physique.md](contrat-physique.md).

- Objectif : pneus de la Cup tirés de `tyres.ini`, adhérence calée pour que le rapport des temps au tour quasi stationnaires à Imola Cup / GT3 R soit dans [1,02 ; 1,05], avec une cible de 1,035 : 1'43"7 pour une 992 GT3 Cup en qualification de la Carrera Cup Deutschland 2024, contre environ 1'40"3 pour la pole GT3 du GT World Challenge Europe.
- Fichiers de départ : `tools/tire_sheet.py` (`tire_values` ~l.13, `main` ~l.103), `tools/tire_sheets/porsche_992_gt3r_dry.json`, bloc `tires` de `vehicles/porsche_992_gt3_cup/vehicle.json`, `LapDriver.cs` (`Report`).
- Fiche `tools/tire_sheets/porsche_992_gt3_cup_dry.json` : copie de celle de la GT3 R avec `radiusMeters` 0,355, `nominalLoadNewtons` 3 300, `mu.lateral` et `mu.longitudinal` = valeurs de la GT3 R × s, s = 0,92 au départ ; `sources` : `tyres.ini` du mod et ce calage. Rendu dans le manifeste par `tire_sheet.py` ; `widthMeters` et `inertiaKgM2` par essieu restent ceux du prompt 04.
- Mesure : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles --lap <id> --stage imola_2024` pour `2024_porsche_992_gt3_r` puis `porsche_992_gt3_cup` ; ne garder que les temps (filtrer la sortie).
- Calage : seul s change, par dichotomie, 6 mesures au plus ; s ∈ [0,80 ; 1,00]. Hors de ces bornes : `Bloqué (échec : …)` avec les temps, sans toucher à l'aéro ni aux masses.
- L'empreinte de la Cup change : la régénérer comme au prompt 06 (seule l'entrée Cup doit changer).
- Scénarios d'itération : `RG_ONLY="contrat|Empreinte du solveur|porsche_992_gt3_cup"` ; fin de prompt : headless complet.
- Critère de sortie : rapport dans la plage ; s, les deux temps et le rapport dans « Acquis » et `SPECIFICATIONS.md`.
