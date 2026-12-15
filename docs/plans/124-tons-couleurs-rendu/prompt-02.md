# Prompt 02 — Outil de comparaison capture / photo

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-outil.md](contrat-outil.md).

- Objectif et périmètre : écrire l'outil Python qui mesure une image (statistiques, zones par famille), calcule les cibles depuis des photos, compare des captures d'Unreal ou de Godot à ces cibles et contrôle l'albédo. Aucun moteur lancé, aucun fichier de jeu touché.
- Fichiers de départ : `tools/look/build_luts.py` et `tools/look/test_build_luts.py` (forme d'un outil et de son test dans ce dossier) ; `tools/README.md` (section « Calibrage et mesures »). Le sous-agent ne cherche rien d'autre.
- Ordre : écrire d'abord `tools/look/test_render_compare.py` avec tous les cas de test du contrat (images de synthèse créées dans un dossier temporaire, aucune image versionnée), puis `tools/look/render_compare.py` jusqu'à ce que le test passe, puis `tools/look/render_reference.json` dans son état initial.
- Chaque commande du contrat existe, avec ses sorties et ses codes de retour exacts ; `--help` décrit chaque commande en une ligne. Les seuils et les plages se lisent dans le JSON, jamais dans le code.
- Documentation : une entrée pour l'outil dans `tools/README.md`, section « Calibrage et mesures » (rôle, commande type, test).
- Scénarios d'itération : aucun scénario headless ; `python -I tools/look/test_render_compare.py`.
- Critère de sortie : le test passe ; `python -I tools/look/render_compare.py targets` rend le code 1 avec douze lignes `MANQUE` (trois familles obligatoires pour quatre circuits, listes vides) ; `python -I tools/check_docs.py` sans erreur nouvelle (six erreurs de symbole préexistantes admises : `IFramePublisher`, `TireCamberScenarios`).
