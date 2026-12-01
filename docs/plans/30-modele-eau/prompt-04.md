# Prompt 04 — Revue et finalisation

Modèle : Sonnet, thinking high (revue de physique du diff et validation finale).

Contrats à lire : [contrat-modele.md](contrat-modele.md).

- Objectif et périmètre : revue du diff de la branche (`git diff main...HEAD`) : erreurs d'unités (kPa, mm, m/s), inversions de signe, constantes sans source ; corriger les erreurs, signaler le reste.
- Validation finale : `./tools/verify-quick.ps1` complet (Godot) depuis la racine ; `-ImportAssets` si besoin. Les échecs audio FMOD et contrat audio sont préexistants (ressources LFS absentes) : les signaler sans les corriger.
- Essai en jeu : impossible pour l'utilisateur ; le noter dans `contexte.md` comme « non vérifié en jeu ».
- Finalisation : archiver le plan (`git mv docs/plans/30-modele-eau docs/plans/archives/`, liens corrigés), commit `docs(plan 30): archivage`.
- Critère de sortie : `python -I tools/check_plans.py` sans erreur ; verify-quick complet passé ou échecs listés ; compte rendu de revue.
