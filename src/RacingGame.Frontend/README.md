# RacingGame.Frontend

## Rôle

Logique pure du client, sans moteur : caméra (`Camera/CameraRig`), contenu et catalogues (`Content/`, `IContentStore`), réglages JSON (`Settings/`), calculs de piste (`Track/`) et de météo (`Weather/`, dont `WeatherLookModel` et `RubberOverlayGeometry`), préréglages de repère moteur (`EngineCoordinates`).

## Types publics principaux

- `EngineCoordinates` : préréglages de repère (Godot, Unreal, Unity) et formules de conversion.
- `CameraRig` : cycle des vues, poursuite, regard, rétroviseurs, FOV, caméra libre ; propriétés `ViewFeel*` (regard vers le virage, horizon) et `TrackedHead*` (suivi de tête), nulles par défaut, qui s'ajoutent au regard commandé et aux mouvements de tête en vues habitacle et capot.
- `ScreenFieldOfView` : champ de vision vertical d'un écran, 2·atan(h / 2d), d'après la diagonale, le rapport et la distance de l'œil ; angle indicatif des écrans latéraux d'un triple écran.
- `ViewFeelDynamics` : regard vers le virage (lacet lissé d'après la vitesse de lacet mesurée et celle qu'annonce le braquage, borné à 25°) et stabilisation de l'horizon (part du roulis et du tangage de la caisse). La courbure de l'axe de la piste à venir n'est pas utilisée.
- `OpenTrackPacket`, `HeadTrackingFilter` : paquet OpenTrack (six doubles little-endian, 48 octets ; x, y, z en cm, lacet, tangage, roulis en degrés) et pose de tête bornée, recentrable, lissée, ramenée au centre sans flux. Les sens des axes d'OpenTrack sont une hypothèse à vérifier avec un casque réel (d'où les trois inversions).
- `IContentStore` : accès au contenu et aux catalogues.
- `WeatherLookModel`, `RubberOverlayGeometry` : formules météo et géométrie de gomme.
- Réglages JSON (`Settings/`) : `SimulationSettings` (cadences, priorité et affinité du thread physique), `WeatherSettings`, `RubberLevelSettingsStore`, `ViewFeelSettings` (`view-feel.json` : volant virtuel, extrapolation, regard vers le virage, horizon, écran, suivi de tête ; communs à tous les véhicules).
- `VehicleCatalog`, `StageCatalog` et `DirectoryContentStore` (`Content/`) : lecture des paquets de véhicules et de spéciales.
- `Scene/` : `StageSceneDescription` (herbe, végétation, bord de piste, rubans, passages couverts, look, œil) et `VehicleSceneDescription` (œil, pivot, rôles de matériaux, peinture, nœuds). Source unique lue par Godot et par l'import Unreal (API C version 15) ; ne pas recopier ces règles dans un client.

## Faune

`Wildlife/` : `WildlifeData.TryLoad(store, stageId)` lit `content/wildlife/species.json`, `content/wildlife/<id>/rig.json` et `content/stages/<id>/wildlife.json` (null sans `wildlife.json`) ; seul lecteur de ces fichiers. Le comportement reste dans `RacingGame.Host/Wildlife/`.

## Règle de dépendance

- Aucune référence à Godot ni à un moteur : le projet doit rester compilable seul, compatible AOT (`IsAotCompatible`).
- Dépend de `RacingGame.Controls`, `RacingGame.Physics` et `RacingGame.Session`, jamais de `RacingGame.Host` ni d'un client.
- `RacingGame.Host` dépend de ce projet, dans ce sens uniquement ; un client ne référence que `RacingGame.Host`.

## Voir aussi

- [Guide de portage moteur](../../docs/portage-moteur.md) : contrat des shaders, cibles Unreal et Unity.
- [RacingGame.Host](../RacingGame.Host/README.md) : composition et façade `GameHost`.
