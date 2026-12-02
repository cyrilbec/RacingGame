# Contrat — tests Godot en parallèle (`tools/verify.ps1`)

## Paramètre

- `verify.ps1` et `verify-quick.ps1` : `[int]$GodotJobs = 0`, transmis par `verify-quick.ps1` s'il est non nul. `0` → valeur par défaut `$defaultGodotJobs`, constante en tête de `verify.ps1` (4 au départ ; le prompt 02 la fixe d'après ses mesures, commentaire avec la raison). `1` = comportement séquentiel.

## Tâches

- `New-GodotJob -Name -Script -Modes -ExtraArguments [-Rendered]` → `pscustomobject` : `Name`, `Script`, `Modes` (liste restante), `ExtraArguments`, `Rendered`, `AppData` (créé comme aujourd'hui : `Join-Path $runDirectory $Name`), `Process`, `Mode`, `Log`, `Deadline`, `Started` (Stopwatch).
- `Add-GodotVehicleJobs` : même boucle et mêmes `runName` que `Invoke-GodotVehicleTest`.
- La liste reprend exactement les tests actuels, mêmes arguments, même ordre.
- `$sequentialGodot = @(<noms>)` : tests exécutés seuls ; vide au départ, chaque ajout avec un commentaire qui donne la raison mesurée.

## Ordre d'exécution

1. Démarrer les trois enregistrements `--ai-lap` avec `Start-Process dotnet -NoNewWindow -PassThru`, sorties redirigées vers `<replays>/<fichier>.out|.err`, arguments identiques à aujourd'hui (guillemets autour de chaque argument, comme les lots headless) ; `$null = $p.Handle`.
2. Paquet : tâches non rendues hors `$sequentialGodot`, au plus `$GodotJobs` processus Godot simultanés.
3. Attendre les enregistrements, vérifier `ExitCode -eq 0` (sinon échec avec le nom du fichier).
4. Séquentiel avec `Invoke-GodotTest` inchangé : tests de `$sequentialGodot`, puis tests rendus, puis `stage-replay-test` et `--replay`.
5. Échecs du paquet : collectés ; après l'étape 2, `throw "Echec des tests Godot : <noms>. Journaux : $runDirectory"` si la liste n'est pas vide (tout le paquet a tourné).

## Paquet (pseudo-code)

```
file = tâches du paquet ; actifs = @()
tant que file ou actifs :
  tant que actifs.Count < GodotJobs et file : t = défiler ; Lancer(t, premier mode) ; actifs += t
  pour chaque t de actifs :
    si non t.Process.HasExited : continuer
    si journal absent ou sans ^(PASS|FAIL)   et maintenant < t.Deadline : continuer
    succès = ExitCode 0 et journal contient ^PASS  
    écrire DUREE godot/<Name>/<mode>
    si échec : échecs += "<Name> (<mode>)" ; retirer t
    sinon si modes restants : Lancer(t, mode suivant)  # même AppData : write puis read
    sinon : retirer t
  Start-Sleep -Milliseconds 200
Lancer(t, mode) : $env:APPDATA = t.AppData ; Start-Process $godot -NoNewWindow -PassThru,
  arguments identiques à Invoke-GodotTest, stdout/stderr vers <AppData>/<mode>.out|.err ;
  $null = $p.Handle ; t.Deadline = fin du processus + 60 s (fixée au premier constat HasExited)
```

`$env:APPDATA` est rétabli par le `finally` existant.
