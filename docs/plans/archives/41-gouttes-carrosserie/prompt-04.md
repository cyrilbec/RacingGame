# Prompt 04 — Script Godot de contrôle du film

Modèle : Haiku, thinking medium (script GDScript guidé par les uniforms du contrat).

Contrats à lire : [contrat-film.md](contrat-film.md).

- Objectif et périmètre : écrire `tools/verify_water_film.gd`, un script Godot qui crée un `WaterFilm`, injecte une accélération de freinage puis un virage pendant plusieurs images, et vérifie : pas d'erreur de shader, film non nul après pluie, dérive vers l'avant au freinage (centre de masse de l'épaisseur en `v` plus petit qu'au départ), dérive latérale en virage, bornes [0, 1]. Enregistre une capture dans `artifacts/gouttes-carrosserie/film.png`.
- Fichiers de départ : `tools/verify_tire_emissions.gd` (structure à reprendre : chargement de scène, lecture de l'état, sortie console). Classe `WaterFilm` et shader du prompt 01.
- Scénarios d'itération : aucun `RG_ONLY`. Contrôle : lancer uniquement ce script avec la console Godot `Godot_exe/Godot_v4.7.2-stable_mono_win64_console.exe` (chemin par défaut, `--path src/RacingGame.Client --script tools/verify_water_film.gd`), pas toute la validation.
- Critère de sortie : le script sort avec 0 et imprime `PASS` pour chacun des 5 contrôles.
