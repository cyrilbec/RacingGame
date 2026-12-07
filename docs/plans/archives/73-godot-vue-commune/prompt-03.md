# Prompt 03 — Rétroviseurs et mouvements de vue

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 03).

- Objectif : Godot lit `view.View.Mirrors` (quatre éléments : gauche, droit, central, écran ; `YawDegrees`, `PitchDegrees`, `Custom`) et `view.View.ViewMotionPercent` à la place de `host.Settings.Vehicle` (`MirrorLeft*`, `MirrorRight*`, `MirrorCenter*`, `ViewMotionPercent`) ; les entrées `View.Mirrors.*` et les jetons correspondants du scénario C disparaissent.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/RacingGameRoot.cs` (`ApplyCameraSettings` ~482-492, à appeler quand la vue change plutôt que sur un événement de réglage ; comparer à la dernière valeur appliquée, pas d'allocation par image), `Vehicle/VehicleView.Cockpit.cs` (`SetMirrorAdjustments` 27-34), `Vehicle/VehicleMirrors.cs` (réglages ~77-81). Types : `src/RacingGame.Host/FrameView.Parity.cs`.
- Conserver à l'identique : le réglage `host.Settings.CenterMirrorAdjustable` (écriture vers l'hôte) et la valeur de visée appliquée (même bornage ±45°).
- Ne pas modifier `FrontiereVueCommuneScenarios.cs`, les scénarios d'équivalence ni leurs seuils ; retirer seulement les entrées du lot de `FrontiereClientScenarios.cs`. Donnée manquante : `Bloqué (contrat : …)`.
- Scénarios d'itération : `RG_ONLY=champs consommés|client factice|Godot lit les réglages|architecture` ; build du client Godot (commande de l'index). Les scénarios A et B restent rouges pour les autres lots.
- Critère de sortie : `View.Mirrors.*` absent de la liste de A ; C ne signale plus les jetons du lot ; build et scénarios verts. Essai en jeu à lister : Godot, rétroviseurs réglés dans le launcher, mouvements de vue à 0 et 200 %.
