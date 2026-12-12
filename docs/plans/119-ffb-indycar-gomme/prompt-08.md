# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Objectif et périmètre : documentation, validation complète, archivage. Aucune nouvelle fonctionnalité ; une correction de code délicate passe par un sous-agent `sonnet` demandé explicitement.
- Documentation (valeurs tirées d'« Acquis ») :
  - `docs/force-feedback.md` : section « Référence physique seule » (rapport `texture FFB` par voiture), section « Composantes physiques » (vibration de ceinture en ripage, sans signal ajouté) ;
  - `docs/tire-model.md`, section « Carcasse » : masse de bande, amortissement dérivé, pas exact ;
  - `src/RacingGame.Physics/README.md` : une ligne sur `beltMassKg` avec un lien vers `docs/tire-model.md`.
- Validation : suite headless complète et `./tools/verify-quick.ps1` complet (`AGENTS.md`).
- Archivage et fin de plan : `docs/plans/README.md`, section « Fin de prompt et fin de plan ».
- Essai en jeu à proposer à l'utilisateur (Moza R12 V2, Godot) : IndyCar à Long Beach, virage rapide en appui et épingle lente. Dans Pit House, filtres et effets naturels à 0. Dans le profil, Détails 1,5 et coupure 25 Hz. À sentir : l'allègement avant le sous-virage, puis le frottement de l'avant qui ripe. Même essai bref avec une GT3.
- Critère de sortie : docs à jour, suite et `verify-quick` verts, plan archivé.
