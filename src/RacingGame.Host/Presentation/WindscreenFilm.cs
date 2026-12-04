namespace RacingGame.Host.Presentation;

/// <summary>Eulerian water film on the glass: grid and fields; the film step is in WindscreenDrops.Film.cs.</summary>
public sealed class WindscreenFilm
{
    private readonly float _width, _height;
    private readonly float[] _thickness, _next, _velocityX, _velocityY, _flowX, _flowY;

    internal WindscreenFilm(WindscreenGlass glass, WindscreenDropSpecs specs)
    {
        CellsX = Math.Max(1, specs.FilmCellsX);
        CellsY = Math.Max(1, specs.FilmCellsY);
        _width = glass.WidthMeters;
        _height = glass.HeightMeters;
        CellArea = _width / CellsX * (_height / CellsY);
        _thickness = new float[CellsX * CellsY];
        _next = new float[CellsX * CellsY];
        _velocityX = new float[CellsX * CellsY];
        _velocityY = new float[CellsX * CellsY];
        _flowX = new float[CellsX * CellsY];
        _flowY = new float[CellsX * CellsY];
    }

    /// <summary>Airflow factors (m_x, m_y) at the cell centres, filled once at construction.</summary>
    internal float[] FlowX => _flowX;
    internal float[] FlowY => _flowY;

    /// <summary>Thickness state, modified by the film step of <c>WindscreenDrops</c>.</summary>
    internal float[] Cells => _thickness;
    /// <summary>Work array of the advection (state at the start of the sub-step is kept in <see cref="Cells"/>).</summary>
    internal float[] Next => _next;
    /// <summary>Cell velocities (m/s, glass frame) of the advection.</summary>
    internal float[] VelocityX => _velocityX;
    internal float[] VelocityY => _velocityY;

    public int CellsX { get; }
    public int CellsY { get; }
    public float CellArea { get; }
    /// <summary>Thickness (m), row j = increasing y, index j·CellsX + i.</summary>
    public ReadOnlySpan<float> Thickness => _thickness;

    public double Volume()
    {
        double sum = 0;
        foreach (float h in _thickness) sum += h;
        return sum * CellArea;
    }

    internal void Clear() => Array.Clear(_thickness);
    internal void Fill(float h) => Array.Fill(_thickness, h);
    internal void Set(int i, int j, float h) => _thickness[j * CellsX + i] = h;
    internal int CellX(float x) => Math.Clamp((int)(x / _width * CellsX), 0, CellsX - 1);
    internal int CellY(float y) => Math.Clamp((int)(y / _height * CellsY), 0, CellsY - 1);
    internal float ThicknessAt(float x, float y) => _thickness[CellY(y) * CellsX + CellX(x)];
    internal void AddVolume(float x, float y, float volume) => _thickness[CellY(y) * CellsX + CellX(x)] += volume / CellArea;
}
