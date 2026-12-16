Validé : oui

# Contrat — amendement final des règles de validation

Lu par le prompt 12. **Le prompt 12 n'applique rien tant que la première ligne de ce fichier n'est pas `Validé : oui`** (écrite par l'utilisateur, après relecture des textes ci-dessous). Sans elle : `Bloqué (attente de validation des règles par l'utilisateur)`, aucun commit.

Le texte actuel est celui du dépôt après le plan 126 ; le prompt remplace ou ajoute, ne réécrit pas le reste des fichiers.

## 1. `AGENTS.md`, section « Validation » (premier paragraphe, première phrase en gras)

Remplacer par :

> **Après toute modification en C# : `./tools/test.ps1 -Palier unit,architecture` (moins de 10 s hors build, ordre aléatoire, graine affichée), sans ciblage. Avant une fusion : `-Palier reference` (courses de référence, invariants, déterminisme, moins de 2 min), et `-Palier e2e` si l'hôte natif, le client de référence ou le lien sont touchés. Le reste (`bench`, `godot`, `unreal`) se lance à la demande. Ne jamais lancer `./tools/verify.ps1`, `./tools/verify-quick.ps1` ni `-Palier tout` sans demande explicite de l'utilisateur**, y compris en fin de tâche, de prompt, de plan ou avant archivage. Valider une fois, sans répéter un contrôle identique, et dire ce qui n'a pas été vérifié. Choix des contrôles : `docs/regles-agents.md`, « Validation ».

Dans le paragraphe suivant, remplacer « Banc obligatoire après… » par la même phrase avec `./tools/test.ps1 -Palier bench` comme commande. Dans « Modifications », remplacer la mention de la suite headless ou de `RG_ONLY` par les paliers `unit`, `architecture` et `reference`. Passages de « Lecture » qui citent `rg-only-*` ou l'ancienne suite : retirés.

## 2. `docs/regles-agents.md`

- « Validation » : remplacer les points sur `RG_ONLY`, la suite headless, le banc par un tableau court palier → quand (`unit`, `architecture` : toujours ; `reference` : avant fusion ; `e2e` : hôte, lien, client de référence ; `bench` : boucle temps réel, FFB, DirectInput, coût du pas, machine au repos ; `godot`, `unreal` : sur demande). Retirer les phrases sur l'empreinte de sortie, `headless-proof.ps1` et `compare-headless.ps1` ; les remplacer par « Doute sur un déterminisme : `./tools/test-passes.ps1 -Palier unit,reference -Passes 10 -Charge` ».
- « Scénarios et seuils » : remplacer les classes `Run`, `RunTuned`, empreinte et « un processus par contrôle » par : un comportement nouveau ou corrigé se prouve d'abord par une course de référence ou un invariant existant ; un test nouveau n'est admis que pour un comportement non couvert ; régénérer une référence = `./tools/references.ps1 -Record <id> -Justification <texte>`, après lecture de l'écart, le message de commit citant l'écart et la justification ; un correctif de bug se reproduit par un test qui échoue avant et réussit après.
- Mesures de temps réel, d'allocation et d'horloge : projet `tests/RacingGame.Bench` ou collection `Allocations` ; jamais dans un test unitaire ou de référence en parallèle.

## 3. `docs/plans/README.md`

- Ligne « Validation » : remplacer l'exception propre aux plans par « chaque prompt ne lance que le palier de son projet avec `-Only` ; les paliers entiers sont réservés à la finalisation et aux prompts de mesure autorisés ».
- Ligne « Preuve d'un prompt » : « palier unitaire et architecture d'abord ; une course de référence ou un invariant existant avant tout test nouveau ; un test nouveau (xUnit sous `tests/`) n'est admis que pour un comportement non couvert ; chaque plan se clôt par un élagage (tests `Skip` examinés, doublons retirés) ».

## 4. Autres documents

`docs/ARCHITECTURE.md`, section « Règles » : paliers et projets de tests. `docs/CONTRIBUTING.md`, `README.md`, `tools/README.md`, `tests/README.md` : paliers `reference`, `e2e`, `bench`, `tools/references.ps1`, `tools/test-passes.ps1`. `docs/replay.md`, `docs/force-feedback.md`, `docs/degats.md` et les README de `src/` : toute citation de `RG_ONLY` ou de l'ancien projet pointe vers le test porté (colonne `test` de `inventaire-restes.tsv`).
