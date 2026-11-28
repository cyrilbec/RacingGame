# Prompt 09 — Bilan et archivage

Modèle : Haiku, thinking low

- **Objectif** : chantier clos selon la checklist de fin de plan de `docs/plans/README.md`.
- **Étapes**
  - `docs/degats.md` relu : une section par prompt, liens valides, pas de doublon avec le README de Physics.
  - Catalogue du README de `RacingGame.Physics.Headless` à jour (scénarios « Dégâts »).
  - `./tools/verify-quick.ps1` complet depuis la racine (Godot requis ; sinon validation partielle à signaler). Échec : vérifier s'il est préexistant (`git stash`) et le signaler sans le corriger ; sinon le corriger, avec un sous-agent `sonnet` si le code est délicat.
  - `git mv` du plan vers `docs/plans/archives/`, liens corrigés, commit.
- **Demande à l'utilisateur** : liste des essais en jeu et au volant reprise des prompts 04, 07 et 08, avec la commande de lancement. Merge vers `main` seulement après son accord.
