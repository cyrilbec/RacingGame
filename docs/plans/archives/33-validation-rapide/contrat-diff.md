# Contrat — RG_ONLY d'après le diff

## `tools/rg-only-map.txt`

- Une règle par ligne : `<motif>` tabulation `<fragment>|<fragment>…` ; lignes vides et `#` ignorées.
- `<motif>` : chemin relatif à la racine, `/` comme séparateur ; `**` = toute suite de caractères, `*` = toute suite sans `/`. Sans casse.
- Fragment spécial `*` : suite complète.
- Première règle qui correspond gagne : du plus précis au plus général.

## `tools/rg-only-from-diff.ps1 [-Base main] [-Check]`

- Fichiers = `git diff --name-only <Base>...HEAD` ∪ `git diff --name-only HEAD` ∪ `git ls-files --others --exclude-standard`, gardés s'ils commencent par `src/` ou `tools/`.
- Pour chaque fichier, première règle correspondante ; aucune règle ou fragment `*` → résultat `complet`.
- Sortie, une seule ligne : `aucun` (aucun fichier gardé), `complet`, ou les fragments uniques triés (ordinal, sans casse) joints par `|`. Code de retour 0.
- `-Check` : liste les libellés comme `headless-catalogue.ps1` (lignes ~40-43 : `RG_LIST=1`, `RG_ONLY` et `RG_SHARD` vidés, dll Release déjà construite, `--vehicles src/RacingGame.Client/vehicles`). Chaque fragment de la carte (hors `*`) doit être une sous-chaîne sans casse d'au moins un libellé ; sinon ligne `FRAGMENT MORT  <fragment> (<motif>)` et code 1.
- `verify.ps1` appelle `-Check` juste après l'étape `catalogue`, dans une étape `Measure-Step 'carte diff'`.

## Cas de référence

- Diff vide → `aucun`.
- Seulement `docs/x.md` → `aucun`.
- Un fichier `src/` sans règle → `complet`.
- Deux fichiers de règles `A|B` et `B|C` → `A|B|C`.
