# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

- **Objectif et périmètre** : documentation, validation complète et archivage, sans nouvelle fonctionnalité.
- **Documentation :**
  - `docs/ARCHITECTURE.md` : modules (adversaires dans la session), « Threads », « Points d'extension » (`ISimulationStateStore`, `IExternalContactTarget`, `OpponentRequest`), « Couplages à surveiller » (`AdvancesTrackState`, `MaxOpponents`).
  - `src/RacingGame.Host/README.md` : `FrameView.Opponents`, `SessionInfo.Opponents`, `--opponents`.
  - `src/RacingGame.Physics/README.md` : instantané (ajouter un champ à un composant = l'ajouter à `Save` et `Load`) et collisions entre voitures.
  - `docs/portage-moteur.md` : adversaires dans la vue.
- **Validation** : `./tools/verify-quick.ps1` complet depuis la racine. Une correction de code délicate passe par un sous-agent `sonnet`.
- **Archivage** : `git mv docs/plans/29-multi-vehicule docs/plans/archives/`, liens corrigés, commit.
- **Essai en jeu à demander** : 5 adversaires IA à Imola avec la 992 GT3 R.
  - Départ et premier virage : contacts sans rebond ni interpénétration visibles.
  - Fréquence physique tenue (panneau F8 : aucun lot abandonné).
