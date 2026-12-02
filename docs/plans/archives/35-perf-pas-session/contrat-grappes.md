# Contrat — grappes d'adversaires

Lu par les prompts 05 et 06. Objectif : les pas des adversaires sont parallèles et pourtant identiques au bit près à l'ordre série actuel (joueur, puis adversaires par indice croissant).

## État partagé écrit ou lu pendant le pas d'un adversaire (audit au 2026-12-02, à confirmer au prompt 05)

| Accès | Fichier ~ligne | Traitement |
|---|---|---|
| `TrackRubberState.DepositFromWheel`, `DepositDebris`, `ThrowDebris`, `GripFactor` | `Track/TrackRubberState.cs` ~41-98, appel `VehicleSimulator.cs` ~346-353, `VehicleSimulator.Tires.cs` ~229 | cellules locales → grappes |
| `TrackWaterState.ApplyWheelPass`, `DepthMeters` | `Track/TrackWaterState.cs` ~358-402, `VehicleSimulator.Water.cs` ~58-64 | cellules locales → grappes |
| `TrackWaterState._wheel += thrown` (somme globale, lue seulement par `Budget` et la sauvegarde) | `TrackWaterState.cs` ~400 | journal par voiture, rejoué dans l'ordre des indices |
| `TrackRubberState._hasDebris = true` | ~87, ~96 | idempotent : `Volatile.Write`, sans autre traitement |
| `TrackRubberState.DepositObserved` (écoute de calibrage) | ~26, ~45 | non nul → chemin série |
| Source de commande d'un adversaire qui lit l'état de piste partagé | `IDriverCommandSource` | `ReadsSharedTrackState` vrai → chemin série |

Tout autre accès partagé trouvé au prompt 05 (barrières, `RacingLine` partagée de `GameHost.Compose.cs` ~164, terrain) : lecture seule confirmée, sinon arrêt `Bloqué` avec la liste.

## Portée d'accès

- `float AccessReachMeters` sur `TrackRubberState` et `TrackWaterState`. C'est la distance maximale, en coordonnées de route, entre le point de contact projeté `(station, offset)` d'une roue et toute cellule que la roue lit ou écrit pendant un pas. Elle couvre :
  - pour la gomme : la largeur du pneu, `MarblesThrowMeters` plus la fenêtre de 0,4 m, `DebrisSplatRadiusMeters`, la lecture des trois cellules de `Sample` ;
  - pour l'eau : l'empreinte `low-1`..`high+1`, une station `_stationStep`.
- La formule est écrite au prompt 06 d'après le code et vérifiée par scénario : aucune cellule touchée au-delà de `AccessReachMeters`.
- `R = max(rubber.AccessReachMeters, water.AccessReachMeters)`, calculée une fois dans `ConfigureTrackRubber` / `ConfigureTrackWater`.

## Empreinte et règle de grappe

- `IVehicleStepSource.ReadFootprint(out WheelFootprint footprint)` : quatre points de contact monde `(x, y)` et `OffGrid`. `OffGrid` est vrai si une roue a `|offset| > HalfWidth + R` ou une station hors de la route non bouclée. La lecture se fait après chaque pas, pour le pas suivant, sans allocation.
- Distance de fusion `D = 2R·K + 2·(|v_i| + |v_j|)·dt + 1 m`. `K = 1 + (HalfWidth + R)·κmax` corrige la distorsion des coordonnées de route en virage. κmax = max `|RoadFrame.Curvature|` sur `RoadAlignment.Frames`, calculé une fois à la configuration.

## Signatures

```csharp
// RacingGame.Physics.Contracts : écrit par le solveur après chaque pas.
public struct WheelFootprint { public Vector2 FrontLeft, FrontRight, RearLeft, RearRight; public bool OffGrid; }
// IVehicleStepSource (contrat-pas-leger.md) reçoit :
void ReadFootprint(out WheelFootprint footprint);

// RacingGame.Session, internal static, 0 allocation. Rend le nombre de grappes ;
// clusterOf[i] = numéro de grappe de l'adversaire i, grappes numérotées par leur plus petit indice.
internal static class OpponentClusters
{
    public static int Build(ReadOnlySpan<WheelFootprint> footprints, ReadOnlySpan<float> speedsMps,
        float reachMeters, float curvatureFactor, float dtSeconds, bool sharedTrack, Span<int> clusterOf);
}

// RacingGame.Physics.Track : journal du cumul `_wheel`, capacité fixe de 64 entrées (au-delà : InvalidOperationException).
public sealed class WheelVolumeJournal { public int Count { get; } public void Add(double v); public void Clear(); }
// TrackWaterState : [ThreadStatic] journal courant. Non nul : ApplyWheelPass ajoute `thrown` au journal au lieu de `_wheel`.
public static WheelVolumeJournal? JournalOnThisThread { get; set; }
public void ReplayJournal(WheelVolumeJournal journal); // `_wheel += v` dans l'ordre, puis Clear
```

- La session journalise toujours les adversaires, en série comme en parallèle. Le joueur garde l'écriture directe. L'ordre des additions reste joueur, puis adversaire 0, 1, et ainsi de suite.

## Cas numériques de `OpponentClusters.Build` (R = 1, K = 1, dt = 0,0005, vitesses nulles : D = 3 m)

| Cas | Entrée (les quatre roues d'une voiture au même point) | Sortie `clusterOf` |
|---|---|---|
| sous le seuil | A (0,0) ; B (2,9 ; 0) | [0, 0], rend 1 |
| au-dessus | A (0,0) ; B (3,1 ; 0) | [0, 1], rend 2 |
| transitif | A (0,0) ; B (2,5 ; 0) ; C (5 ; 0) | [0, 0, 0], rend 1 |
| ordre | A (0,0) ; B (100,0) ; C (1,0) | [0, 1, 0], rend 2 |
| hors grille | A, B, C éloignées, B `OffGrid` | [0, 0, 0], rend 1 |
| sans piste partagée | A et B à 0,5 m, `sharedTrack` faux | [0, 1], rend 2 |
- Deux adversaires sont dans la même grappe si une paire de leurs roues est à une distance 2D monde ≤ `D`. La relation est transitive (union-find sur 31 entrées, tableaux préalloués).
- Un adversaire `OffGrid` place tous les adversaires dans une seule grappe pour ce pas, c'est-à-dire un pas en série.
- Sans gomme ni eau partagées : une grappe par adversaire.
- Ordre :
  - les grappes sont numérotées par leur plus petit indice ;
  - dans une grappe, les adversaires sont exécutés par indice croissant ;
  - le journal `_wheel` est rejoué après la phase parallèle, adversaire 0 en premier.
- Pourquoi c'est exact : une roue dont la projection est exacte touche seulement des cellules à moins de `R` d'elle. Deux grappes distinctes ne partagent donc aucune cellule. Chaque adversaire lit alors les mêmes valeurs qu'en série.
