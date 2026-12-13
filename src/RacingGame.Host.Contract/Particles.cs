using System.Numerics;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Genre de particule publié par l'hôte ; <see cref="Impact"/> est un secondaire du client (contact d'un grain), jamais publié.</summary>
public enum ParticleKind : byte { Smoke = 0, Steam = 1, Dust = 2, Grain = 3, Sheet = 4, Clod = 5, Turf = 6, Shred = 7, SprayBow = 8, SprayJet = 9, Impact = 10, Debris = 11 }

public static class ParticleKinds
{
    public const int Count = 12;
}

/// <summary>Une particule née pendant l'image (plan 81) ; repère et unités du moteur (Godot m, Unreal cm), comme <see cref="SkidPointView"/>.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ParticleSpawnView
{
    public Vector3 Position;
    /// <summary>Axes du moteur, unités du moteur par seconde.</summary>
    public Vector3 Velocity;
    /// <summary>Plus de 0 : échelle imposée (Clod, Turf) ; 1 : le client tire entre ScaleMin et ScaleMax de l'apparence.</summary>
    public float Scale;
    /// <summary>Tirages visuels du client (rotation, durée, nuance), déterministe.</summary>
    public uint Seed;
    /// <summary>Kind : <see cref="ParticleKind"/> ; Car : 0 = joueur, i + 1 = adversaire i, 255 = bord de piste (émetteur monde, ni voiture ni roue) ; Wheel : 0 à 3 ; Surface : <see cref="HostSurfaceKind"/>.</summary>
    public byte Kind, Car, Wheel, Surface;
    /// <summary>Flags : bit 0 herbe, bit 1 boue.</summary>
    public byte Flags, Reserved0;
    public ushort Reserved1;
}

/// <summary>Apparence d'un genre de particule, constante pendant une session ; longueurs en mètres (Unreal × 100).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct ParticleLookView
{
    /// <summary>Shape : 0 bouffée face caméra, 1 trait aligné sur la vitesse, 2 maillage ; Collision : 0 aucune, 1 disparaît au contact, 2 rebond ; Lit : 0 non éclairé, 1 éclairé.</summary>
    public byte Kind, Shape, Collision, Lit;
    /// <summary>Fade : 0 bouffée, 1 gerbe, 2 opaque (voir <see cref="OpacityPeak"/>).</summary>
    public byte Fade, Reserved0;
    public ushort Reserved1;
    /// <summary>Gravité verticale, + vers le haut.</summary>
    public float LifetimeSeconds, LifetimeRandomness01, GravityMps2;
    /// <summary>Décélération linéaire, m/s².</summary>
    public float DampingMin, DampingMax;
    public float BaseSizeMeters, ScaleMin, ScaleMax;
    /// <summary>Facteur de taille à t = 0, t = SizeMidT, t = 1 (durée de vie normalisée), linéaire entre.</summary>
    public float SizeStart, SizeMidT, SizeMid, SizeEnd;
    /// <summary>Fade 0 : 0 à t=0, pic à 0,10, 0,7·pic à 0,35, 0,27·pic à 0,70, 0 à 1 ; Fade 1 : 0, pic à 0,10, 0,6·pic à 0,40, 0 à 1 ; Fade 2 : pic constant.</summary>
    public float OpacityPeak;
    public float SpinDegPerSecondMax, ShadeMin, ShadeMax, Bounce, Friction;
    /// <summary>Sols : (1,1,1), teinte du client.</summary>
    public Vector3 ColorLinear;
    /// <summary>Particules vivantes au plus par émetteur et par roue.</summary>
    public int CapacityPerEmitter;
}
