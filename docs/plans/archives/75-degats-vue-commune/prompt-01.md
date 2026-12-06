# Prompt 01 — Inventaire mesuré et arbitrage des champs Damage

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md).

- Préalable : `git rebase <branche de campagne>` ; les plans 71 et 73 doivent y être intégrés (`RG_API_VERSION` 16, `FrontiereVueCommuneScenarios.cs` présent, tables en `internal`), sinon `Bloqué (dépendance : plans 71 et 73)`.
- Objectif : remplacer les sections « Mesure », « Arbitrage », « Surface d'affichage », « Dégâts des adversaires » et « Décisions utilisateur » de `contrat-inventaire.md` par les lignes mesurées. Aucun code du dépôt n'est modifié.
- Mesure par script jetable (dossier d'agent, rien de commité) : (1) feuilles de `DamageView` (`src/RacingGame.Host/FrameView.cs` 39-61, plus `FrameView.Parity.cs` si le plan 71 y ajoute des dégâts) ; (2) entrées `Damage.*` de `ReadElsewhere`, `ZeroAllowed`, `Marginal` et `UnrealNotRead` (`src/RacingGame.Physics.Headless/Frontiere*Scenarios.cs`, grep `Damage`) ; (3) lu par Godot : `src/clients/RacingGame.Client.Godot/**/*.cs` hors `obj/` et `bin/` ; (4) lu par Unreal : snake_case dans `src/clients/RacingGame.Client.Unreal/Source/**/*.{h,cpp}` hors `Tests/` ; (5) doublons : `FrameViewBuilder.cs` `FillDamage` (~273-288), signaux `DashboardSignal.EngineDamage01` et `DamageWarning`, `VehicleSimulator.DamageWheels.cs`.
- Surface d'affichage : lire `Gameplay/FfbTelemetryHud.cs`, `Gameplay/MinimalHud*.cs` (Godot) et `RacingHud.cpp` (Unreal) ; choisir pour chaque client une surface qui lit déjà la vue et a déjà sa bascule ; écrire le texte unique (libellés, unités, décimales) des sept champs.
- Adversaires : `src/RacingGame.Session/OpponentState.cs`, `OpponentWorkers.cs`, `src/RacingGame.Host/OpponentPublisher.cs` ; dire si la session calcule des dégâts d'adversaires (attendu : non) et si `DamageMode` leur est appliqué.
- Arbitrage par champ selon `contrat-regles.md` (ordre L puis U). Tout champ en U, et le calcul des dégâts d'adversaires (U2 : coût du pas, banc, empreinte du solveur, version d'API), est écrit dans « Décisions utilisateur » ; aucune n'est exécutée.
- Compte rendu : nombre de champs par issue, surfaces retenues, liste des décisions U.
- Critère de sortie : chaque feuille de `DamageView` apparaît une fois ; `python -I tools/check_plans.py` sans erreur ; commit du seul `contrat-inventaire.md`.
