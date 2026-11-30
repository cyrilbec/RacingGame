# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Pas de nouvelle fonctionnalité.
- Documentation : `tools/assetto_corsa/README.md` (section « Voitures » : `ac_car_inventory.py`, `ac_car_data.py`, `import_ac_car.py`, tables de `maps/`, mod gardé hors git dans `ac_cars/`) ; `tools/README.md` (une ligne par outil) ; `vehicles/README.md` (clés `frontWheelRadiusMeters` et `importedFrontWheelRadiusMeters`, ajout d'une voiture depuis un mod AC).
- Validation : `./tools/verify-quick.ps1` complet depuis la racine du worktree. Godot est hors du worktree : `-GodotPath C:\Projets\RacingGame\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe` si le chemin par défaut manque ; `-ImportAssets` si des ressources restent à importer. Correction de code délicate : sous-agent `sonnet`.
- Archivage selon `docs/plans/README.md` (fin de plan).
- Essais en jeu à demander à l'utilisateur (Cup, Imola, volant DD) : vue intérieure (écran `gt3` lisible, LED au passage de rapport, essuie-glace, rétroviseurs) ; roues avant plus petites que les arrière, sans flottement ; son moteur, rapports, rupteur, retours de flamme ; adhérence inférieure à la GT3 R ; freinage sans ABS (blocage possible si l'on attaque trop) ; accélération sans antipatinage ; retour de force cohérent.
- Critère de sortie : validation complète verte ; plan archivé ; liste des essais en jeu remise.
