# Prompt 08 — Habitacle : écran, LED, essuie-glace, rétroviseurs

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-modele.md](contrat-modele.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : l'habitacle de la Cup fonctionne comme celui de la GT3 R, avec l'écran `gt3` (pas de nouvelle classe).
- Fichiers de départ : blocs `dashboardDisplay` (~l.500-509), `dashboardLights` (~l.519-569), `visual.wipers`, `visual.nodes`, `visual.tireDeformation`, `visual.cabinLighting` de `2024_porsche_992_gt3_r/vehicle.json` ; `src/RacingGame.Client/Vehicle/VehicleDashboardDisplay.cs` (~l.50-84, UV) ; `VehicleWiper.cs` (~l.69-87) ; `DashboardDisplayConfiguration.cs` (~l.25-45, pages de `gt3`) ; sections « LED et écran » et « Nœuds animés » de l'inventaire.
- `dashboardDisplay` : `layout` `gt3` (la Cup a, comme la GT3 R, un écran couleur Porsche de 10,3 pouces), nœud d'écran de l'inventaire, `uvOrigin`/`uvSize` tirés de la boîte UV du maillage (même convention que la GT3 R, `uvTransposed` si l'écran est tourné), rapport largeur/hauteur en pixels égal à celui du maillage.
- `dashboardLights` : `segmentBar` sur les nœuds LED du mod (nombre et seuils de `digital_instruments.ini`), indicateur de carburant si son nœud existe ; ni lampe ABS ni lampe TC (aides non montées).
- Essuie-glace : lame = nœud ciblé par `car_wiper.ksanim`, `sweepAngleDeg` et `restAngle` de la GT3 R ; `WiperPivot`/`WiperMotor` dans `model.tscn`.
- `visual.nodes` (harnais, filet, rétroviseurs, pare-brise) et `tireDeformation.tireMeshes` d'après l'inventaire ; une entrée sans nœud est omise si le schéma le permet, et listée dans le compte rendu.
- Scénario : un cas « tableau de bord : écran gt3 de la 992 Cup » dans `DashboardScenarios.cs`, sur le modèle du cas AMG (~l.157) : gabarit `gt3`, nœud attendu, UV dans [0, 1], LED croissantes.
- Scénarios d'itération : `RG_ONLY="tableau de bord|contrat"` ; fin de prompt : headless complet.
- Critère de sortie : scénarios verts. Essai en jeu (vue intérieure : écran lisible et droit, LED, essuie-glace sur la vitre, rétroviseurs) noté pour le prompt 11.
