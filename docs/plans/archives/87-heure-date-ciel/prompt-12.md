# Prompt 12 — Finalisation

Modèle : Haiku, thinking low

- Objectif : validations complètes, documentation, archivage ; pas de nouvelle fonctionnalité.
- Documentation : `docs/ARCHITECTURE.md` (une ligne : l'hôte calcule le ciel, bloc `SkyView`) ; `src/RacingGame.Host/README.md` si non fait au prompt 06.
- Validation : suite headless complète, puis `./tools/verify-quick.ps1` complet depuis la racine (`-Client all` si Unreal est présent). Échec : correction confiée à un sous-agent `sonnet` demandé explicitement.
- Archivage : checklist de fin de plan de `docs/plans/README.md`.
- Essais en jeu à lister à l'utilisateur, dans Godot puis dans Unreal :
  - Road Atlanta, « Actuel » : identique à `main` ;
  - Road Atlanta, 21 juin, à 7 h 00, 13 h 30 et 20 h 30 : soleil couchant au nord-ouest, ombres longues, ciel orangé, exposition sans pompage ;
  - Road Atlanta, 21 décembre, 16 h 30 : soleil bas au sud-ouest ;
  - Imola, 21 juin, 13 h 30, puis Long Beach, 21 juin, 19 h 30 ;
  - à l'aube : repérer les ombres peintes dans les textures, contraires au soleil (sonde visuelle) ;
  - pluie forte à 19 h 30.
- Critère de sortie : tout est vert, le plan est archivé et l'essai est demandé.
