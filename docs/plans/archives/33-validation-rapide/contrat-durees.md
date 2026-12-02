# Contrat — durées de la validation

## `tools/verify.ps1`

- Fonction `Measure-Step { param([string]$Name, [scriptblock]$Body) }` : `Stopwatch`, exécute `& $Body`, puis dans un `finally` écrit `Write-Host` de la ligne `DUREE  [<s> s] <Name>`, `<s>` avec une décimale et un point (`[string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0:0.0}', $sw.Elapsed.TotalSeconds)`). Une étape qui échoue imprime quand même sa durée.
- Étapes, noms exacts, dans cet ordre : `documentation`, `build debug` (mode complet seulement), `build release`, `catalogue`, `headless lots`, `headless isoles`, `godot import` (si `-ImportAssets`), `godot tests` (tous les `Invoke-GodotTest*` avant les enregistrements), `enregistrements` (les trois `--ai-lap`), `godot replay` (`stage-replay-test` et lancement `--replay`).
- `total` : `Stopwatch` démarré avant le `try` principal, ligne `DUREE  [<s> s] total` écrite dans son `finally`.
- Chaque lancement Godot : `DUREE  [<s> s] godot/<runName>/<mode sans tirets>` (exemple : `godot/wiper-test/mercedes_amg_gt3/wiper`), mesuré du lancement jusqu'à la confirmation du journal.
- Aucun autre changement de comportement.

## `tools/verify-quick.ps1`

Après la ligne `<n> controle(s) PASS.` :
1. Toutes les lignes `^DUREE  ` du journal écrites dans `artifacts/verification/durees.txt` (UTF-8).
2. Affichage des lignes d'étape (texte après `] ` sans `/`), dans l'ordre du journal.
3. Affichage des 5 lignes `godot/` les plus longues, par durée décroissante, précédées de `Godot, plus longs :`.
