# Contrat — instantané de l'état

Lu par les prompts 02, 03 et 04.

## Interface (`src/RacingGame.Physics/Contracts/ISimulationStateStore.cs`)

```csharp
public interface ISimulationStateStore        // facultative, comme IPhysicsTelemetrySource
{
    int StateSizeBytes { get; }               // fixe après construction
    void SaveState(Span<byte> destination);   // Length >= StateSizeBytes ; 0 allocation
    void LoadState(ReadOnlySpan<byte> source);
}
```

- Implémentée par `VehicleSimulator`, `TrackWaterState`, `TrackRubberState` et `StageTiming`.
- `PhysicsSession` expose `SaveState` et `LoadState`. Ordre : joueur, adversaires par indice, eau, gomme, chrono.

## Écriture (`src/RacingGame.Physics/Threading/StateWriter.cs`)

- `internal ref struct StateWriter` et `StateReader`.
- Méthodes : `Write`/`Read` pour `int`, `long`, `float`, `double`, `bool`, `Vector3`, `Quaternion`, `ReadOnlySpan<float>` / `Span<float>`, et `WriteStruct<T>`/`ReadStruct<T>` (`T : unmanaged`, via `MemoryMarshal`).
- **Mode mesure** (`StateWriter.Measuring()`) : compte les octets sans écrire ; il fixe `StateSizeBytes` au constructeur.
- **Composants** : chaque composant à état reçoit `internal void Save(ref StateWriter w)` et `internal void Load(ref StateReader r)`, à côté de son `Reset`.

## Ce qui compte comme état

- Tout ce qui influence un pas futur : champs mutables, contenu des tableaux, objets imbriqués, masse de carburant.
- Les specs dérivées de la masse sont recalculées au `Load` par le chemin existant (`ApplyFuelMass`, `CaptureStartMass` / `RestoreStartMass` dans `VehicleSimulator.Fuel.cs`).
- **Exclusions**, à justifier une par une dans le code : références de configuration en lecture seule (`_track`, setup, specs de départ) ; caches entièrement réécrits avant toute lecture dans le pas.

## Scénarios (prompt 02, `src/RacingGame.Physics.Headless/SnapshotScenarios.cs`)

- **`instantané : aller-retour au bit`** :
  1. A : Porsche 992 GT3 R, manœuvre « choc-frontal-degats » des empreintes, 2 000 pas, `SaveState(S)`, puis 1 000 pas : empreinte H1.
  2. B : neuf, 700 pas d'une autre manœuvre, `LoadState(S)`, les mêmes 1 000 pas : H2.
  3. Attendu : H1 == H2.
- **`instantané : tous les champs`** :
  1. Après `LoadState(S)` dans un solveur neuf C, comparaison profonde par réflexion de C et de A au moment de la sauvegarde. A est copié par un second `SaveState`, puis chargé dans un D comparé à C.
  2. Tous les champs d'instance des types de `RacingGame.Physics` sont parcourus récursivement ; tableaux élément par élément ; flottants par leurs bits.
  3. Une liste d'exclusions nommées, tenue dans le scénario, recopie les exclusions du code.
- **`instantané : piste et chrono`** : même aller-retour pour l'eau (pluie active), la gomme et `StageTiming`.
- **`instantané : zéro allocation`** : 0 octet sur 1 000 couples `SaveState`/`LoadState`.
