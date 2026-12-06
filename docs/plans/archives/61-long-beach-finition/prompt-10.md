# Prompt 10 — Pneus aux échappatoires

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : piles de pneus `TIRES.*` remplacées par `tyre` instanciés et colonnes au loin, couleurs d'origine reprises.
- Clé `objects.families` (noms d'images de l'inventaire), en fragment de lot, sur le modèle de `lots/sebring.json`. Pneus qui ne sont pas des piles régulières : conservés.
- Données seules ; aucun code. La chaîne et l'écart d'emprise (p95 < 0,15 m) sont contrôlés au prompt 21.
- Contrôles : `python -I -m json.tool` sur chaque JSON modifié ; python -I -m unittest discover -s tools/content/trackside -p "test_*.py" ; `python -I tools/check_plans.py`.
- Critère de sortie : familles retenues et écartées dans « Acquis ».
