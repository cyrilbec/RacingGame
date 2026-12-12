# Prompt 09 — Version exigée et branchement du validateur

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-contenu.md](contrat-contenu.md).

- Objectif et périmètre : passer chaque appel `ContentVersion.Read` en `required: true` (phase exigeante) ; brancher le validateur et son `--self-test` dans `tools/verify.ps1` (étape `documentation`, après `check_docs.py`) et dans les portes automatiques de `.claude/skills/import-circuit/SKILL.md`.
- Fichiers de départ : appels `ContentVersion.Read` (grep dans `src/`) ; `tools/verify.ps1` (`Invoke-Step 'documentation'`) ; `.claude/skills/import-circuit/SKILL.md` (grep « porte »).
- Test : nouveau scénario « contenu : version exigée » (`src/RacingGame.Physics.Headless/ContenuVersionScenarios.cs`, `Verify()`, enregistré dans `Program.cs`) : `ContentVersion.Read` sur un objet sans `version` (requis) → `InvalidDataException` ; avec `version` = courante + 1 → `InvalidDataException` ; avec la version courante → valeur rendue.
- Scénarios d'itération : `RG_ONLY=contenu|véhicule|spéciale` puis suite headless complète.
- Critère de sortie : suite verte ; Acquis : nom du scénario de version, ligne ajoutée à `verify.ps1`.
