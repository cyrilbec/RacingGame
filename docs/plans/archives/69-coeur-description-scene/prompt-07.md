# Prompt 07 — Import Unreal par la DLL, fin de RacingTscn

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-natif-scene.md](contrat-natif-scene.md) (section « Ajouts du prompt 07 ») et [contrat-scene.md](contrat-scene.md) (même section).

- Objectif : `tools/unreal/rg_scene.py` (ctypes) ; l'import lit la description au lieu de recopier les règles ; le client Unreal lit l'œil et le pivot dans `rg_vehicle_visual_info`, et le reste des données de `model.tscn` dans le JSON de `rg_content_describe_vehicle` (étendu avant ce prompt, voir « Données lues par `RacingTscn` ») ; `RacingTscn.cpp` et `RacingTscn.h` sont supprimés.
- Fichiers de départ : `tools/unreal/rg_ground_import.py` (`classify` ~40 → familles de la description), `rg_grass.py` (reconnaissance de l'herbe, constantes → `grass`), `rg_vegetation_import.py` (`read` ~24, `place` ~256 → `plants`), `import_content.py` (lecture du véhicule ~110-125), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingTscn.cpp`, ses appelants (grep `RacingTscn`), `RacingGrass.cpp` (constantes ~12-23 : rayon 80 m, densité clairsemée 40 m désormais lues de l'import), `RacingHostApi.cpp` (contrôle de taille ~75-79).
- Si ctypes échoue dans l'éditeur, utiliser le repli `rg_bench --describe-stage` du contrat et le noter dans le compte rendu.
- Validation : `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`, puis `./tools/unreal/import-content.ps1 -Stage sebring -Vehicle porsche_992_gt3_cup` ; comparer `import-report.json` avant et après (mêmes matériaux re-parentés, même nombre d'arbres). Unreal absent : `Bloqué (outillage : Unreal)`.
- Critère de sortie : aucune règle de classement ni de placement dans `tools/unreal/*.py`, aucun `RacingTscn` dans `Source/`, tests Unreal verts. Essai en jeu à lister : Sebring sous Unreal identique à l'œil, herbe à 80 m.
- Données de `model.tscn` lues par le client (dimensions cibles, groupe de volant, transformations des nœuds : balais, moteur, pivots de roue, volant) : tableau de correspondance de la section « Ajouts du prompt 07 » de `contrat-natif-scene.md` ; le C++ lit le JSON de `rg_content_describe_vehicle` (chargeur de `RacingHostApi.cpp`, `rg_content_free` après lecture), une fois par véhicule.
