# Prompt 08 — Météo et gomme : calculs sans moteur

Modèle : Sonnet, thinking low

- Objectif et périmètre : extraire les calculs purs de deux fichiers.
  - `WeatherLook` → `src/RacingGame.Frontend/Weather/WeatherLookModel.cs` : formules de nuages, pluie, visibilité, lissage. Sortie : `readonly record struct WeatherLookState` avec les valeurs aujourd'hui écrites dans `Environment`, `DirectionalLight3D` et l'uniforme `rg_offroad_wetness`, en unités neutres (couleurs en `Vector4` linéaire, densités, énergies).
  - `RubberOverlay.Build` → `src/RacingGame.Frontend/Track/RubberOverlayGeometry.cs` : projection station/décalage, dédoublonnage des sommets, repliement en pixels. Sortie : tableaux de sommets ISO, indices et UV.
  Le client ne garde que l'application aux objets Godot (`Mesh`, `ImageTexture`, `ShaderMaterial`, `Environment`).
- Fichiers de départ : `src/RacingGame.Client/Assembly/WeatherLook.cs` ; `src/RacingGame.Client/Track/RubberOverlay.cs` (`Build`, `Upload`) ; `src/RacingGame.Client/Track/RubberOverlayVerifier.cs` (vérificateur Godot existant : il doit rester vert au prompt 16).
- Transcription fidèle, comme au prompt 07 : mêmes formules et même ordre. La conversion de repère passe par `CoordinateConverter` à la frontière seulement.
- Tests d'abord : scénario « frontend : météo et gomme » (`src/RacingGame.Physics.Headless/FrontendWeatherScenarios.cs`). Il vérifie :
  - sec et pluie maximale : les valeurs extrêmes du code actuel, relevées dans les constantes et à recopier comme attendues ;
  - lissage monotone ;
  - géométrie d'une bande droite de 100 m : nombre de sommets et d'indices attendus selon l'espacement du code, aucun sommet en double.
- Scénarios d'itération : `RG_ONLY=frontend : météo et gomme` ; fin de prompt : headless complet.
- Critère de sortie : scénario vert ; `WeatherLook.cs` et `RubberOverlay.cs` réduits à l'application Godot.
