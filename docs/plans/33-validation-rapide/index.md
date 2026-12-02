# Chantier « validation-rapide » — index

Orchestrateur : Haiku, thinking low

Objectif : réduire de 40 % la durée de la validation complète (`verify-quick.ps1` avec Godot) sans retirer ni affaiblir de test ; sélection `RG_ONLY` d'après le diff pour les itérations.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 33-validation-rapide

## Règles communes

- Chantier d'outillage : seuls `tools/`, la doc et ce plan changent ; ni `src/` ni `tools/verify_*.gd`.
- Mesures : rien d'autre ne tourne sur la machine pendant une passe chronométrée ; durées relevées dans `artifacts/verification/durees.txt`.
- Validation : exception au règlement de `AGENTS.md` ; les prompts 01 à 03 et 05 lancent des passes complètes répétées, en nombre fixé par le prompt.

## Contrats figés

- [contrat-durees.md](contrat-durees.md) : lignes `DUREE`, noms d'étapes, résumé de `verify-quick.ps1`.
- [contrat-godot-parallele.md](contrat-godot-parallele.md) : `-GodotJobs`, tâches, paquet, ordre d'exécution.
- [contrat-diff.md](contrat-diff.md) : carte `rg-only-map.txt`, script `rg-only-from-diff.ps1`, `-Check`.

## Acquis

- Prompt 01 : durées par étape écrites dans `artifacts/verification/durees.txt` (commit 866e942). Validé par dérogation de l'utilisateur : `verify-quick -HeadlessOnly` échoue sur CATALOGUE.md périmé et sur une empreinte `json` des véhicules, tous deux préexistants ; mesure de référence non relevée.
- Prompt 02 : `-GodotJobs` ajouté à `verify.ps1` et `verify-quick.ps1` (paquet parallèle, enregistrements `--ai-lap` en parallèle) ; `$defaultGodotJobs = 4` provisoire, à fixer par mesure. Validé par dérogation : échecs Godot sur la Porsche 992 GT3 Cup (pneu introuvable) connus.
- Prompt 03 : `dotnet restore` unique puis builds Debug du Client et Release du banc en parallèle (`build debug` 41,2 s → 19,6 s). Validé par dérogation : passes complètes non atteintes à cause de CATALOGUE.md périmé (connu).
- Prompt 04 : `tools/rg-only-from-diff.ps1` et `tools/rg-only-map.txt` (27 règles), `-Check` dans `verify.ps1` après `catalogue`. `-Check` met `RG_SHARD` au lieu de vider `RG_LIST` (`RunTuned` l'ignore). Validé par dérogation : headless complet non atteint (CATALOGUE.md périmé).

## Prompts

- [Prompt 01 — Chronométrage et référence](prompt-01.md) — Fait
- [Prompt 02 — Tests Godot et enregistrements en parallèle](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Compilations](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — RG_ONLY d'après le diff](prompt-04.md) — Fait — dépend de 01
- [Prompt 05 — Finalisation](prompt-05.md) — À faire — dépend de 02, 03, 04
