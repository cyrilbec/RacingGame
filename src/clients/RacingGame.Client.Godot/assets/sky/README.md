# Panoramas du ciel

- `kloofendal_48d_partly_cloudy_puresky_4k.hdr` : HDRI 4096×2048 de Greg Zaal, [Poly Haven](https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky), licence CC0. Il sert de ciel, d'éclairage ambiant et de reflets à la spéciale.
- Le soleil de l'image est à u = 0,595 (fraction horizontale) et 48° d'élévation. `WorldEnvironmentBuilder` (`WorldEnvironmentBuilder.cs`, constantes `SkySunU` et `SkySunElevationDegrees`) aligne le `DirectionalLight3D` dessus. Pour changer de panorama, déposer le `.hdr` ici, mesurer la position du pixel le plus lumineux et mettre à jour le chemin et les deux constantes.
- Si le fichier est absent ou non importé, le jeu retombe sur le ciel procédural et l'ancien soleil (élévation 18°).
- Le dossier est inclus dans l'export Windows par `include_filter` (`export_presets.cfg`).
