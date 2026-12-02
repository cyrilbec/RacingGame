# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

- Aucune nouvelle fonctionnalité.
- Lancer `./tools/verify-quick.ps1 -ImportAssets` depuis la racine du worktree (import Godot du GLB de Sebring, puis suite complète). Relever la durée totale et celle de l'import ; comparer à la durée d'une validation complète avant le plan si `verify-quick` l'affiche.
- Échec : appliquer l'escalade de `.claude/skills/launch-plan/SKILL.md` ; une correction de code délicate (par exemple `verify_stage_materials.gd` sur les sols `ksMultilayer` de Sebring) est confiée à un sous-agent `sonnet`.
- Commit des fichiers `.import` créés pour Sebring (`sebring.glb.import`, `materials/*.import`) avec chemins explicites ; aucun `.glb`, `.png`, `.jpg`.
- Archiver le plan selon `docs/plans/README.md` (checklist de fin de plan, étapes 1 et 2).
- Compte rendu, avec la liste des essais en jeu à faire par l'utilisateur, sur la branche `feature/import-ac-tracks` :
  - Sebring, Porsche 992 Cup, volant DD : un tour chronométré valide depuis le spawn, chrono et passages affichés.
  - Roues posées sur le visuel partout (pas de voiture qui flotte ou s'enfonce), en particulier sur les dalles de béton de la ligne droite Ulmann et au virage 17.
  - Vibreurs, herbe et bacs ressentis au volant là où ils sont dessinés ; murs et glissières au bon endroit.
  - Textures des sols (asphalte, béton, herbe) correctes de près et de loin ; fréquence d'images comparée à Imola.
  - Rappel : après fusion, lancer `tools/sync-assets.ps1` depuis le dépôt principal.
