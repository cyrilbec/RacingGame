# Contrat — chargement (SessionInfo)

Lu par les prompts 01, 04, 05, 09, 11, 18. Fichiers : `src/RacingGame.Host/SessionInfo*.cs`, `GameHost.Info.cs`.

## Règles

- `GameHost.Info` (type `SessionInfo`) est lu une fois après `Start`, valable jusqu'à `Dispose`. DTO immuables (`record`, tableaux en lecture seule) ; aucun type de `Physics`, `Session`, `Frontend`, `Controls`. Positions et directions déjà converties par `EngineCoordinates`, unités SI.
- Le client n'ouvre plus de manifeste physique : il assemble ses nœuds depuis `SessionInfo`. Le manifeste `vehicle.json` reste lu par l'hôte ; la section visuelle (`visual`, ancrages, écran de tableau de bord, voyants, essuie-glaces, cockpit) est copiée dans `SessionInfo.Vehicle.Visual` sous forme de DTO.
- Contenu fourni par le client à l'hôte (`HostContent`, déclaré dans `RacingGame.Host`) : lecture d'octets et listage par chemin relatif au package, dossier utilisateur, identifiant du moteur (`HostEngine` : `Godot`, `Unreal`, `Unity`) ; l'hôte l'adapte aux types de `Frontend`. Le client n'importe ni `IContentStore` ni `EngineCoordinates`.

## Disposition (à relever par le prompt 01 dans `VehicleAssembler`, `RacingGameRoot._Ready`, `RubberOverlay`, `WeatherLook`, `VehicleView.*`)

| Bloc | Contenu minimal |
|---|---|
| `Vehicle.Id`, `Vehicle.Name` | identifiants et libellés des menus |
| `Vehicle.Dynamics` | rayon de roue, ratio de direction, angle de roue maximal (`EffectiveMaximumRoadWheelAngleRadians`), régime de ralenti, nombre de rapports avant, masse volumique du carburant, répartition de frein par défaut, affaissement statique, pose de départ, nombre et plages de signaux de tableau de bord affichés |
| `Vehicle.Wheels[4]` | position de repos du moyeu (repère caisse), rayon, largeur, géométrie du pneu et profil du HUD (`TireHudProfile`) |
| `Vehicle.Visual` | chemin de la scène, noms de nœuds, voyants (`dashboardLights`), mise en page de l'écran, essuie-glaces (`WiperSpecs`), cockpit, zones de dégâts (`DamageSpecs.ZoneName`, déformation maximale) |
| `Stage` | identifiant, longueur de parcours, points de contrôle, maillage de collision pour la superposition de gomme (`Terrain`), grille de gomme et d'eau (dimensions, `RubberLevelSettings`) |
| `Conditions` | météo programmée (`IsDry`, préréglage), composé de pneu, mode de dégâts |
| `Cockpit` | réglages disponibles par véhicule (ABS, TC, répartition, cartographie) : noms et bornes |

Tout champ ajouté à `SessionInfo` cite sa lecture actuelle dans un commentaire `///` d'une ligne (fichier client, ligne).

## Cas de référence

Scénario « frontière : équivalence chargement » : pour le véhicule et la spéciale par défaut, chaque nombre de `SessionInfo` égale la valeur lue aujourd'hui par le client dans `VehicleSpecs`, `StageSetup` et `VehiclePackageDefinition` (égalité exacte pour les `float` copiés).
