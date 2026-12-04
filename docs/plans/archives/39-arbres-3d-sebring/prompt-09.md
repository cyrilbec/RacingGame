# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage. Pas de nouvelle fonctionnalité.
- Documentation, 10 lignes au plus par section :
  - `src/RacingGame.Client/Track/README.md` : section « Végétation 3D » (`vegetation.json`, `VegetationField`, niveaux, imposteurs, préréglages) ;
  - `src/RacingGame.Client/stages/README.md` : ligne `vegetation.json` dans la table des fichiers d'une spéciale ;
  - `docs/import-circuit-assetto-corsa.md`, section 4 « Cas particuliers » : remplacer les cartes d'arbres par `extract_card_trees.py` ;
  - `tools/blender/vegetation/README.md` (nouveau) : lanceur, essences, budgets, ajout d'une essence.
- Validation : `./tools/verify-quick.ps1` complet depuis la racine. En cas d'échec de code délicat, le confier à un sous-agent `sonnet` (`AGENTS.md`, escalade du skill `launch-plan`).
- Capture finale : `-Tag 39-final -Compare 39-reference`, en Haut et en Ultra. **Règle `capture`**.
- Archivage : `git mv docs/plans/39-arbres-3d-sebring docs/plans/archives/`, puis correction des liens qui citent le plan.
- Essai en jeu à demander à l'utilisateur (fin du compte rendu) : un tour de Sebring en Porsche 992 Cup, en Haut, vue cockpit puis vue extérieure. Points à vérifier :
  - volume sous tous les angles ;
  - aucun saut de niveau ni scintillement en mouvement ;
  - aucun fantôme FSR2 dans le feuillage animé ;
  - aucune couronne gênant la lecture d'un virage ;
  - palmiers du pont en place.
- Critère de sortie : `verify-quick` complet vert ; documentation à jour ; plan archivé.
