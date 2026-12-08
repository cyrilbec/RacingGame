# Prompt 07 — Godot : ciel, soleil et exposition à l'heure choisie

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-eclairage-ciel.md](contrat-eclairage-ciel.md), [contrat-vue-ciel.md](contrat-vue-ciel.md).

- Objectif : appliquer `FrameView.Sky` dans Godot (tableau « Application par les clients », colonne Godot). Mode 0 : aucun changement de comportement.
- À écrire : `src/clients/RacingGame.Client.Godot/Assembly/SkyDriver.cs` (lecture de la vue, conversion par `CoordinateConverter`, soleil, uniforme global `rg_sun_direction`, exposition). Accroches de quelques lignes seulement dans `WeatherLook.cs` (`Apply`, l.58-83 : énergie et couleur du soleil, lumière du brouillard multipliées), `RacingGameRoot.cs` (~l.372, appel avant `WeatherLook`), `WorldEnvironmentBuilder.cs` (`ApplySky` l.251-266 : en mode 1, Bas prend le ciel procédural sans nuages de Moyen) et `SkyShader.gdshader` (direction du soleil lue dans `rg_sun_direction` ; déclarer l'uniforme global dans `project.godot`).
- Ne pas toucher au brouillard volumétrique, à la LUT, au post-traitement ni aux réglages (plan 85).
- Exposition auto active : décaler sa plage (`CameraAttributesPractical`) du même `ExposureOffsetEv`.
- Scénarios d'itération : `RG_ONLY=vue du ciel` ; Godot : compilation C# (`dotnet build` du projet Godot).
- Critère de sortie : compilation verte. Essai en jeu (utilisateur, après le plan) : Road Atlanta, 21 juin, 7 h 00, 13 h 30, 20 h 30.
