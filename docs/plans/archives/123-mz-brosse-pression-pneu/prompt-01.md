# Prompt 01 — Mesure de référence

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reference.md](contrat-reference.md).

- Objectif : relever l'état actuel avant toute modification et remplir la section « Mesures avant chantier » de `contrat-reference.md`. Aucun fichier de `src/` ni de `content/` n'est modifié.
- Commandes (depuis la racine du worktree, PowerShell) :
  - `$env:RG_ONLY="texture FFB|alignement Mz|Empreinte"; dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles`. Ne garder que les lignes utiles (`Select-String "R98|MzRatio|HF_|f_HF|H |PASS|FAIL|alignement|Empreinte"`).
  - Libellé de la grille : `$env:RG_LIST="1"; $env:RG_ONLY="adversaires"; dotnet run …` (même commande), puis lancer le contrôle de `AdversairesScenarios.Load` (31 adversaires) avec `RG_LIST` retiré, et relever le coût par pas à 1 000 et 2 000 Hz.
  - Banc : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --bench`, filtré par `Select-String "AVERT|pas/s|Hz"`, machine au repos.
- Le tableau reçoit une ligne par voiture : `2024_porsche_992_gt3_r`, `porsche_992_gt3_cup`, `mercedes_amg_gt3`, `indycar_2026_road`. Une valeur absente s'écrit `n/d` avec sa raison.
- L'état de `alignement Mz` est attendu en échec, à cause du contrôle `DecayExponent: 3f` de `FfbPhysicalScenarios` : recopier le message tel quel, sans corriger.
- Scénarios d'itération : ceux ci-dessus seulement.
- Critère de sortie : la section « Mesures avant chantier » est entièrement remplie, puis committée (`docs(plan 123): prompt 01, mesures de référence`). Les lignes « Acquis » proposées donnent `HF_sous` par voiture et l'état des `AVERT`.
