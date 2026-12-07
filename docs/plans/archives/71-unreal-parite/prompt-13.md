# Prompt 13 — Import de la peluche sous Unreal

Modèle : Haiku, thinking medium

- Objectif : `tools/unreal/import_content.py` importe le modèle de la peluche de chaque voiture (`visual.keychain.model` de `content/vehicles/<voiture>/vehicle.json`, chemin relatif au dossier de la voiture, par exemple `props/capybara_plush.glb`) ; absent ou `enabled` faux : rien.
- Points d'entrée : `vehicle_glb` (~115, lecture de `vehicle.json`), `import_glb` (~95), `object_pipelines` (~36), boucle des voitures de `main` (~711-718). Importer après `configure_vehicle_meshes`, dans `/Game/Imported/VehicleProps/<voiture>/<nom du fichier sans extension>` (dossier frère de `Vehicles/`, que `vehicle_static_meshes` et `check_vehicle` ne parcourent pas).
- Journal `RG_IMPORT keychain <voiture> : <n> objets` ; clé `keychain` (dossier d'import ou `null`) dans `vehicles[<voiture>]` de `import-report.json`. Rien sous `Content/` n'est commité.
- Validation : `./tools/unreal/import-content.ps1 -Vehicle porsche_992_gt3_cup,mercedes_amg_gt3`, journal filtré sur `RG_IMPORT`. Unreal absent : `Bloqué (outillage : Unreal)`.
- Critère de sortie : l'import réussit pour les deux voitures, le rapport donne les dossiers de peluche et les maillages de la voiture sont inchangés (mêmes comptes qu'avant). Pas d'essai en jeu (le prompt 05 pose la peluche).
