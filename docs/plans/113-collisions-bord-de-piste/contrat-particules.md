# Contrat — particules de débris

Lu par les prompts 10, 11 et 14.

- `ParticleKind.Debris = 11` (`src/RacingGame.Host.Contract/Particles.cs`) ; `ParticleKinds.Count = 12`. Reporter la valeur partout où le compte ou l'énumération est recopié (`rg_host.h` et sa copie Unreal, tests d'alignement, `FrontiereParticulesScenarios`, `NativeHostScenarios`), avec relèvement de version d'API si le compte fait partie de l'ABI (précédent : API 25).
- Apparence (`src/RacingGame.Host/Presentation/ParticleLooks.cs`) : copie de l'entrée `Clod`, puis `Kind = Debris`, `LifetimeSeconds = 2.5`, `LifetimeRandomness01 = 0.3`, `Collision = 2` (rebond), `Lit = 1`.
- Émission dans `ParticlePublisher.Publish`, pour chaque `TracksideObjectView` de `Family = 2`, en comparant `Flags` à la valeur de la trame publiée précédente (tableau `byte[]` dimensionné une fois par `ConfigureTrackside(int count)`, remis à la valeur initiale par `Reset`) :
  - bit 2 passe de 0 à 1 (casse) : 16 particules ;
  - bit 1 passe de 1 à 0 (choc qui réveille) : 4 particules.
- Particule : `Position` = position de la pose + tirage uniforme dans un cube de ±0,3 m ; `Velocity` (m/s, convertie par `EngineCoordinates` comme les autres) = z ∈ [1 ; 3], x et y ∈ [−2 ; 2] ; `Scale = 1` ; `Seed` tiré ; `Car = 255` (bord de piste), `Wheel = 0`, `Surface = 0`, `Flags = 0`.
- Tirages sur un `SplitMix` séparé, graine `0x5EEDD0B5`, remis à zéro par `Reset` : sans objet de bord de piste, la suite des autres particules est identique au bit.
- Aucune allocation par trame ; si la zone de sortie est pleine, les débris en trop sont abandonnés.
- Clients : `Car = 255` = émetteur monde unique (ni voiture ni roue), apparence lue dans `ParticleLookView` de `Kind = 11`.
