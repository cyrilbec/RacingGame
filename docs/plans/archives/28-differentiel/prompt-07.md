# Prompt 07 — Finalisation

Modèle : Haiku, thinking low

- **Objectif et périmètre** : documentation, validation complète et archivage, sans nouvelle fonctionnalité.
- **Documentation :**
  - `src/RacingGame.Physics/README.md` :
    - section transmission : autobloquant à rampes (formule, précharge ΔT, plafond, valeurs par voiture) et ajout d'une boîte par `GearboxBehavior.From` ;
    - « Organisation interne » : `RampLimitedSlip` est un calcul pur appelé par `WheelDrive`.
  - `docs/ARCHITECTURE.md` : rien, sauf si une règle a changé.
- **Validation** : `./tools/verify-quick.ps1` complet depuis la racine. Une correction de code délicate passe par un sous-agent `sonnet`.
- **Archivage** : `git mv docs/plans/28-differentiel docs/plans/archives/`, liens corrigés, commit.
- **Essai en jeu à demander** :
  - 992 GT3 R, 992 Cup et AMG GT3 à Imola : sorties de virage lent à l'accélérateur, et lever de pied en appui (frein moteur, stabilité).
