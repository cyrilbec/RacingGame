# Prompt 01 — Mesures préalables

Modèle : Haiku, thinking medium

- Objectif : constater l'état de départ. Aucun fichier du dépôt modifié au final.
- Fichiers de départ : `src/Directory.Build.targets`, `src/BannedSymbols.Clients.txt`, `src/clients/RacingGame.Client.Probe/`.
- Essais, un par un, sur `RacingGame.Client.Probe` avec un fichier temporaire contenant `System.IO.File.Exists("x")` (doit donner `RS0030`), puis en ajoutant : (a) un `.editorconfig` du projet avec `dotnet_diagnostic.RS0030.severity = none` ; (b) `-p:RunAnalyzers=false` ; (c) `-p:NoWarn=RS0030` ; (d) `#pragma warning disable RS0030`. Noter pour chacun « passe » ou « refusé ». Supprimer ensuite les fichiers temporaires (`git status` propre).
- Durées : `dotnet build RacingGame.sln` après `dotnet clean`, puis un second build sans changement.
- Critère de sortie : « Acquis » proposés = résultat des quatre essais et les deux durées en secondes.
