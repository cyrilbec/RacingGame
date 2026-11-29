# Prompt 16 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : finalisation seulement, aucune fonctionnalité.
  - Lancer `./tools/verify-quick.ps1` complet depuis la racine (`-ImportAssets` si des ressources restent à importer). En cas d'échec, appliquer l'escalade de `.claude/skills/launch-plan/SKILL.md`. Une correction délicate est confiée à un sous-agent `sonnet` demandé explicitement.
  - Vérifier que `src/RacingGame.Frontend/README.md` et `src/RacingGame.Host/README.md` existent (rôle, types publics, règle de dépendance, lien vers `docs/portage-moteur.md`) ; les écrire sinon.
  - Archiver le plan selon `docs/plans/README.md`.
- Essais en jeu à lister pour l'utilisateur (comparaison avec `main`, voiture et circuit par défaut) :
  - Premier lancement : réglages météo, gomme et fréquence conservés depuis les anciens `.cfg`.
  - Un tour complet : conduite, chrono et delta identiques.
  - Chaque vue caméra (poursuite, capot, intérieure, libre) et les rétroviseurs.
  - Volant : FFB (gain, plafond, test du menu), palettes, reset.
  - Pluie : look météo, essuie-glaces, piste mouillée.
  - Gomme et traces visibles.
  - Rejeu depuis le menu et par `--replay`.
- Scénarios d'itération : aucun ; validation complète comme ci-dessus.
- Critère de sortie : `verify-quick.ps1` complet vert, plan archivé, liste d'essais remise.
