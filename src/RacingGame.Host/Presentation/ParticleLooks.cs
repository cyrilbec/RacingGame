namespace RacingGame.Host;

/// <summary>Table des apparences des particules, indexée par <see cref="ParticleKind"/> (plan 81, <c>contrat-apparences.md</c>) ; valeurs du rendu Godot actuel.</summary>
internal static class ParticleLooks
{
    private static readonly ParticleLookView[] Rows =
    [
        new() { Kind = (byte)ParticleKind.Smoke, Shape = 0, Collision = 0, Lit = 0, Fade = 0, LifetimeSeconds = 1.8f, LifetimeRandomness01 = 0.3f, GravityMps2 = 0.7f, DampingMin = 0.8f, DampingMax = 1.6f,
            BaseSizeMeters = 1f, ScaleMin = 0.5f, ScaleMax = 0.9f, SizeStart = 0.4f, SizeMidT = 0.35f, SizeMid = 1.6f, SizeEnd = 3.2f, OpacityPeak = 0.8f,
            SpinDegPerSecondMax = 20f, ShadeMin = 1f, ShadeMax = 1f, Bounce = 0f, Friction = 0f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 220 },
        new() { Kind = (byte)ParticleKind.Steam, Shape = 0, Collision = 0, Lit = 0, Fade = 0, LifetimeSeconds = 1f, LifetimeRandomness01 = 0.3f, GravityMps2 = 1.2f, DampingMin = 1.2f, DampingMax = 2f,
            BaseSizeMeters = 1f, ScaleMin = 0.4f, ScaleMax = 0.7f, SizeStart = 0.4f, SizeMidT = 0.35f, SizeMid = 1.3f, SizeEnd = 2.2f, OpacityPeak = 0.3f,
            SpinDegPerSecondMax = 30f, ShadeMin = 1f, ShadeMax = 1f, Bounce = 0f, Friction = 0f, ColorLinear = new(0.95f, 0.97f, 1f), CapacityPerEmitter = 120 },
        new() { Kind = (byte)ParticleKind.Dust, Shape = 0, Collision = 0, Lit = 1, Fade = 0, LifetimeSeconds = 4f, LifetimeRandomness01 = 0.3f, GravityMps2 = 0.15f, DampingMin = 1.2f, DampingMax = 2.4f,
            BaseSizeMeters = 1f, ScaleMin = 0.35f, ScaleMax = 0.8f, SizeStart = 0.25f, SizeMidT = 0.35f, SizeMid = 1.5f, SizeEnd = 3.6f, OpacityPeak = 0.28f,
            SpinDegPerSecondMax = 15f, ShadeMin = 1f, ShadeMax = 1f, Bounce = 0f, Friction = 0f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 400 },
        new() { Kind = (byte)ParticleKind.Grain, Shape = 1, Collision = 1, Lit = 1, Fade = 2, LifetimeSeconds = 1.8f, LifetimeRandomness01 = 0.3f, GravityMps2 = -9.81f, DampingMin = 0.5f, DampingMax = 4f,
            BaseSizeMeters = 1f, ScaleMin = 0.5f, ScaleMax = 1.8f, SizeStart = 1f, SizeMidT = 0.35f, SizeMid = 1f, SizeEnd = 1f, OpacityPeak = 1f,
            SpinDegPerSecondMax = 0f, ShadeMin = 0.7f, ShadeMax = 1.2f, Bounce = 0f, Friction = 0f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 12000 },
        new() { Kind = (byte)ParticleKind.Sheet, Shape = 1, Collision = 1, Lit = 1, Fade = 0, LifetimeSeconds = 0.8f, LifetimeRandomness01 = 0.3f, GravityMps2 = -9.81f, DampingMin = 1f, DampingMax = 3f,
            BaseSizeMeters = 1f, ScaleMin = 0.6f, ScaleMax = 1.5f, SizeStart = 0.5f, SizeMidT = 0.35f, SizeMid = 1f, SizeEnd = 1.5f, OpacityPeak = 0.85f,
            SpinDegPerSecondMax = 0f, ShadeMin = 0.8f, ShadeMax = 1.1f, Bounce = 0f, Friction = 0f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 1500 },
        new() { Kind = (byte)ParticleKind.Clod, Shape = 2, Collision = 2, Lit = 1, Fade = 2, LifetimeSeconds = 3f, LifetimeRandomness01 = 0f, GravityMps2 = -9.81f, DampingMin = 0f, DampingMax = 0f,
            BaseSizeMeters = 0.007f, ScaleMin = 1f, ScaleMax = 1f, SizeStart = 1f, SizeMidT = 0.85f, SizeMid = 1f, SizeEnd = 0f, OpacityPeak = 1f,
            SpinDegPerSecondMax = 0f, ShadeMin = 0.75f, ShadeMax = 1.15f, Bounce = 0.12f, Friction = 0.9f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 1500 },
        new() { Kind = (byte)ParticleKind.Turf, Shape = 2, Collision = 2, Lit = 1, Fade = 2, LifetimeSeconds = 3f, LifetimeRandomness01 = 0.2f, GravityMps2 = -9.81f, DampingMin = 0.1f, DampingMax = 0.8f,
            BaseSizeMeters = 0.022f, ScaleMin = 1f, ScaleMax = 1f, SizeStart = 1f, SizeMidT = 0.85f, SizeMid = 1f, SizeEnd = 0f, OpacityPeak = 1f,
            SpinDegPerSecondMax = 0f, ShadeMin = 0.7f, ShadeMax = 1.15f, Bounce = 0.42f, Friction = 0.6f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 400 },
        new() { Kind = (byte)ParticleKind.Shred, Shape = 1, Collision = 1, Lit = 1, Fade = 2, LifetimeSeconds = 2.4f, LifetimeRandomness01 = 0.3f, GravityMps2 = -9.81f, DampingMin = 7.2f, DampingMax = 9f,
            BaseSizeMeters = 0.07f, ScaleMin = 0.6f, ScaleMax = 1.5f, SizeStart = 1f, SizeMidT = 0.85f, SizeMid = 1f, SizeEnd = 0f, OpacityPeak = 1f,
            SpinDegPerSecondMax = 0f, ShadeMin = 0.75f, ShadeMax = 1.25f, Bounce = 0f, Friction = 0f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 3000 },
        new() { Kind = (byte)ParticleKind.SprayBow, Shape = 0, Collision = 0, Lit = 0, Fade = 1, LifetimeSeconds = 0.6f, LifetimeRandomness01 = 0.3f, GravityMps2 = -9.8f, DampingMin = 0f, DampingMax = 0f,
            BaseSizeMeters = 1f, ScaleMin = 0.35f, ScaleMax = 0.7f, SizeStart = 0.6f, SizeMidT = 0.4f, SizeMid = 1.3f, SizeEnd = 1.9f, OpacityPeak = 0.45f,
            SpinDegPerSecondMax = 0f, ShadeMin = 1f, ShadeMax = 1f, Bounce = 0f, Friction = 0f, ColorLinear = new(0.92f, 0.96f, 1f), CapacityPerEmitter = 3000 },
        new() { Kind = (byte)ParticleKind.SprayJet, Shape = 0, Collision = 0, Lit = 0, Fade = 1, LifetimeSeconds = 0.5f, LifetimeRandomness01 = 0.3f, GravityMps2 = -9.8f, DampingMin = 0f, DampingMax = 0f,
            BaseSizeMeters = 1f, ScaleMin = 0.2f, ScaleMax = 0.45f, SizeStart = 0.6f, SizeMidT = 0.4f, SizeMid = 1.3f, SizeEnd = 1.9f, OpacityPeak = 0.35f,
            SpinDegPerSecondMax = 0f, ShadeMin = 1f, ShadeMax = 1f, Bounce = 0f, Friction = 0f, ColorLinear = new(0.92f, 0.96f, 1f), CapacityPerEmitter = 4000 },
        new() { Kind = (byte)ParticleKind.Impact, Shape = 0, Collision = 0, Lit = 1, Fade = 0, LifetimeSeconds = 1.4f, LifetimeRandomness01 = 0f, GravityMps2 = 0.1f, DampingMin = 0.5f, DampingMax = 1f,
            BaseSizeMeters = 1f, ScaleMin = 0.12f, ScaleMax = 0.3f, SizeStart = 0.4f, SizeMidT = 0.35f, SizeMid = 1f, SizeEnd = 2f, OpacityPeak = 0.06f,
            SpinDegPerSecondMax = 0f, ShadeMin = 1f, ShadeMax = 1f, Bounce = 0f, Friction = 0f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 600 },
        new() { Kind = (byte)ParticleKind.Debris, Shape = 2, Collision = 2, Lit = 1, Fade = 2, LifetimeSeconds = 2.5f, LifetimeRandomness01 = 0.3f, GravityMps2 = -9.81f, DampingMin = 0f, DampingMax = 0f,
            BaseSizeMeters = 0.007f, ScaleMin = 1f, ScaleMax = 1f, SizeStart = 1f, SizeMidT = 0.85f, SizeMid = 1f, SizeEnd = 0f, OpacityPeak = 1f,
            SpinDegPerSecondMax = 0f, ShadeMin = 0.75f, ShadeMax = 1.15f, Bounce = 0.12f, Friction = 0.9f, ColorLinear = new(1f, 1f, 1f), CapacityPerEmitter = 1500 },
    ];

    public static ReadOnlySpan<ParticleLookView> All => Rows;

    /// <summary>
    /// Copie la table avec les réglages de l'hôte : <c>CapacityPerEmitter</c> × <paramref name="capacityPercent"/> / 100 (arrondi, au moins 1) ;
    /// sans éclairage, <c>Lit</c> = 0 pour poussière, grain, nappe, motte, gazon, brin et débris. Rend le nombre de lignes écrites.
    /// </summary>
    public static int Fill(Span<ParticleLookView> looks, int capacityPercent, bool lighting)
    {
        int count = Math.Min(looks.Length, Rows.Length);
        for (int i = 0; i < count; i++)
        {
            ParticleLookView row = Rows[i];
            row.CapacityPerEmitter = Math.Max(1, (int)MathF.Round(row.CapacityPerEmitter * capacityPercent / 100f));
            if (!lighting && (ParticleKind)row.Kind is ParticleKind.Dust or ParticleKind.Grain or ParticleKind.Sheet or ParticleKind.Clod or ParticleKind.Turf or ParticleKind.Shred or ParticleKind.Debris)
                row.Lit = 0;
            looks[i] = row;
        }
        return count;
    }
}
