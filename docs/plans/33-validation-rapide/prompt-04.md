# Prompt 04 — RG_ONLY d'après le diff

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-diff.md](contrat-diff.md).

- Objectif et périmètre : écrire `tools/rg-only-from-diff.ps1` et `tools/rg-only-map.txt`, appeler `-Check` depuis `verify.ps1`.
- Fichiers de départ : `tools/headless-catalogue.ps1` (liste des libellés, lignes ~40-50 ; domaines, lignes ~51-66) ; `src/RacingGame.Physics.Headless/CATALOGUE.md` (libellés) ; noms des fichiers `src/RacingGame.Physics.Headless/*Scenarios.cs` ; dossiers de `src/`. Le sous-agent ne cherche rien d'autre.
- Carte : une règle par dossier de premier niveau de `src/RacingGame.Physics/` et par projet de `src/` ; fragments pris dans les libellés du catalogue (2 à 4 par règle, assez précis pour ne pas retenir toute la suite). Règles toujours `*` : `src/RacingGame.Physics/Simulation/**`, `src/RacingGame.Physics.Headless/Program.cs`, `src/Directory.Build.props`, `**/*.csproj`. Pas de règle générale pour `tools/**` (→ `complet`) ; seules exceptions : `tools/verify_*.gd` et `tools/*.py`, fragment `architecture`.
- Cas de référence du contrat : les vérifier à la main dans un dossier temporaire du scratchpad (dépôt git jetable) ; ne pas les ajouter au banc.
- `AGENTS.md`, section « Validation », ligne « Itération » : ajouter « fragments non donnés par le prompt : `./tools/rg-only-from-diff.ps1` (`complet` → `-HeadlessOnly`, `aucun` → rien) ». `tools/README.md` : une entrée pour le script.
- Scénarios d'itération : aucun ; `./tools/rg-only-from-diff.ps1 -Check` doit sortir 0.
- Acquis proposés : nombre de règles ; sortie du script sur la branche à la fin du prompt.
- Critère de sortie : `-Check` à 0, quatre cas de référence vérifiés, headless complet réussi.
