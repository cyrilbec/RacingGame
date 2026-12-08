# Prompt 10 — Chaîne complète et 15 couples

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-trajectoire.md](contrat-trajectoire.md), [contrat-preuve.md](contrat-preuve.md).

- Objectif : `tools/ai/precompute-optimal.ps1 [-Vehicle <id>] [-Stage <id>] [-Parallel <n>]` : pour chaque couple voiture × circuit en boucle, `--export-mltp` → `cli.py identify` → `validate` (échec = arrêt du couple, message clair) → `solve` → `--ai-optimal-refine` ; journal des durées par étape ; reprise possible (un couple à jour est sauté, empreinte).
- Lancer les 15 couples ; commiter les 15 `.optimal.json` (pas les `artifacts/`).
- Mesurer la durée totale ; si elle dépasse le budget du contrat, réduire d'abord les balayages d'affinage, puis le parallélisme interne ; noter les valeurs retenues.
- Scénarios d'itération : `RG_ONLY=tour optimal`.
- Critère de sortie : 15 fichiers, « tour optimal : fichiers à jour » vert, tableau (couple, théorique, roulé, écart, durée) en une ligne de synthèse dans « Acquis » (min / max de l'écart, durée totale).
