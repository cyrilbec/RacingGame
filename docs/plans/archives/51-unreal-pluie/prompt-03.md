# Prompt 03 — Gerbes et brume

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-effets.md](contrat-effets.md) (« Gerbes », « Brume »), [contrat-particules.md](contrat-particules.md).

- Objectif et périmètre : `ARacingSpray` (bassin des gerbes, bassin de la brume), `M_RgSpray`, `M_RgSprayMist`, constantes reportées de `SprayView.cs`. — essai en jeu
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Gameplay/SprayView.cs` (référence), `src/RacingGame.Host.Native/include/rg_frame_view.h` (`rg_spray_car_view` l.~293, `rg_spray_puff_view` l.~302), `RacingCarPawn.cpp` (pose des roues).
- Scénarios d'itération : `build.ps1`, `build-materials.ps1`, `test.ps1`. La capture est à l'arrêt : sans débit, le contrôle visuel se fait à l'essai en jeu. Ajouter un forçage de capture `spray` (débit imposé de 2 kg/s par roue, arc et jet) et capturer `-Views car -State pluie` (vues du plan 50).
- Critère de sortie : contrôle à l'œil sur `arriere34` avec le forçage : arc et jet visibles derrière les roues arrière, brume diffuse ; essai en jeu listé.
