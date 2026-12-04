# Chantier « unreal-carrosserie » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

Suite du plan 46 (« Suite », point 2), écrit le 2026-12-04 dans la même session que le plan 49, sur demande de l'utilisateur (« écris les autres plans tout de suite, dans ce worktree »). Le cadrage n'a pas été reposé : les choix de cette session s'appliquent (rendu d'abord, texte seul généré par script, Porsche 992 Cup à Imola).

## Fiche de cadrage

- **Symptôme** : dans Unreal, la voiture garde les matériaux bruts de l'import glTF : pas de vernis, pas de paillettes, vitres opaques ou plates, disques froids, aucune saleté, aucun film d'eau. Godot fait tout cela (`Vehicle/VehicleSurfaceMaterials.cs`, `VehicleSurfaceState.cs`, `WaterFilm.cs`).
- **Réussi si** : planche `voiture` (vues orbitales) en sec et sous la pluie : vernis avec reflets nets, paillettes au soleil, vitres transparentes et réfléchissantes, jantes métalliques, disques incandescents au-dessus de 450 °C (état forcé), film d'eau qui coule sous la pluie. Essai en jeu : Imola, freinages forts (disques), pluie (film).
- **Priorité** : rendu d'abord.
- **Hors périmètre** : dégâts (plan 54), habitacle (plan 53), gerbes et pare-brise (plan 51).

## Faits établis (2026-12-04)

- Rôles de matériaux dans `content/vehicles/porsche_992_gt3_cup/vehicle.json` l.7-15 : `paint`, `carbon`, `metal`, `rim`, `brakeDisc`, `glass`, `lampLens`, `trim`, avec la liste des noms de matériaux glTF (ex. `EXT_Carpaint_Inst`, `EXT_Disc`, `EXT_Windows`).
- Godot : peinture `flake` 0,6, `clearcoat` 1,0 (`VehicleSurfaceMaterials.cs` l.9-11) ; un matériau par disque (l.84-96) ; incandescence `VehicleSurfaceState.cs` l.152-164 (smoothstep 450-900 °C, énergie 6·g², rouge sombre → orange → blanc jaune) ; saleté, mouillé, poussière de frein, rayures l.65-113 ; film d'eau `WaterFilm.cs` l.12 (gains 0,25 / 0,6 / 0,15, pas max 1/30 s, viewport 256 px) et `WaterFilmStep.gdshader`.
- Données hôte déjà dans l'API C : `tyres.brake_disc_temperature_c`, `weather.rain01`, `rain_rate_mm_per_hour`, dynamique (vitesse, accélération).
- `VehicleVisualInfo` (`src/RacingGame.Host/SessionInfo.cs` l.118-148, `VehicleConfigurationInfo.cs`) n'est pas publié par l'API C. Les plans 51 (balais, pare-brise), 53 (rétroviseurs, écrans, harnais) et 54 (zones de dégâts) en ont besoin : l'API version 4 est faite ici, au prompt 01, parce que c'est le premier plan exécuté qui touche la voiture.
- Unreal : `RacingCarPawn.cpp` (`LoadNodes` l.51-63) lit `nodes.json` ; aucun réglage de matériau à l'exécution. Substrate actif (plan 46).

## Options

| Option | Verdict |
|---|---|
| Garder les instances importées, seulement régler leurs paramètres | Écartée : le maître Interchange n'a ni vernis séparé ni paillettes |
| **Maîtres générés par rôle (Substrate), instances importées re-parentées à l'import** | Retenue : vernis par couche verticale Substrate, paillettes par la brillance (glint) de Substrate, verre fin, textures importées conservées |
| Matériaux faits à la main dans l'éditeur | Écartée : règle « texte seul » |

## Pré-mortem

- Le re-parentage perd les textures importées → copie explicite des paramètres de texture par nom (contrat), journal des paramètres non retrouvés.
- Paillettes invisibles ou scintillantes (TSR) → paramètres de densité et de taille réglables sur planche, contrôle à l'œil en mouvement à l'essai en jeu.
- Verre trop coûteux (translucidité Lumen) → mode de translucidité par préréglage.
- Film d'eau mal projeté (canal UV) → même canal UV que Godot, motif de diagnostic.

## Questions ouvertes

- Paillettes de la brillance Substrate en 5.8 : nom exact de l'entrée à relever dans les en-têtes (prompt 04).
