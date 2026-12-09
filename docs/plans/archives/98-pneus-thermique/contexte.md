# Chantier « pneus-thermique » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-09)

- **Symptôme** : en roulage, les pneus restent vers 30-37 °C alors que la fenêtre de grip des slicks GT3 et Cup est 65-100 °C (`optimalMinC`/`optimalMaxC` des trois véhicules). En roulage, la surface d'un slick GT3 est plutôt à 75-90 °C (pyromètre) et l'air intérieur à 60-70 °C : ordres de grandeur connus, pas des données de manufacturier.
- **Réussi si** : sur Imola, avec le 992 GT3 R mené par l'IA, au départ à froid (20 °C, sans couvertures), la température moyenne de surface des quatre pneus est encore sous 65 °C à la fin du tour 1, au-dessus à la fin du tour 3, et entre 65 et 100 °C à la fin du tour 4 ; la pression à chaud est à ±0,15 bar de `nominalPressureBar`. En jeu : grip réduit au premier tour, stable ensuite ; avec couvertures, grip plein dès le départ.
- **Priorité** : fidélité physique.
- **Hors périmètre** : aucun déclaré par l'utilisateur. Le plan laisse de côté la température de piste chauffée par le soleil (route = air) et l'affichage de la masse et de l'air intérieur dans le HUD (la surface reste la température affichée).
- **Demande ajoutée** : couvertures chauffantes réglables dans le launcher ; la MLTP et le tour optimal les règlent sur la température optimale (milieu de la fenêtre, par essieu).

## Faits établis (2026-12-09)

- Bilan d'énergie du modèle actuel (`TireSpatialState.Step`, `VehicleSimulator.TireForces.cs` ~186-195) : chauffage par flexion de la carcasse `N²/(2k)·v·0,01` ≈ 10 W par pneu (réel : 2 à 3 kW par hystérésis) ; travail de glissement ≈ 3-4 kW en moyenne sur un tour ; refroidissement ≈ 170 W/°C à 40 m/s (9 500 J/°C × 0,018/s). Équilibre ≈ air + 17 °C, cohérent avec le symptôme.
- La pression suit `nominal × (273,15 + T)/(293,15)` sur la pression relative (faux : la loi des gaz s'applique en absolu) et `nominalPressureBar` sert à la fois de pression à froid et de pression de grip : un pneu chaud est pénalisé (≈ −3,6 % à 80 °C).
- Température de l'air : constante `AmbientTireTemperatureC = 20` (`VehicleSimulator.Tires.cs:22`) ; la météo porte `WeatherSample.AirTemperatureC` (`StageSetup.Weather`) mais ne la transmet pas aux pneus.
- La pression n'est réglable ni par le joueur ni par le setup (seul `nominalPressureBar` du manifeste).
- MLTP : `MltpIdentificationRuns.Warm` chauffe 60 à 300 s en huit et accepte une température stabilisée (`settled`) sous la fenêtre ; le solveur Python suppose un grip constant à chaud ; `LapSimulation.Run` roule 1 tour d'échauffement (`OptimalLapSearch.WarmupLaps = 1`).
- Scénarios sensibles : `TireThermalScenarios.BrakingHeat` (élévation de bande < 15 °C au freinage : conçu pour le modèle à une couche), `SolverFingerprintScenarios` (`fingerprints/solver.json`), `JsonContextScenarios` (empreintes « vehicle:* »), `MltpExportScenarios` (`ggvWarm`), `WetTireScenarios` l.81 (égalité du modèle pneu pluie), `FrontierePneusScenarios`.

## Options étudiées

| Option | Contenu | Décision |
|---|---|---|
| A. Recalibrer la constante 0,01 | 4 prompts | Écartée : sans base physique, pression à chaud toujours pénalisante |
| B. Modèle à une couche corrigé | hystérésis, pression absolue, air, couvertures | Écartée : la surface (toute la masse du pneu) réagit trop lentement en courbe |
| C. Trois nœuds (surface, masse, air intérieur) | modèle TRT, plus tout B | **Retenue** (utilisateur, 2026-12-09) |

Source de l'option C : F. Farroni, D. Giordano, M. Russo, F. Timpone, « TRT: thermo racing tyre a physical model to predict the tyre temperature distribution », *Meccanica* 49 (2014) 707-723. Surface chauffée par le glissement, masse par l'hystérésis, air intérieur qui fixe la pression ; échanges par conduction et convection. Ici simplifié : 24 cellules de surface existantes, un nœud de masse (l'actuel `_carcassC`), un nœud d'air.

## Décisions

- 2026-12-09 : bloc de manifeste facultatif `thermal` dans `frontModel`/`rearModel`. Absent : ancien modèle, identique au bit (preuve : empreinte du solveur inchangée tant que `content/` n'a pas le bloc). Les trois véhicules le reçoivent au prompt de calibrage, qui recale alors les empreintes.
- 2026-12-09 : `nominalPressureBar` devient, avec le bloc, la pression visée à chaud ; `thermal.coldPressureBar` est la pression relative à froid à 20 °C.
- 2026-12-09 : la température de l'air des pneus est celle du premier échantillon météo de la session, constante pendant la session (la dérive de l'air sur une session est lente) ; la route est à la température de l'air.
- 2026-12-09 : couvertures = température de départ de la surface, de la masse et de l'air intérieur, au départ et à chaque `Reset` ; option `session.tireBlankets` (0 = sans, 40-100 °C) ; rejouée par `ReplayConditions`.
- 2026-12-09 : `BrakingHeat` est révisé au prompt 01 (critère sur la masse, la surface pouvant monter vite) : décision de conception, pas un assouplissement.
- Le plan 97 (tour optimal) touche peut-être `LapSimulation`/`OptimalLapSearch` : vérifier les conflits avant de fusionner.

## Pré-mortem

- Calibrage impossible dans les bornes physiques → bornes dans le contrat, prompt 04 en Sonnet high, compte rendu des valeurs.
- Surface trop nerveuse (grip qui saute d'un virage à l'autre) → essai en jeu au prompt 04 et à la finalisation.
- Coût du pas → banc obligatoire à la finalisation.
- MLTP ou IA plus lentes avec le nouveau grip → prompt 06 avec couvertures, `ggvWarm` intouché.
