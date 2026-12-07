# Prompt 03 — Godot affiche le bloc Damage

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md) (« Arbitrage » et « Surface d'affichage »).

- Objectif : Godot lit dans `view.Damage` chaque champ d'issue L (`CrushMeters`, `EngineDamage01`, `CoolantFraction01`, `RackOffsetRad`, `BrokenWheelMask`, `EngineSeized`, `DamageWarning`, sauf ceux de l'inventaire en U) et les affiche dans la surface retenue, avec le texte de l'inventaire. Rien de calculé : valeur brute, unité, `rad` en degrés.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Vehicle/VehicleDamageVisualizer.cs` (45-49, lecture actuelle de la vue), la surface désignée par l'inventaire (`Gameplay/FfbTelemetryHud.cs` ou `MinimalHud*.cs`) ; modèle de texte composé à changement : `Gameplay/MinimalHud.Fault.cs` (`ShowFault`). Types : `src/RacingGame.Host/FrameView.cs` (`DamageView`).
- Contraintes : aucune allocation par image ; aucune touche nouvelle (bascule existante seulement) ; aucun seuil, couleur d'alerte ni règle ; aucune lecture hors `RacingGame.Host`. Besoin d'une fonction nouvelle : `Bloqué (décision : <champ>)`.
- Ne pas modifier `FrontiereDegatsClientsScenarios.cs`, les scénarios d'équivalence ni leurs seuils ; `FrontiereClientScenarios.cs` reste intact (le prompt 04 retire les entrées).
- Scénarios d'itération : `RG_ONLY=champs consommés|client factice|équivalence dégâts|architecture` ; build du client Godot (commande du contrat-preuves). D reste en échec côté Unreal.
- Critère de sortie : D ne signale plus aucun champ côté Godot ; build et scénarios verts. Essai en jeu à lister : Godot, choc frontal puis choc de roue, relevé des sept valeurs, formes `dmg_<zone>` inchangées.
