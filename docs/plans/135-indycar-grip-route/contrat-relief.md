# Contrat — rugosité sur l'empreinte

Lu par les prompts 02 et 04.

## Option

- `physicsModel.roadProfile` dans `vehicle.json` : `{ "sampling": "patch" }`. Bloc absent ou `"hub"` = chemin historique, mêmes opérations et mêmes bits. Toute autre valeur ou clé : `InvalidDataException` qui nomme le chemin JSON, comme `PhysicsModelParser.Suspension`.
- Code : enum `RoadProfileSampling { Hub, Patch }` à côté de `PhysicsModelSuspensionProducer`, propriété `PhysicsModelSpecs.RoadProfileSampling` (défaut `Hub`), lue dans `PhysicsModelParser`, documentée dans `content/vehicles/vehicle.schema.json`. Aucun branchement sur le nom du véhicule.

## Calcul

```
// VehicleSimulator.Soil.cs
internal static float RoadProfilePatchAverage(ReadOnlySpan<Vector3> points, ReadOnlySpan<float> weights,
    float amplitudeMeters, float wavelengthMeters)
    s = Σ weights[i] ; si !(s > 0) → 0
    retourne Σ weights[i] × RoadProfileAt(points[i], amplitudeMeters, wavelengthMeters) / s
```

- `TrySampleTireContact`, branche cinq points : conserver par roue, dans des tableaux de champs préalloués (`_profilePoints`, 4 × 5 `Vector3` ; `_profileWeights`, 4 × 5 `float`), les points `center + offsets[i]` et les poids de mélange déjà calculés (0 pour un point sans contact). Branche à un point : un seul point de poids 1. Aucun calcul ajouté en mode `Hub`.
- `RoadProfileHeight` en mode `Patch` : remplacer `RoadProfileAt(hub, …)` par `RoadProfilePatchAverage` sur ces points et poids, même amplitude et même longueur d'onde. Couverture des vibreurs (`_wheelKerbCoverage`) et profil des sols meubles (`SoilProfileAt`, au moyeu) inchangés. Ne pas ajouter la rugosité au relief maillé, qui est déjà échantillonné.
- Coût : 5 évaluations au lieu d'une par roue, zéro allocation dans le pas.

## Cas de référence (tests unitaires)

- Un point, poids 1 → égal au bit à `RoadProfileAt(point, …)`.
- Poids tous nuls → 0.
- Cinq points confondus, poids (2, 1, 1, 1, 1) → `RoadProfileAt(point)` à 10⁻⁷ m près (A = 0,005 m).
- Deux points `c ± d`, poids 1 : pour chaque onde de nombre d'onde k et direction u, la moyenne vaut la valeur en c multipliée par cos(k · u·d). Le test recalcule la somme des trois ondes indépendamment, à 10⁻⁶ m près.
- Convergence, dimensions IndyCar (0,055 × 0,085 m), poids de plat (2, 1, 1, 1, 1), A = 0,005 m, λ = 0,9 m, caps 0°, 30°, 60° et 90°, 2 000 positions sur 100 m : référence = moyenne uniforme sur une grille 41 × 41 du rectangle de l'empreinte. Exiger RMS(5 points − référence) ≤ 0,5 × RMS(moyeu − référence).
