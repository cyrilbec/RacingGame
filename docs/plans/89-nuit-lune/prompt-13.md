# Prompt 13 — Finalisation

Modèle : Haiku, thinking low

- Objectif : validations complètes, documentation, archivage ; pas de nouvelle fonctionnalité.
- Skill `import-circuit` (`.claude/skills/import-circuit/SKILL.md`) : étape « éclairage de nuit » (méthode de `night_lights.json`, `python -I tools/content/check_night_lights.py` dans les portes) ; sans fichier, circuit sombre hors phares.
- Documentation : `content/vehicles/README.md` (bloc `lamps`), README du format des spéciales (`night_lights.json`), `docs/ARCHITECTURE.md` si une ligne du plan 87 décrit `SkyView`.
- Validation : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine. Échec : correction par un sous-agent `sonnet` demandé explicitement.
- Archivage : checklist de fin de plan (`docs/plans/README.md`).
- Essais à lister, dans Godot puis Unreal :
  - Sebring : pleine lune 2026-03-03 à 23:00, nouvelle lune 2026-03-19 à 23:00 ;
  - Long Beach à 23:00 : peloton, sec puis pluie forte ;
  - Daytona à 22:00 : anneau éclairé et intérieur sombre ;
  - Road Atlanta au crépuscule (20:45) : allumage des phares et du circuit ;
  - lune masquée par les nuages et le relief ;
  - tableau de bord lisible et non éblouissant ;
  - « Actuel » identique.
- Critère de sortie : tout est vert, le plan est archivé et l'essai est demandé.
