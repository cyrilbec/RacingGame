# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validation complète, archivage.
- Fichiers de départ : `docs/ARCHITECTURE.md` (sections « Règles » et ses sous-sections), `src/RacingGame.Physics.Headless/README.md` (mentions d'`ArchitectureScenarios`), `docs/regles-agents.md` (« Scénarios et seuils »).
- Chaque règle remontée cite son code `RG*`/`RS0030` à la place de « vérifié » par scénario ; la liste des garde-fous nomme `src/GardeFous.targets`, `code-tiers.txt`, `determinisme-adaptateurs.txt` ; règle de taille sans « exceptions temporaires ».
- Mesurer les durées de build comme au prompt 01 et les comparer aux valeurs d'« Acquis ».
- `./tools/verify-quick.ps1` complet, puis fin de plan selon `docs/plans/README.md`.
- Essai à demander à l'utilisateur avant fusion : une violation dans le client Godot (`System.IO.File.Exists`) bloque la compilation depuis l'éditeur.
