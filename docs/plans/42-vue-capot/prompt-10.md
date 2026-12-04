# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Aucune nouvelle fonctionnalité.
- Documentation :
  - `src/RacingGame.Client/vehicles/README.md` : bloc `hoodCamera`, marqueur `HoodCamera` ;
  - `src/RacingGame.Physics.Headless/README.md` : scénarios du support de caméra capot ;
  - `src/RacingGame.Client/controls.md` : FOV en vue capot ;
  - `docs/ARCHITECTURE.md` : une ligne pour le support de caméra, présentation calculée à la cadence physique, si la section des présentations le prévoit.
- Première validation du plan (aucune pendant le développement, demande de l'utilisateur) : d'abord corriger les écarts relevés à l'essai utilisateur, puis lancer les captures reportées (prompts 01, 07, 08), puis suite headless complète, puis `./tools/verify-quick.ps1` complet depuis la racine du worktree. Une correction de code délicate passe par un sous-agent `sonnet`.
- Archivage et checklist de fin : `docs/plans/README.md`.
- Compte rendu : essais en jeu restants pour l'utilisateur :
  - cadrage et tremblement à côté d'une vidéo embarquée, Sebring en 911 Cup ;
  - FOV capot réglé puis gardé après redémarrage ;
  - insectes après 10 tours ;
  - mêmes contrôles sur la GT3 R et l'AMG GT3.
