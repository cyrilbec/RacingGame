# Prompt 11 — Unreal : phares, feux, tableau de bord et circuit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-feux-voitures.md](contrat-feux-voitures.md), [contrat-eclairage-circuits.md](contrat-eclairage-circuits.md), [contrat-vue-nuit.md](contrat-vue-nuit.md).

- Objectif : comme le prompt 09, côté Unreal. Projecteurs en candela sur `ARacingCarPawn` et `ARacingOpponentPawn` (bit 4) ; lentilles et stop émissifs (paramètre des matériaux créé par `tools/unreal/rg_car_materials.py`) ; tableau de bord (`RacingDashboard.cpp` l.96-112) × `EmissiveScale` × `nightDim` ; lumières, appareils et émissifs de `night_lights.json` (import par `tools/unreal/rg_look_import.py`, sur le modèle de `lights()` l.661).
- MegaLights : activé si la sonde A le recommande (`Config/DefaultEngine.ini`), sinon plafond de sources réelles.
- Ombres : phares du joueur si F+18 est actif ; aucune pour les adversaires.
- Frontière : chaque champ de nuit est maintenant lu par les deux clients. Scénarios d'itération : `RG_ONLY=frontière|vue du ciel`.
- Critère de sortie : frontière verte, compilation Unreal verte, `./tools/unreal/prepare.ps1` propre.
