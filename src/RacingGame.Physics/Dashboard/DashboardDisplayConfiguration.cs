namespace RacingGame.Physics.Dashboard;

/// <summary>Pages of the dashboard layouts. A vehicle lists those it offers, in order, in <c>dashboardDisplay.pages</c>.</summary>
public static class DashboardPage
{
    // Generic layout.
    public const string Race = "race";
    public const string Tyres = "tyres";
    public const string Engine = "engine";
    public const string Timing = "timing";
    public const string Setup = "setup";
    // GT3 layout.
    public const string Race1 = "race1";
    public const string Race2 = "race2";
    public const string Qual = "qual";
    // AMG layout (also uses the Tyres and Timing names).
    public const string Drive = "drive";
    // Lap timer layout.
    public const string Timer = "timer";

    public static IReadOnlyList<string> All { get; } = [Race, Tyres, Engine, Timing, Setup];
}

/// <summary>Screen layouts a vehicle can select with <c>dashboardDisplay.layout</c>. Every layout is made of signals only.</summary>
public static class DashboardLayout
{
    /// <summary>Works for any vehicle: race, tyres, engine, timing and setup pages.</summary>
    public const string Generic = "generic";
    /// <summary>GT3-style display (e.g. the Porsche 911 GT3 R): Race 1, Race 2 and Qual pages with pit limiter, value change and low fuel overlays.</summary>
    public const string Gt3 = "gt3";
    /// <summary>Imitation of the Mercedes-AMG GT3 Evo Bosch display: status strip, large gear, speed, lap time and delta. Pages drive, tyres and timing.</summary>
    public const string Amg = "amg";
    /// <summary>Stand-alone stage timer unit: the live stage time, split to the best run and state.</summary>
    public const string LapTimer = "lapTimer";

    /// <summary>Pages of a layout, in their default order; null for an unknown layout.</summary>
    public static IReadOnlyList<string>? PagesOf(string layout) => layout switch
    {
        LapTimer => [DashboardPage.Timer],
        Generic => DashboardPage.All,
        Gt3 => [DashboardPage.Race1, DashboardPage.Race2, DashboardPage.Qual],
        Amg => [DashboardPage.Drive, DashboardPage.Tyres, DashboardPage.Timing],
        _ => null
    };
}

/// <summary>
/// Data-driven dashboard screen (<c>dashboardDisplay</c> in vehicle.json): the model mesh that receives the picture,
/// the picture size, the UV rectangle of the mesh that maps to the picture, and the pages offered.
/// </summary>
public sealed class DashboardDisplayConfiguration
{
    /// <summary>Path of the screen node in the model; its meshes get the picture.</summary>
    public required string Node { get; init; }
    public int WidthPixels { get; init; } = 1024;
    public int HeightPixels { get; init; } = 512;
    /// <summary>UV of the picture's top-left corner on the mesh.</summary>
    public float[] UvOrigin { get; init; } = [0f, 0f];
    /// <summary>UV extent covered by the picture; negative values flip the axis.</summary>
    public float[] UvSize { get; init; } = [1f, 1f];
    /// <summary>The picture's horizontal axis follows the mesh's V and its vertical axis the mesh's U (a quad whose UVs are turned a quarter turn);
    /// <see cref="UvOrigin"/> and <see cref="UvSize"/> are then given as (V, U).</summary>
    public bool UvTransposed { get; init; }
    /// <summary>Layout drawing the screen; see <see cref="DashboardLayout"/>.</summary>
    public string Layout { get; init; } = DashboardLayout.Generic;
    /// <summary>Pages offered, among those of the layout; all of them, in order, when absent.</summary>
    public List<string>? Pages { get; init; }
    /// <summary>The pages offered, with the layout's own pages when <see cref="Pages"/> is absent.</summary>
    public IReadOnlyList<string> EffectivePages => Pages ?? [.. DashboardLayout.PagesOf(Layout) ?? DashboardPage.All];
    /// <summary>Page shown first; the first page of <see cref="Pages"/> when null.</summary>
    public string? FirstPage { get; init; }

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Node))
            throw Fail("dashboardDisplay.node", "is required");
        if (WidthPixels is < 128 or > 4096 || HeightPixels is < 64 or > 4096)
            throw Fail("dashboardDisplay", "widthPixels and heightPixels must be between 128 and 4096");
        if (UvOrigin is not { Length: 2 } || UvSize is not { Length: 2 } ||
            !UvOrigin.All(float.IsFinite) || !UvSize.All(float.IsFinite) || UvSize.Any(size => MathF.Abs(size) < 1e-4f))
            throw Fail("dashboardDisplay", "uvOrigin and uvSize need two finite values, with a non-zero size");
        IReadOnlyList<string> layoutPages = DashboardLayout.PagesOf(Layout)
            ?? throw Fail("dashboardDisplay.layout", $"unknown layout '{Layout}' (known: {DashboardLayout.Generic}, {DashboardLayout.Gt3}, {DashboardLayout.Amg}, {DashboardLayout.LapTimer})");
        IReadOnlyList<string> pages = EffectivePages;
        if (pages.Count == 0 || pages.Any(page => !layoutPages.Contains(page)) || pages.Distinct().Count() != pages.Count)
            throw Fail("dashboardDisplay.pages", $"must list distinct pages among {string.Join(", ", layoutPages)}");
        if (FirstPage is not null && !pages.Contains(FirstPage))
            throw Fail("dashboardDisplay.firstPage", "must be one of the pages");
    }

    private static InvalidDataException Fail(string where, string message) => new($"{where}: {message}.");
}
