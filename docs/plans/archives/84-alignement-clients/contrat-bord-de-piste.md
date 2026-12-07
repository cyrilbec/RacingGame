# Contrat — comportement des modèles de bord de piste

Lu par le prompt 06.

- Contrat (`src/RacingGame.Host.Contract/StageLook.cs`, à côté de `NodeBehaviorKind`) : `public enum TracksideBehaviorKind { None, PersonSway, FlagWave }`. Vocabulaire fermé : `rg_vocab.py` régénéré (`dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`).
- `TracksideModelInfo` (`SceneInfo.cs` ~50) reçoit `TracksideBehaviorKind Behavior` (défaut `None`) ; JSON de la description de scène (`SceneDescriptionJson.cs`) : `"behavior": "PersonSway"`, champ omis si `None`.
- Contenu : `content/trackside/assets.json` porte `"behavior"` sur chaque modèle `person_*` (`PersonSway`) et sur `flag_pole` (`FlagWave`). Lu par `RacingGame.Frontend/Scene/Placement.cs` `ReadModels` (~157-176) ; valeur inconnue = erreur de chargement.
- Constantes dans `PresentationConstants` (`SceneConstants.cs`) : `PersonSwayAmplitudeMeters` 0,025, `PersonSwaySpeed` 1,4 (rad/s), `PersonSwayHeightMeters` 1,6, `PersonSwayPhasePerInstance` 1,7. Le drapeau reprend les constantes actuelles de `TracksideFlag.cs` (~36-52), déplacées à l'identique en `FlagWave*`.
- Formule du balancement (dans les deux moteurs, au shader ou au matériau) : k = (hauteur locale / `PersonSwayHeightMeters`)², décalage horizontal = `PersonSwayAmplitudeMeters` × k × sin(t × `PersonSwaySpeed` + id × `PersonSwayPhasePerInstance`) sur les deux axes horizontaux, comme aujourd'hui dans `TracksideSway.cs` ~13-28. La hauteur et l'amplitude sont en mètres, donc ×100 dans Unreal.
- Godot : `TracksideSway.Applies`/`Prefix` et `TracksideFlag.Asset` disparaissent ; `TracksideField.cs` ~286 choisit sur `case TracksideBehaviorKind.PersonSway` / `FlagWave`.
- Unreal : entrées `("TracksideBehaviorKind", "PersonSway")` et `("TracksideBehaviorKind", "FlagWave")` dans `HANDLERS` (`tools/unreal/rg_look_import.py` ~313), matériau à décalage de position (World Position Offset) créé par l'import ; `FlagWave` réutilise `wind_sway` (~245).
