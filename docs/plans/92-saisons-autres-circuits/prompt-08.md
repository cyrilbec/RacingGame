# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Objectif : validations complètes, documentation, archivage ; pas de nouvelle fonctionnalité.
- Documentation : `content/vegetation/README.md` (variantes d'Imola, floraison, bornes de discrétion, `check_phenology.py --site`) ; skill `import-circuit` : la porte `check_phenology.py --site` pour tout nouveau circuit.
- Validation : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine. Échec : correction par un sous-agent `sonnet` demandé explicitement.
- Archivage : checklist de fin de plan (`docs/plans/README.md`) ; mettre à jour `docs/plans/87-heure-date-ciel/contexte.md` (ou son archive) : chantier terminé.
- Essais à lister, dans Godot puis Unreal :
  - Imola, à 14:00, les 15 janvier, 20 avril, 15 juillet et 10 novembre ;
  - Long Beach, le 25 mai, jacarandas en fleurs ;
  - Daytona et Sebring, le 15 mars et le 15 janvier : changements discrets ;
  - forêts lointaines en automne à Road Atlanta et à Imola ;
  - pluie de nuit en novembre à Imola, qui combine les quatre plans.
- Critère de sortie : tout est vert, le plan est archivé et l'essai est demandé.
