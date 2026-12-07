using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Physics.Headless;

/// <summary>Scénarios « natif : » du plan 71 : télémétrie FFB et champs au sol par les exports (API 16).</summary>
internal static unsafe partial class NativeHostScenarios
{
    private const double PariteFrame = 1d / 60d;

    /// <summary>Joue 60 images d'un hôte natif ; <paramref name="before"/> s'exécute après le démarrage.</summary>
    private static void WithNativeHost(Action<nint, NativeHost, Action<int>> body)
    {
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        RgHostOptions o = Make(s, clientRoot, scope.Sub("user"), VehicleId, StageId);
        using NativePace pace = new();
        int code;
        nint handle;
        using (pace.Inject()) code = CreateHost(&o, out handle);
        FrameView* view = (FrameView*)System.Runtime.InteropServices.NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(start(handle) == 0, "rg_host_start");
            pace.Attach(HostOf(handle));
            body(handle, HostOf(handle), count =>
            {
                for (int i = 0; i < count; i++)
                {
                    Require(tick(handle, PariteFrame, view) == 0, "rg_host_tick");
                    pace.Advance(PariteFrame);
                }
            });
        }
        finally
        {
            DestroyHost(handle);
            System.Runtime.InteropServices.NativeMemory.Free(view);
        }
    }

    /// <summary>« natif : télémétrie FFB » : <c>rg_host_copy_ffb_telemetry</c> copie les points de <c>HostBuffers.FfbTelemetry</c>, champ par champ, bornés par la capacité.</summary>
    public static void VerifyFfbTelemetry()
    {
        var copy = (delegate* unmanaged[Cdecl]<nint, RgFfbSample*, int, int*, int>)&Exports.CopyFfbTelemetry;
        WithNativeHost((handle, host, frames) =>
        {
            host.Host.Commands.SetTelemetryVisible(true);
            frames(40);
            HeadlessEnvironment.Until(() => { frames(1); return host.Host.Buffers.FfbTelemetryCount > 0; }, "points de télémétrie FFB publiés");
            int available = host.Host.Buffers.FfbTelemetryCount;
            RgFfbSample* samples = stackalloc RgFfbSample[8];
            int count = -1;
            Require(copy(handle, samples, 8, &count) == 0, $"rg_host_copy_ffb_telemetry : {LastError()}");
            int expectedCount = Math.Min(8, available);
            Require(count == expectedCount, $"nombre copié {count} (attendu {expectedCount} = min(8, {available}))");
            ReadOnlySpan<HostFfbPoint> points = host.Host.Buffers.FfbTelemetry;
            for (int i = 0; i < count; i++)
            {
                HostFfbPoint p = points[i];
                RgFfbSample e = new()
                {
                    SentNormalized = p.SentNormalized, LateralNm = p.LateralNm, VerticalNm = p.VerticalNm,
                    LongitudinalNm = p.LongitudinalNm, RawTorqueNm = p.RawTorqueNm, ProcessedTorqueNm = p.ProcessedTorqueNm,
                };
                Require(BitConverter.SingleToInt32Bits(samples[i].SentNormalized) == BitConverter.SingleToInt32Bits(e.SentNormalized)
                    && BitConverter.SingleToInt32Bits(samples[i].LateralNm) == BitConverter.SingleToInt32Bits(e.LateralNm)
                    && BitConverter.SingleToInt32Bits(samples[i].VerticalNm) == BitConverter.SingleToInt32Bits(e.VerticalNm)
                    && BitConverter.SingleToInt32Bits(samples[i].LongitudinalNm) == BitConverter.SingleToInt32Bits(e.LongitudinalNm)
                    && BitConverter.SingleToInt32Bits(samples[i].RawTorqueNm) == BitConverter.SingleToInt32Bits(e.RawTorqueNm)
                    && BitConverter.SingleToInt32Bits(samples[i].ProcessedTorqueNm) == BitConverter.SingleToInt32Bits(e.ProcessedTorqueNm),
                    $"échantillon {i} différent du point publié");
            }
            Require(copy(handle, null, 0, &count) == 0 && count == 0, "capacité 0 : aucun point copié");
            Require(copy(handle, samples, 8, null) < 0, "compteur nul : erreur attendue");
            Console.WriteLine($"    télémétrie FFB : {count} échantillons copiés sur {available} disponibles, champs identiques au bit près");
        });
    }

    /// <summary>« natif : champs au sol » : les kinds 2 (herbe écrasée) et 3 (ornières) de <c>rg_host_copy_road_texture</c> rendent la taille et les octets de <c>HostBuffers</c>.</summary>
    public static void VerifyGroundFields()
    {
        var copy = (delegate* unmanaged[Cdecl]<nint, int, byte*, int, int>)&Exports.CopyRoadTexture;
        WithNativeHost((handle, host, frames) =>
        {
            frames(120);
            (int Kind, string Name, byte[] Expected)[] cases =
            [
                (2, "herbe écrasée", host.Host.Buffers.GrassDamage.ToArray()),
                (3, "ornières", host.Host.Buffers.SoilRuts.ToArray()),
            ];
            foreach ((int kind, string name, byte[] expected) in cases)
            {
                int size = copy(handle, kind, null, 0);
                Require(size == expected.Length, $"{name} : taille {size} (attendu {expected.Length})");
                byte[] actual = new byte[size];
                fixed (byte* destination = actual) Require(copy(handle, kind, destination, size) == size, $"{name} : copie incomplète");
                Require(actual.AsSpan().SequenceEqual(expected), $"{name} : octets différents de HostBuffers");
            }
            Require(copy(handle, 7, null, 0) < 0, "kind 7 : erreur attendue");
            Console.WriteLine($"    champs au sol : herbe {cases[0].Expected.Length} octets, ornières {cases[1].Expected.Length} octets, identiques à HostBuffers");
        });
    }
}
