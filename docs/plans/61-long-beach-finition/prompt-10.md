# Prompt 10 — Pneus aux échappatoires

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-outils.md](contrat-outils.md).

- Objectif : piles de pneus `TIRES.*` remplacées par `tyre` instanciés et colonnes au loin, couleurs d'origine reprises.
- Clé `objects.families` de `lots/long_beach.json` (noms d'images relevés dans le GLB). Pneus qui ne sont pas des piles régulières : conservés.
- Contrôles : chaîne deux fois ; `verify_trackside.gd` ; écart d'emprise p95 < 0,15 m.
- Critère de sortie : planche `lb-p10` ; instances et `gpu_ms` dans « Acquis ».
