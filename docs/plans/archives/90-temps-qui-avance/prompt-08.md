# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Objectif : validations complètes, documentation, archivage ; pas de nouvelle fonctionnalité.
- Documentation : `src/RacingGame.Physics.Headless/README.md` (contrôle « ciel : horloge de séance »), README du rejeu s'il décrit le format.
- Validation : suite headless complète, puis `./tools/verify-quick.ps1 -Client all` depuis la racine. Échec : correction par un sous-agent `sonnet` demandé explicitement.
- Archivage : checklist de fin de plan (`docs/plans/README.md`).
- Essais à lister, dans Godot puis Unreal :
  - Road Atlanta, coucher de soleil complet en ×30 (de 19:30 à 21:30) : ombres, ciel, allumage des phares et du circuit, apparition des étoiles ;
  - nuit à Sebring en ×60, la lune qui se lève ;
  - pause : l'heure s'arrête ;
  - rejeu de la séance : même instant ;
  - heure locale au HUD.
- Critère de sortie : tout est vert, le plan est archivé et l'essai est demandé.
