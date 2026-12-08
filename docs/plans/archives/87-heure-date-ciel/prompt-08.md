# Prompt 08 — Unreal : soleil, atmosphère et exposition à l'heure choisie

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-eclairage-ciel.md](contrat-eclairage-ciel.md), [contrat-vue-ciel.md](contrat-vue-ciel.md).

- Objectif : appliquer `rg_sky_view` dans Unreal (colonne Unreal du contrat). Mode 0 : rotation `FRotator(-48, 214.2, 0)` et exposition 10–15,5 inchangées.
- À écrire : `Source/RacingGame/RacingSky.cpp` et `.h` (fonction appelée par `ARacingEnvironment::Tick`). Accroches de quelques lignes dans `RacingEnvironment.cpp` (rotation l.56 ; intensité du soleil l.258 ; inscattering du brouillard l.262-268 ; exposition auto l.81-100). Chemins sous `src/clients/RacingGame.Client.Unreal/`.
- Repère : vecteur Unreal = (x, −y, z) du vecteur ISO ; la lumière pointe vers `−SunDirection` ; `SkyAtmosphere` garde la lumière comme soleil d'atmosphère. Recapturer le `SkyLight` quand la direction change de plus de 0,5°.
- Ne toucher ni au post-traitement hors exposition, ni à la LUT, ni aux réglages (plan 85).
- Frontière : chaque champ de `SkyView` est maintenant lu par les deux clients. Scénarios d'itération : `RG_ONLY=frontière|vue du ciel` ; contrôles Unreal de `./tools/verify-quick.ps1 -Client unreal` si le moteur est présent (absent : `AVERT` à signaler).
- Critère de sortie : frontière verte, compilation Unreal verte. Lancer `./tools/unreal/prepare.ps1` avant de proposer l'essai.
