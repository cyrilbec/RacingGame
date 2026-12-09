# Contrat — plans et montage

Lu par les prompts 01, 03, 04. Namespace `RacingGame.Frontend`.

## Signatures

```csharp
public enum ReplayShotKind { Tele = 1, Chase = 2, Onboard = 3, Ground = 4, Helicopter = 5, Wheel = 6 } // = CameraView.ReplayShot
public static class ReplayShotPoses {
    public static CameraPose Post(in ReplayPost post, Vector3 car, float carHeightMeters);
    public static CameraPose Helicopter(Vector3 car, float yawRad);
    public static CameraPose Wheel(Vector3 car, Quaternion carRotation);
}
public readonly record struct ReplayCarSample(double Seconds, float StationMeters, float VerticalForceMps2); // force spécifique caisse, 9,81 au repos
public readonly record struct ReplayCut(ReplayShotKind Shot, int PostIndex); // PostIndex -1 hors poste
public sealed class ReplayEditor {
    public ReplayEditor(ReplayTrack track, ReplayPost[] posts);
    public void Reset();
    public ReplayCut Update(in ReplayCarSample car);
}
```

## Poses

Orientation « regarder » : X caméra vers la cible, Z monde en haut (même formule que `CameraDirector.LookRotation`).

- `Post` : œil = `post.EyeIso`, regarde `car`. FOV = `2*atan(h / (2*fraction*d))` en degrés, borné [8, 75] ; d = distance, fraction 0.15 (`Tele`) ou 0.25 (`Ground`).
- `Helicopter` : `f = (cos yaw, sin yaw, 0)` ; œil = `car - f*18 + (0,0,22)` ; regarde `car + f*4` ; FOV 35.
- `Wheel` : œil local (-0.1, 1.35, 0.15), cible locale (1.5, 0.75, -0.15) ; œil = `car + R*œil` ; rotation = `R * regarder(cible - œil)` ; FOV 62.

## Montage

Constantes : plan minimal 3 s, maximal 9 s, approche 80 m, dépassement 40 m, saut : force verticale < 3 m/s² pendant 0,15 s.

- Premier appel, après `Reset`, temps qui recule ou saute de plus de 1 s : état effacé, choisir un plan.
- Poste en approche : celui de plus petit `AheadMeters(voiture, poste)` dans [0, 80], différent du dernier poste utilisé.
- Saut : plan `Onboard` ou `Wheel`, âge ≥ 1 s, saut détecté → `Helicopter`.
- Sinon couper si : âge ≥ 9 ; ou âge ≥ 3 sur un plan de poste et voiture à plus de 40 m après lui (distance signée, ramenée à ±tour/2 si bouclé) ; ou âge ≥ 3 hors poste et poste en approche.
- Choisir : poste en approche → `Tele` ou `Ground` selon son type ; sinon le suivant de la rotation `Helicopter, Onboard, Chase, Wheel` (indice qui avance à chaque usage, en sautant le plan en cours).

## Cas de référence

- Poses : `Helicopter((0,0,0), 0)` : œil (-18, 0, 22), axe (0.7071, 0, -0.7071). `Post` `Tele`, œil (0,10,0), voiture (0,0,0), h = 1.3 : FOV 46.86 ; `Ground` : 29.15. `Wheel` à l'identité : œil (-0.1, 1.35, 0.15), axe (0.922, -0.346, -0.173). Tolérance 0,01.
- Droite 600 m (postes 200 et 400, `Tele`), voiture à 30 m/s depuis la station 0, pas de 1/60 s, force 9,81 : `Helicopter` sur [0, 4), `Tele` poste 0 sur [4, 8), `Onboard` sur [8, 11), puis `Tele` poste 1 (bornes ± 0,05 s).
- Voiture arrêtée à la station 0 : `Helicopter`, `Onboard`, `Chase`, `Wheel`, `Helicopter`, une coupe toutes les 9 s.
- Arrêtée, force 0 de t = 10,5 à 10,8 s (plan `Onboard`) : `Helicopter` à 10,65 ± 0,05 s.
- Deux éditeurs recevant la même suite rendent les mêmes coupes ; 0 allocation par `Update`.
