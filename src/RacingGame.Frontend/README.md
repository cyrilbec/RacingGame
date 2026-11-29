# RacingGame.Frontend

## Rôle

Logique pure du client, sans moteur : caméra (`Camera/CameraRig`), contenu et catalogues (`Content/`, `IContentStore`), réglages JSON (`Settings/`), calculs de piste (`Track/`) et de météo (`Weather/`, dont `WeatherLookModel` et `RubberOverlayGeometry`), préréglages de repère moteur (`EngineCoordinates`).

## Types publics principaux

- `EngineCoordinates` : préréglages de repère (Godot, Unreal, Unity) et formules de conversion.
- `CameraRig` : cycle des vues, poursuite, regard, rétroviseurs, FOV, caméra libre.
- `IContentStore` : accès au contenu et aux catalogues.
- `WeatherLookModel`, `RubberOverlayGeometry` : formules météo et géométrie de gomme.
- Réglages JSON (`Settings/`) et leur importeur de `.cfg` côté client.

## Règle de dépendance

- Aucune référence à Godot ni à un moteur : le projet doit rester compilable seul, compatible AOT (`IsAotCompatible`).
- Dépend du cœur physique et des contrats JSON, jamais de `RacingGame.Host` ni du client.
- `RacingGame.Host` et le client Godot dépendent de ce projet, dans ce sens uniquement.

## Voir aussi

- [Guide de portage moteur](../../docs/portage-moteur.md) : contrat des shaders, cibles Unreal et Unity.
- [RacingGame.Host](../RacingGame.Host/README.md) : composition et façade `GameHost`.
