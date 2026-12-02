# Prompt 02 — Corriger les dérives et brancher le contrôle

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-derives.md](contrat-derives.md), [contrat-check-docs.md](contrat-check-docs.md).

- **Objectif** : `python -I tools/check_docs.py` sort à 0 et tourne dans `tools/verify.ps1`.
- **Ordre de travail** :
  1. appliquer chaque ligne de `contrat-derives.md` ;
  2. renommer les titres signalés `titre-historique` en retirant « (plan N) » ou « (plan N prompt M) », puis réparer les ancres qui les visaient ;
  3. relancer le contrôle et traiter les erreurs restantes selon la règle générale du contrat.
- **Garde** : pas de réécriture de section. Une correction touche la phrase, la ligne de tableau ou le lien concerné, et rien d'autre. Ne pas toucher `docs/plans/`. Ne modifier aucun `.cs`.
- **Branchement** : dans `tools/verify.ps1`, juste après `Push-Location $repository` et avant `Write-Host 'Compilation et scenarios C#'`, ajouter `Write-Host 'Documentation'` puis `Invoke-Checked python @('-I', 'tools/check_docs.py')`. La sortie d'erreur contient `ERREUR` : ajouter `\bERREUR\b` au motif de `tools/verify-quick.ps1` (celui de `Select-String`), pour qu'elle remonte.
- **Validation** : `python -I tools/check_docs.py` doit sortir à 0, puis `./tools/verify-quick.ps1 -HeadlessOnly`.
- **Compte rendu** : erreurs avant et après par code, exceptions ajoutées (avec leur raison) et nombre d'avertissements restants.
- **Critère de sortie** : 0 erreur, verify rapide vert, commit `docs(plan 32): prompt 02 dérives corrigées et contrôle branché`.
