using System.Runtime.InteropServices;
using RacingGame.Host;

namespace RacingGame.Host.Native;

/// <summary>Fixtures de vérification : pixels copiés en mémoire native, gardés jusqu'à la fixture suivante ou à la destruction.</summary>
internal sealed unsafe partial class NativeHost
{
    private nint _fixturePixels;

    public bool PaintRubberFixture(RubberByLateralOffset profile, RgRubberFixture* output)
    {
        if (Host.PaintRubberFixture(profile) is not { } fixture) return false;
        output->StationCells = fixture.StationCells;
        output->LateralCells = fixture.LateralCells;
        output->HalfWidthMeters = fixture.HalfWidthMeters;
        output->Width = fixture.Width;
        output->Height = fixture.Height;
        output->Version = fixture.Version;
        output->HasDebris = fixture.HasDebris ? 1 : 0;
        output->PixelBytes = fixture.Pixels.Length;
        output->Pixels = KeepPixels(fixture.Pixels);
        return true;
    }

    public bool PublishWaterFixture(RgWaterFixture* output)
    {
        if (Host.PublishWaterFixture() is not { } fixture) return false;
        output->CloudCover01 = fixture.CloudCover01;
        output->Intensity = fixture.Intensity;
        output->OffRoadDepthMeters = fixture.OffRoadDepthMeters;
        output->Width = fixture.Width;
        output->Height = fixture.Height;
        output->Version = fixture.Version;
        output->DeepestStationMeters = fixture.DeepestStationMeters;
        output->DeepestOffsetMeters = fixture.DeepestOffsetMeters;
        output->DeepestR8 = fixture.DeepestR8;
        output->PixelBytes = fixture.Pixels.Length;
        output->Pixels = KeepPixels(fixture.Pixels);
        output->Look = fixture.Look;
        return true;
    }

    private byte* KeepPixels(byte[] pixels)
    {
        FreeFixturePixels();
        _fixturePixels = Marshal.AllocHGlobal(Math.Max(pixels.Length, 1));
        Marshal.Copy(pixels, 0, _fixturePixels, pixels.Length);
        return (byte*)_fixturePixels;
    }

    private void FreeFixturePixels()
    {
        Marshal.FreeHGlobal(_fixturePixels);
        _fixturePixels = 0;
    }
}
