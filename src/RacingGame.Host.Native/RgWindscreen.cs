using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Miroir de <c>rg_windscreen_blade</c> (rg_host.h) : jumeau à plat de <see cref="WindscreenBladeFrame"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgWindscreenBlade
{
    public Vector2 PivotGlassMeters;
    public Vector2 ZeroDirectionGlass;
    public float Sense;
}

[InlineArray(RgWindscreenFrame.MaxBlades)]
internal struct RgWindscreenBlades
{
    private RgWindscreenBlade _first;
}

/// <summary>Miroir de <c>rg_windscreen_frame</c> (rg_host.h) : jumeau à plat de <see cref="WindscreenFrame"/>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct RgWindscreenFrame
{
    public const int MaxBlades = 4;

    public uint StructSize;
    public int BladeCount;
    public float WidthMeters, HeightMeters, InclinationRad;
    public RgWindscreenBlades Blades;

    /// <summary>Pare-brise de l'hôte ; <see cref="ArgumentException"/> si le nombre de balais sort de 0 à 4. Le reste est contrôlé par l'hôte.</summary>
    public readonly WindscreenFrame ToFrame()
    {
        if (BladeCount is < 0 or > MaxBlades) throw new ArgumentException($"blade_count {BladeCount} hors bornes.");
        WindscreenBladeFrame[] blades = new WindscreenBladeFrame[BladeCount];
        for (int i = 0; i < BladeCount; i++) blades[i] = new WindscreenBladeFrame(Blades[i].PivotGlassMeters, Blades[i].ZeroDirectionGlass, Blades[i].Sense);
        return new WindscreenFrame(WidthMeters, HeightMeters, InclinationRad, blades);
    }
}

/// <summary>Miroir de <c>rg_windscreen_water</c> (rg_host.h) : eau du pare-brise de la dernière image.</summary>
[StructLayout(LayoutKind.Sequential)]
internal unsafe struct RgWindscreenWater
{
    public uint StructSize;
    public int Wet;
    public int DropCount;
    public int FilmCellsX, FilmCellsY;
    private int _reserved;
    public WindscreenDropView* Drops;
    public float* FilmMicrometers;
    public float SweptCoverage, UnsweptCoverage, FilmVolumeM3;
    private int _reserved2;
}

/// <summary>Copie native de <see cref="IWindscreenBuffer"/> : mêmes pointeurs tant que le pare-brise n'est pas redécrit.</summary>
internal sealed unsafe class WindscreenWaterBlock : IDisposable
{
    private const int MaxDrops = 4096;
    private WindscreenDropView* _drops = (WindscreenDropView*)NativeMemory.AllocZeroed(MaxDrops, (nuint)sizeof(WindscreenDropView));
    private float* _film;
    private int _filmCells;

    public void Fill(IWindscreenBuffer? source, RgWindscreenWater* output)
    {
        uint size = output->StructSize;
        *output = default;
        output->StructSize = size;
        if (source is null) return;
        int cells = source.FilmCellsX * source.FilmCellsY;
        if (cells != _filmCells)
        {
            NativeMemory.Free(_film);
            _film = (float*)NativeMemory.AllocZeroed((nuint)cells, sizeof(float));
            _filmCells = cells;
        }
        ReadOnlySpan<WindscreenDropView> drops = source.Drops;
        int count = Math.Min(drops.Length, MaxDrops);
        drops[..count].CopyTo(new Span<WindscreenDropView>(_drops, MaxDrops));
        source.FilmMicrometers.CopyTo(new Span<float>(_film, _filmCells));
        output->Wet = source.Wet ? 1 : 0;
        output->DropCount = count;
        output->FilmCellsX = source.FilmCellsX;
        output->FilmCellsY = source.FilmCellsY;
        output->Drops = _drops;
        output->FilmMicrometers = _film;
        output->SweptCoverage = source.SweptCoverage;
        output->UnsweptCoverage = source.UnsweptCoverage;
        output->FilmVolumeM3 = source.FilmVolumeM3;
    }

    public void Dispose()
    {
        NativeMemory.Free(_drops);
        NativeMemory.Free(_film);
        _drops = null;
        _film = null;
        _filmCells = 0;
    }
}
