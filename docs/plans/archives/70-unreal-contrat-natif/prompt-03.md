# Prompt 03 — Émissions et gerbes sur les vues

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-bascule.md](contrat-bascule.md).

- Objectif : `ARacingTireEmissions` émet `view.effects.spawns` avec les styles `view.effects.styles` ; `ARacingSpray` émet `view.effects.spray_puff_spawn`. Les budgets (`Budgets[][].Take`), masses par particule et styles par surface disparaissent du client.
- Fichiers de départ : `RacingTireEmissions.cpp` (18-78, 162-210, 252-266 ; garder le forçage `-TireSmoke` en le faisant passer par les mêmes compteurs publiés ou en le documentant comme outil de planche), `RacingSpray.cpp` (236-262), `Tests/ParticlesTest.cpp`.
- Validation : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1` ; planche de contrôle facultative : `capture-track-render.ps1 … -TireSmoke 0.02` (statistiques de luminance seulement, aucune image ouverte).
- Critère de sortie : build et tests verts ; plus de `RubberSmokeKg`, `SteamKg`, `SoilDustKg` ni de style par surface dans le client. Essai en jeu à lister : fumée en glisse, poussière et gravier, gerbes sous la pluie.
