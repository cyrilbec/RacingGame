# Déterminisme entre machines

La vérification des tours par un serveur suppose les mêmes bits que sur le PC du joueur. Le rapport de déterminisme décrit la simulation d'une machine pour la comparer à celle d'une autre (plan 137, mesure 5).

## Commande

```powershell
dotnet run --project src/RacingGame.DevTools -c Release -- --determinism-report docs/mesures/determinisme-<os>-<arch>.txt
```

À lancer depuis le dépôt (l'outil cherche `content/`). Compter environ deux minutes. Fichier texte UTF-8 de lignes `clé=valeur` triées par clé (`DeterminismReportTool`) :

- `env.*` : système, architecture, .NET, AVX2, FMA, vectorisation matérielle et variables `DOTNET_*` ; informatifs, hors comparaison ;
- `solver.fingerprint` : empreinte des manœuvres du solveur (voitures livrées, 400 et 1 000 Hz, comme `fingerprints/solver-m1.json`) ;
- `ai-lap.sha256` : un tour d'IA du GT3 R à Sebring à 1 000 Hz, états de la session tous les 100 pas ;
- `contact-race.sha256` : course de référence `b-sebring-adversaires-gt3r` telle qu'enregistrée en `.rgref` ;
- `optimal.skipped` : les temps figés de `TourOptimalScenarios` ne sont pas rejouables depuis DevTools.

## Comparaison

Deux rapports sont identiques si leurs clés hors `env.*` sont égales :

```powershell
Compare-Object (Get-Content a.txt | Where-Object { $_ -notmatch '^env\.' }) (Get-Content b.txt | Where-Object { $_ -notmatch '^env\.' })
```

```sh
diff <(grep -v '^env\.' a.txt) <(grep -v '^env\.' b.txt)
```

Rapports commités : `docs/mesures/`. Résultat et décision : fiche de cadrage multijoueur unifié, « Mesures préalables ».
