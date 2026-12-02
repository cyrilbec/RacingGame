# Prompt 04 — Correctifs de l'import relevés sur Sebring

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-fixture.md](contrat-fixture.md).

- Objectif : corriger les défauts listés dans la troisième ligne « Acquis » du prompt 01, s'ils viennent de l'outil d'import (`tools/assetto_corsa/*.py`). Liste « aucun » : rendre `Fait` sans rien modifier ni commiter.
- Pour chaque défaut dû à l'import : un test qui le reproduit dans `test_import_ac_track.py` (nouvelle option de `build_mod` si besoin, défaut inchangé), qui échoue avant le correctif et passe après. Les tests existants et leurs valeurs ne changent pas.
- Cause hors de l'outil (IA, physique, chargeur C#, Godot) : ne pas corriger ; décrire cause et symptôme dans les « Acquis ». Tour IA invalide pour la carte de gomme : Sebring partira avec `-SkipMaps` pour la gomme seule, à signaler.
- Lenteur : si l'import Sebring dépassait 30 min au prompt 01, une optimisation est permise (par exemple ne pas relire en entier un KN5 sans maillage physique) à condition que les sorties restent identiques à l'octet sur le mini-mod.
- Fichiers de départ : ceux que cite le défaut ; `import_ac_track.py` (`collect_geometry` ~163, `build_route` ~244, `build_obstacles` ~352) et `ac_visual.py` (`export_textured_glb` ~291) en premier.
- Vérification sur Sebring : relancer l'étape 2 du prompt 01 (sortie dans `$env:TEMP\rg-ac\stages\sebring`, textures de l'« Acquis » du prompt 01), puis `--stage sebring` en headless, comme au prompt 01.
- Validation : tests de l'outil, puis `./tools/verify-quick.ps1 -HeadlessOnly`.
- Critère de sortie : chaque défaut corrigé avec son test, ou classé hors outil avec sa cause.
