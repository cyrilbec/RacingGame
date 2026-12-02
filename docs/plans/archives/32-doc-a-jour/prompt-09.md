# Prompt 09 — Finalisation

Modèle : Haiku, thinking low

- **Objectif** : valider et archiver. Pas de nouvelle modification de fond.
- **Contrôles** :
  - `python -I tools/check_docs.py` : 0 erreur ; relever le total d'avertissements par code ;
  - `./tools/headless-catalogue.ps1 -Check` : 0 ;
  - `./tools/verify-quick.ps1` complet, depuis la racine.
  
  Une erreur de doc se corrige ici. Un échec de code non lié se vérifie avec `git stash` et se signale sans être corrigé.
- **Mesures de sortie**, à donner dans le compte rendu :
  - mots du README du banc (au plus 6 000) ;
  - plus grosse section du dépôt (au plus 1 200 mots) ;
  - nombre de titres portant un plan ou un prompt (0).
- **Archivage** : `git mv docs/plans/32-doc-a-jour docs/plans/archives/`, corriger les liens qui citent le plan, `python -I tools/check_plans.py`, puis commit `docs(plan 32): finalisation et archivage`.
- **Essai** : demander à l'utilisateur de relire `src/RacingGame.Physics.Headless/README.md` et `CATALOGUE.md`, puis une section du README Host.
