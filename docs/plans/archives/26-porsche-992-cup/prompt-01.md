# Prompt 01 — Inventaire du mod

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : écrire l'outil d'inventaire en lecture seule et remplir `contrat-inventaire.md`, pour que plus aucun prompt n'ouvre les binaires du mod.
- Avant tout : ajouter `ac_cars/` à `.gitignore` (le mod n'est jamais commité).
- Fichiers de départ : `tools/assetto_corsa/kn5.py` (`Kn5` ~l.67, `Kn5Node` ~l.25), `tools/fmod_bank_inspect/Program.cs` (usage ~l.2-3), `ac_cars/bny_porsche_992_gt3_cup/` (`*.kn5` principal, `animations/`, `data/digital_instruments.ini`, `skins/`, `sfx/GUIDs.txt`, `sfx/*.bank`).
- Créer `tools/assetto_corsa/ac_car_inventory.py` : sortie Markdown avec les sections du contrat, dans l'ordre. Python lancé avec `-I`, chemins passés en argument. Le kn5 fait 140 Mo : lecture en flux, pas de copie des textures.
- Positions : matrices locales composées jusqu'à la racine (repère AC, m).
- Coller la sortie dans les sections « À remplir » du contrat (remplacer la ligne « À remplir : … » de chaque section ; 150 lignes au plus en tout : ne garder que les nœuds utiles, regrouper les familles nombreuses).
- `fmod_bank_inspect` : le lancer sur la banque du mod (avec `Master.bank` de `vehicles/2024_porsche_992_gt3_r/audio/` si l'outil l'exige) ; ne garder que les noms d'événements et de paramètres.
- Scénarios d'itération : aucun (Python seul) ; fin de prompt : headless complet (`AGENTS.md`).
- Critère de sortie : les cinq sections sont remplies ; noms des quatre roues, du volant, de l'essuie-glace, des rétroviseurs et de l'écran identifiés, ou absence notée ; `git status` ne montre pas `ac_cars/`.
