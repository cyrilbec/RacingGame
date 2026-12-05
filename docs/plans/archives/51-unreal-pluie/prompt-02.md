# Prompt 02 — Gouttes de pluie

Modèle : Sonnet, thinking low.

Contrats à lire : [contrat-effets.md](contrat-effets.md) (« Gouttes »), [contrat-particules.md](contrat-particules.md).

- Objectif et périmètre : `ARacingRain` et `M_RgRain`, nombres du préréglage courant, masquage en vue intérieure. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Gameplay/RainParticles.cs` (référence), `RacingParticlePool.h/.cpp` (prompt 01), `RacingEnvironment.cpp` (pluie lissée, vent), `RacingRenderQuality.cpp`.
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `capture-track-render.ps1 -Tag p02 -State pluie -Quality Haut`.
- Critère de sortie : contrôle à l'œil sur `depart` et `ciel` : traînées fines et inclinées par le vent, sans carrés visibles ; `gpu_ms` relevé dans les Acquis.
