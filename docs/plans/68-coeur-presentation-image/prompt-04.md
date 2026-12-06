# Prompt 04 — HUD et libellés du rejeu

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-socle.md](contrat-socle.md), [contrat-vues.md](contrat-vues.md), [contrat-cas.md](contrat-cas.md).

- Objectif : `HudPublisher` remplit `FrameView.Hud` (textes, couleurs, fraction du volant, tuiles et bandes de pneus, ligne météo, libellés du rejeu) ; `MinimalHud` et `ReplayController` affichent ces valeurs et perdent leurs formats, seuils et couleurs.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Gameplay/MinimalHud.cs` (220-228, 244-310, 368-440), `Gameplay/MinimalHud.Fault.cs` (lecture seule : bandeaux déjà publiés), `Gameplay/ReplayController.cs` (51-146), `RacingGameRoot.Presentation.cs` (38-43) ; publieur `src/RacingGame.Host/Presentation/HudPublisher.cs`.
- Formatage sans allocation dans des tampons fixes (`Utf8Formatter`, `TryFormat` sur `Span<byte>`), culture fixée comme le code d'origine. `HudView.BandsPerTire` = nombre de bandes de `SetTireData`.
- Ne pas modifier `FrontierePresentationScenarios.cs` ; une valeur attendue fausse = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=équivalence HUD|champs consommés|client factice|client image seule` ; build du client Godot.
- Critère de sortie : scénarios verts, 0 octet par `Tick`, plus de `FormatTime`, `TireTemperatureColor` ni `SteeringText` dans le client. Essai en jeu à lister : HUD identique, en sec et sous la pluie, et en rejeu.
