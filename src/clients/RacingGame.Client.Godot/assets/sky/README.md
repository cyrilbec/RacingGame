# Panoramas du ciel

- `kloofendal_48d_partly_cloudy_puresky_4k.hdr` : HDRI 4096×2048 de Greg Zaal, [Poly Haven](https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky), licence CC0. Il sert de ciel, d'éclairage ambiant et de reflets au préréglage Bas. Les autres préréglages utilisent `Assembly/SkyShader.gdshader`, réglé sur ce panorama (`WorldEnvironmentBuilder.ApplySky`).
- Le soleil de l'image est à u = 0,595 (fraction horizontale) et 48° d'élévation. `WorldEnvironmentBuilder` (`WorldEnvironmentBuilder.cs`, constantes `SkySunU` et `SkySunElevationDegrees`) aligne le `DirectionalLight3D` dessus, quel que soit le préréglage. Pour changer de panorama, déposer le `.hdr` ici, mesurer la position du pixel le plus lumineux et mettre à jour le chemin et les deux constantes.
- Si le fichier est absent ou non importé, le jeu utilise un `ProceduralSkyMaterial` et un `DirectionalLight3D` d'élévation 18° (rotation de −18° sur X, 68° sur Y).
- Le dossier est inclus dans l'export Windows par `include_filter` (`export_presets.cfg`).
