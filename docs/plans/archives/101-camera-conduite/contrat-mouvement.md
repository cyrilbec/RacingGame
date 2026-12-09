# Contrat — mouvement de caméra

Lu par les prompts 01, 02, 03. Namespace `RacingGame.Frontend`, fichier `Camera/CameraMotion.cs`.

## Signatures

```csharp
public readonly record struct CameraShake(Vector3 CockpitOffsetIso, float CockpitPitchDownRad, Vector3 ChaseOffsetBody);
public sealed class CameraMotion {
    public CameraShake Current { get; }
    public void Reset();
    public void Step(float deltaSeconds, Vector3 specificForceBody, float intensity); // intensité 0 à 2
}
// dans CameraRig :
public CameraShake Shake { get; set; }
```

## Formules

`d = force - (0, 0, 9.80665)`, chaque composante bornée à ±50. `deltaSeconds` borné à 0,1 ; ≤ 0 ou non fini : rien. Force non finie : `Reset`. Sous-pas `h <= 1/480 s` ; Euler semi-implicite (vitesse puis position) ; en butée, la composante de vitesse est annulée.

- Habitacle : passe-haut 4 Hz : `low += (d - low) * (1 - exp(-h*2π*4))` ; `hp = d - low`. Résonateur par axe, `ω = 2π*9`, ζ = 0.35 : `a = -0.5*hp - ω²x - 2ζω v`. `x` borné à ±0.015 m.
- Tangage habitacle : `clamp(-x.Z * 0.6, -0.01, 0.01)` (positif : regarde vers le bas).
- Poursuite : ressort `ω = 2π*1.5`, ζ = 0.8 : `a = -c*d - ω²y - 2ζω w`, c = (3.0, 1.5, 1.5) par axe. `y` borné à ±(0.5, 0.35, 0.35) m.
- Sortie = (x, tangage, y) × `clamp(intensity, 0, 2)` ; l'intensité ne change pas l'état interne.

## Application dans `CameraRig`

- Habitacle et capot : position locale + `Shake.CockpitOffsetIso` ; rotation × `Rotation(RightAxis, -Shake.CockpitPitchDownRad)` (en dernier).
- Poursuite : `position = voiture + _chaseOffset + Transform(Shake.ChaseOffsetBody, rotationVoiture)` ; le point visé ne change pas ; le lissage de `_chaseOffset` n'inclut pas la secousse.
- Regard arrière et caméra libre : rien.

## Cas de référence (pas de 1/60 s)

- Force (0,0,9.80665) pendant 2 s : tout est nul à 1e-6 près.
- d = (-10,0,0) pendant 3 s (freinage) : poursuite X = +0.338 ± 0.005 (la caméra avance) ; |habitacle| < 1e-4.
- d = (0,10,0) pendant 3 s : poursuite Y = -0.169 ± 0.005.
- Force nulle (chute libre) 3 s : poursuite Z = +0.166 ± 0.005.
- Repos 1 s, puis d.Z = 30 pendant 0,05 s : pic |habitacle.Z| entre 0.002 et 0.015 ; 1 s après, < 0.0005.
- Intensité 0 : sortie nulle. Intensité 2 : double de l'intensité 1 à 1e-6 près.
- Freinage de 2 s à 60 et à 240 images/s : poursuite X égale à 0.002 près.
- 0 allocation par `Step`.
