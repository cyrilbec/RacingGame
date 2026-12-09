# Contrat — route et postes

Lu par les prompts 01, 02, 04. Namespace `RacingGame.Frontend`. Un prompt peut ajouter, pas renommer.

## Signatures

```csharp
public sealed class ReplayTrack {
    public const float StepMeters = 2f;
    public ReplayTrack(ReadOnlySpan<Vector3> centers, float lapMeters); // centers[i] = station i*2 m, ISO ; lapMeters > 0 : bouclé
    public float LengthMeters { get; }                 // (n-1)*2
    public float LapMeters { get; }
    public Vector3 CenterAt(float station);            // interpolation linéaire, station bornée à [0, Length]
    public Vector3 ForwardAt(float station);           // CenterAt(s+2)-CenterAt(s-2), Z=0, normalisé ; nul : UnitX
    public float NearestStation(Vector3 position);     // échantillon le plus proche (3D)
    public float AheadMeters(float from, float to);    // to-from ; bouclé : ramené dans [0, lap)
}
public enum ReplayPostKind { Tele = 0, Ground = 1 }
public readonly record struct ReplayPost(float StationMeters, Vector3 EyeIso, ReplayPostKind Kind);
public static class ReplayPostPlanner {
    public static ReplayPost[] Plan(ReplayTrack track, Func<Vector3, float?>? groundHeightIso = null); // triés par station
}
public static class ReplayVisibility {
    public static bool TryLift(ref Vector3 eye, Vector3 car, Func<Vector3, float?> groundHeightIso);
}
```

## Placement

1. `turn(s)` = angle signé de `ForwardAt(s-20)` vers `ForwardAt(s+20)` : `atan2(a.X*b.Y - a.Y*b.X, a.X*b.X + a.Y*b.Y)`. Positif : virage à gauche.
2. Pour s = 20, 22, … ≤ Length-20 : un virage est une suite contiguë de stations avec `|turn| >= 25°` et de même signe. Son sommet est le milieu (arrondi à 2 m) entre la première et la dernière station où `|turn| >= max - 0.001 rad`.
3. Parcourir les sommets dans l'ordre ; ignorer celui à moins de 80 m du précédent retenu.
4. Combler : sur chaque intervalle [a, b] entre 0, les sommets retenus et Length, si `b-a > 250`, ajouter `n = ceil((b-a)/250) - 1` postes droits aux stations `a + (b-a)*k/(n+1)`.
5. Type : les postes de virage alternent `Ground`, `Tele`, `Ground`… ; les postes droits sont `Tele`.
6. Œil : `left = (-f.Y, f.X, 0)` avec `f = ForwardAt(s)` ; `side = -1` si virage à gauche, sinon `+1` (droit : `+1`). `Tele` : `centre + left*side*14 + (0,0,4.5)`. `Ground` : `centre + left*side*7 + (0,0,0.5)`.
7. Avec `groundHeightIso` : appliquer `TryLift` pour les voitures aux stations s-60, s, s+30 (bornées), l'une après l'autre sur le même œil.

## Visibilité

`TryLift` : cible = `car + (0,0,0.8)`. Visible si, pour t = 0.1, 0.2, …, 0.9, le point `eye + (cible-eye)*t` a `Z >= sol(point) + 0.3` (sol nul : ignoré). Sinon relever `eye.Z` de 1 m et recommencer, au plus 8 fois ; rend `false` (œil relevé de 8 m) si jamais visible.

## Cas de référence

- Droite de 600 m le long de +X, non bouclée : 2 postes `Tele` aux stations 200 et 400 (± 2) ; premier œil (200, 14, 4.5) à 0,1 m près.
- Droite 200 m vers +X, arc à gauche de 90° rayon 30 m, droite 200 m vers +Y (447 m) : exactement 1 poste, `Ground`, station 224 ± 4, œil (226.2, 3.8, 0.5) à 3 m près.
- Droite de 200 m : aucun poste.
- Droite de 600 m, sol = 3 si 5 < y < 9, sinon 0 : œil des postes à Z = 7.5 (± 0,01).
