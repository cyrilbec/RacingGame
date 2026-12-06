# Prompt 01 — Inventaire mesuré des exceptions

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md).

- Préalable : `git rebase <branche de campagne>` ; les plans 71 et 72 doivent y être intégrés (`RG_API_VERSION` 16 ; scénario « frontière : champs consommés (Unreal) » présent), sinon `Bloqué (dépendance : plans 71 et 72)`.
- Objectif : remplacer les trois sections de `contrat-inventaire.md` par la liste exhaustive mesurée, une ligne par entrée, classe et lot selon `contrat-regles.md`. Aucun code du dépôt n'est modifié.
- Mesure par script jetable (dossier d'agent, rien de commité), un passage par entrée : (1) clé et raison de chaque entrée de `ReadElsewhere`, `ZeroAllowed`, `Marginal`, `PendingPlan*` dans `src/RacingGame.Physics.Headless/Frontiere*Scenarios.cs` (grep `transitoire|PendingPlan|plan 73`) ; (2) lu par Godot : dernier segment du chemin dans `src/clients/RacingGame.Client.Godot/**/*.cs` hors `obj/` et `bin/` ; (3) lu par Unreal : snake_case dans `src/clients/RacingGame.Client.Unreal/Source/**/*.{h,cpp}` hors `Tests/` ; (4) lu par l'hôte : feuille dans `src/RacingGame.Host/` hors `FrameView*.cs` et `Native`.
- Lectures hors vue : grep dans les sources de Godot de `Settings.Vehicle`, `UserSettingsView`, `MirrorLeft`, `MirrorRight`, `MirrorCenter`, `ViewMotionPercent`, `HostSettings.`, `ReadLookObject`, `new Regex` ; écrire le fichier et la ligne de chacune. Cas connu : `RacingGameRoot.cs`, `ApplyCameraSettings` (~482-492).
- Section « Jetons » : noms de membres des réglages de vue lus hors vue, tels que mesurés.
- Compte rendu : nombre d'entrées par classe (H, C, M, T, O, X) et par lot, entrées T sans le mot « transitoire », liste des classes O et X (elles alimentent le rapport final).
- Critère de sortie : chaque entrée de table apparaît une fois ; `python -I tools/check_plans.py` sans erreur ; commit du seul `contrat-inventaire.md`.
