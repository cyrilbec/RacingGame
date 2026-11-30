# Prompt 21 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : finalisation seulement, aucune fonctionnalité.
  - Lancer `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si des ressources restent à importer). En cas d'échec, appliquer l'escalade de `.claude/skills/launch-plan/SKILL.md`. Une correction délicate est confiée à un sous-agent `sonnet` demandé explicitement.
  - Vérifier que les cinq scénarios « frontière : … » sont dans la suite headless et que `src/RacingGame.Host/README.md` et `docs/ARCHITECTURE.md` décrivent les trois surfaces.
  - Archiver le plan selon `docs/plans/README.md`.
- Essais en jeu à lister pour l'utilisateur (comparaison avec `main`, voiture et circuit par défaut) :
  - Premier lancement : réglages météo, gomme, fréquence, profils conservés.
  - Un tour complet : conduite, chrono, delta, HUD pneus (températures, usure, cellules, méplats), tableau de bord, voyants.
  - Chaque vue caméra (poursuite, capot, intérieure, libre), rétroviseurs, mouvements de tête.
  - Pluie : ciel, essuie-glaces, pare-brise, piste mouillée, ligne météo du HUD.
  - Gomme et traces visibles ; dégâts (déformation, pièces détachées, voyant) ; fumée de pneus.
  - Volant (non-régression, code non migré) : détecté, FFB sur piste, palettes, reset (essai matériel).
  - Rejeu depuis le menu et par `--replay` ; son FMOD ; sélection de véhicule et réglages par véhicule.
- Scénarios d'itération : aucun ; validation complète comme ci-dessus.
- Critère de sortie : `verify-quick.ps1` complet vert, plan archivé, liste d'essais remise.
