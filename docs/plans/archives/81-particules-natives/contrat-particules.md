# Contrat — particules publiées par l'hôte

Lu par les prompts 02, 03, 04, 05, 07, 08, 09, 10. Un prompt peut ajouter, pas renommer.

## Types (`src/RacingGame.Host.Contract/Particles.cs`, espace `RacingGame.Host`)

```csharp
public enum ParticleKind : byte { Smoke = 0, Steam = 1, Dust = 2, Grain = 3, Sheet = 4, Clod = 5, Turf = 6, Shred = 7, SprayBow = 8, SprayJet = 9, Impact = 10 }
public static class ParticleKinds { public const int Count = 11; }   // Impact : secondaire du client (contact d'un grain), jamais publié

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ParticleSpawnView        // 40 octets
{
    public Vector3 Position;           // repère et unités du moteur (Godot m, Unreal cm), comme SkidPointView
    public Vector3 Velocity;           // axes du moteur, unités du moteur par seconde
    public float Scale;                // > 0 : échelle imposée (Clod, Turf) ; 1 : le client tire entre ScaleMin et ScaleMax de l'apparence
    public uint Seed;                  // tirages visuels du client (rotation, durée, nuance), déterministe
    public byte Kind, Car, Wheel, Surface;   // ParticleKind ; 0 = joueur, i + 1 = adversaire i ; 0-3 ; HostSurfaceKind
    public byte Flags, Reserved0;      // Flags : bit 0 herbe, bit 1 boue
    public ushort Reserved1;
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ParticleLookView         // 96 octets ; longueurs en mètres (Unreal × 100)
{
    public byte Kind, Shape, Collision, Lit;   // Shape : 0 bouffée face caméra, 1 trait aligné sur la vitesse, 2 maillage ; Collision : 0 aucune, 1 disparaît au contact, 2 rebond ; Lit : 0 non éclairé, 1 éclairé
    public byte Fade, Reserved0; public ushort Reserved1;   // Fade : 0 bouffée, 1 gerbe, 2 opaque (voir OpacityPeak)
    public float LifetimeSeconds, LifetimeRandomness01, GravityMps2;   // gravité verticale, + vers le haut
    public float DampingMin, DampingMax;       // décélération linéaire, m/s²
    public float BaseSizeMeters, ScaleMin, ScaleMax;
    public float SizeStart, SizeMidT, SizeMid, SizeEnd;  // facteur de taille à t = 0, t = SizeMidT, t = 1 (durée de vie normalisée), linéaire entre
    public float OpacityPeak;                  // Fade 0 : 0 à t=0, pic à 0,10, 0,7·pic à 0,35, 0,27·pic à 0,70, 0 à 1 ; Fade 1 : 0, pic à 0,10, 0,6·pic à 0,40, 0 à 1 ; Fade 2 : pic constant
    public float SpinDegPerSecondMax, ShadeMin, ShadeMax, Bounce, Friction;
    public Vector3 ColorLinear;                // sols : (1,1,1), teinte du client
    public int CapacityPerEmitter;             // particules vivantes au plus par émetteur et par roue
}
```

`HostBufferLimits.ParticleSpawnCapacity = 4096` (`SceneConstants.cs`).

## Interfaces (`IGameSession.cs`)

- `IHostBuffers` : `[NativeExport("rg_host_particle_spawns")] ReadOnlySpan<ParticleSpawnView> ParticleSpawns { get; }` — particules de la dernière image présentée, vide entre deux images sans émission ; ordre : voiture, roue, genre (ordre de l'enum), puis tirage.
- `IHostBuffers` : `[NativeExport("rg_host_particle_spawns")] int ParticleSpawnsDropped { get; }` — particules abandonnées faute de capacité à cette image.
- `IGameSession` : `[NativeExport("rg_host_particle_looks")] int ParticleLooks(Span<ParticleLookView> looks);` — écrit `min(looks.Length, ParticleKinds.Count)` lignes indexées par `Kind`, rend le nombre écrit ; constant pendant une session.

## API C (`rg_host.h`, `rg_frame_view.h` régénéré si les types y vont)

```c
typedef struct rg_particle_spawn { rg_vec3 position; rg_vec3 velocity; float scale; uint32_t seed;
    uint8_t kind, car, wheel, surface, flags, reserved0; uint16_t reserved1; } rg_particle_spawn;   /* 40 */
typedef struct rg_particle_look { uint8_t kind, shape, collision, lit, fade, reserved0; uint16_t reserved1;
    float lifetime_s, lifetime_randomness, gravity_mps2, damping_min, damping_max, base_size_m, scale_min, scale_max,
    size_start, size_mid_t, size_mid, size_end, opacity_peak, spin_deg_per_s_max, shade_min, shade_max, bounce, friction;
    rg_vec3 color_linear; int32_t capacity_per_emitter; } rg_particle_look; /* 96 */
#define RG_PARTICLE_KIND_COUNT 11
#define RG_PARTICLE_SPAWN_CAPACITY 4096
/* dst NULL et capacity 0 : nombre disponible ; sinon min(capacity, disponible) copiés ; *dropped (peut etre NULL) = abandonnees. */
RG_API int32_t rg_host_particle_spawns(rg_host* h, rg_particle_spawn* dst, int32_t capacity, int32_t* dropped);
RG_API int32_t rg_host_particle_looks(rg_host* h, rg_particle_look* dst, int32_t capacity);
```

`RG_API_VERSION` et `Exports.ApiVersionValue` : valeur en place + 1 (une seule fois, prompt 02). Les champs `EffectsView.Spawns`, `Styles`, `SprayBowSpawns`, `SprayJetSpawns` restent publiés (diagnostics, HUD) ; seuls les rendus de particules cessent de les lire.
