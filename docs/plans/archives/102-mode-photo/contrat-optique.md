# Contrat — optique et état

Lu par les prompts 01, 02. Namespace `RacingGame.Frontend`, fichier `Camera/PhotoMode.cs`.

## Signatures

```csharp
public readonly record struct PhotoSharpness(float NearMeters, float FarMeters); // FarMeters 0 = infini
public static class PhotoOptics {
    public static float VerticalFovDegrees(float focalMm);   // 2*atan(24 / (2*focal))
    public static PhotoSharpness Sharpness(float focalMm, float fNumber, float focusMeters);
}
public enum PhotoSetting { Focal, Aperture, Exposure }
public sealed class PhotoMode {
    public bool Active { get; }
    public float FocalMm { get; }      // défaut 35
    public float FNumber { get; }      // défaut 5.6
    public float ExposureEv { get; }   // défaut 0
    public uint CaptureSerial { get; } // +1 par demande
    public void Enter();
    public void Exit();
    public void Adjust(PhotoSetting setting, int steps);
    public void RequestCapture();      // ignoré si inactif
}
```

## Règles

- Crans de focale (mm) : 14, 18, 24, 28, 35, 50, 70, 85, 105, 135, 200. Ouvertures : 1.4, 2, 2.8, 4, 5.6, 8, 11, 16. Exposition : pas de 1/3 IL, bornée à ±3. `Adjust` avance de `steps` crans, borné aux extrémités, ignoré si inactif.
- `Enter` garde les réglages de la fois précédente.
- Netteté (en mm) : `c = 0.03`, `H = f²/(N*c) + f`, `s = max(focus*1000, f+1)` ; `near = s*(H-f)/(H+s-2f)` ; `far = s < H ? s*(H-f)/(H-s) : 0`.

## Cas de référence (0,5 %)

- FOV : 35 mm → 37.85 ; 50 → 26.99 ; 24 → 53.13.
- f = 50, N = 2.8, mise au point 5 m : proche 4.287 m, loin 5.998 m.
- f = 24, N = 8, mise au point 10 m : proche 1.939 m, loin 0 (infini).
- Depuis les défauts : focale +1 → 50, -100 → 14 ; ouverture +100 → 16 ; exposition +30 → 3.
- Inactif : `Adjust` et `RequestCapture` sans effet.
