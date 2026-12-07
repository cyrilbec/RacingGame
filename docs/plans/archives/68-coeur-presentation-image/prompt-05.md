# Prompt 05 — Écrans de bord

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-socle.md](contrat-socle.md), [contrat-vues.md](contrat-vues.md), [contrat-cas.md](contrat-cas.md).

- Objectif : fixer la liste `DashSlot` (au plus 32), puis `DashboardPublisher` remplit `FrameView.DashScreen` (page courante et nombre de pages, textes formatés, couleurs, écart) pour les quatre mises en page `gt3`, `lapTimer`, `amg`, `generic`. Les écrans Godot ne font plus que dessiner les créneaux.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/DashboardScreen.cs` (73-118, 156-175), `Gt3DashboardScreen.cs` (74-271), `LapTimerDashboardScreen.cs` (24-28), `AmgDashboardScreen.cs` (29-162), `GenericDashboardScreen.cs` (20-268) ; changement de page : événements déjà émis par l'hôte (grep `DashboardPage` dans `src/RacingGame.Host`) ; disposition de la voiture : `VehicleConfigurationInfo.cs`.
- La page devient un état de l'hôte : le client n'a plus de `StepPage`.
- Ne pas modifier `FrontierePresentationScenarios.cs` ; une valeur attendue fausse = `Bloqué (échec : …)`. Si la liste `DashSlot` change un cas du prompt 02, s'arrêter : `Bloqué (contrat : DashSlot)`.
- Scénarios d'itération : `RG_ONLY=équivalence écrans|équivalence tableau de bord|équivalence configuration|champs consommés|client factice` ; build du client Godot.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, aucun format ni seuil dans les écrans Godot. Essai en jeu à lister : écrans GT3, AMG et chrono identiques, changement de page.
