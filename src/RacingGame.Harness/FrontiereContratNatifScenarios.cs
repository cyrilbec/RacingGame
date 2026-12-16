using RacingGame.Physics;
using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

/// <summary>Scénarios « natif : » du complément de contrat du plan 71 (FrameView 13, API 17, repris en API 18) : télémétrie FFB complète, géométrie des pneus, longueur du porte-clés.</summary>
public static unsafe partial class NativeHostScenarios
{
    /// <summary>Comme <see cref="WithNativeHost"/>, avec la vue de l'image que remplit <c>rg_host_tick</c>.</summary>
    private static void WithNativeView(Action<nint, NativeHost, nint, Action<int>> body)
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
        FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(start(handle) == 0, "rg_host_start");
            pace.Attach(HostOf(handle));
            body(handle, HostOf(handle), (nint)view, count =>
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
            NativeMemory.Free(view);
        }
    }

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

    /// <summary>« natif : télémétrie FFB complète » : tous les champs de <c>rg_ffb_sample</c> (56 octets) contre <c>HostFfbPoint</c>, âges cohérents avec les horodatages.</summary>
    public static void VerifyFfbTelemetryComplete()
    {
        var copy = (delegate* unmanaged[Cdecl]<nint, RgFfbSample*, int, int*, int>)&Exports.CopyFfbTelemetry;
        Require(sizeof(RgFfbSample) == 56, $"sizeof(RgFfbSample) = {sizeof(RgFfbSample)} (attendu 56)");
        Require(Marshal.OffsetOf<RgFfbSample>(nameof(RgFfbSample.MeasuredTorqueNm)) == 24
            && Marshal.OffsetOf<RgFfbSample>(nameof(RgFfbSample.AgeSeconds)) == 28
            && Marshal.OffsetOf<RgFfbSample>(nameof(RgFfbSample.Attempt)) == 32
            && Marshal.OffsetOf<RgFfbSample>(nameof(RgFfbSample.MissedSamples)) == 40
            && Marshal.OffsetOf<RgFfbSample>(nameof(RgFfbSample.Saturated)) == 48
            && Marshal.OffsetOf<RgFfbSample>(nameof(RgFfbSample.Status)) == 49, "décalages de RgFfbSample");
        WithNativeHost((handle, host, frames) =>
        {
            ((GameHost)host.Host).OnSideAction(RacingGame.Controls.ControlActionKind.Telemetry);
            frames(40);
            HeadlessEnvironment.Until(() => { frames(1); return host.Host.Buffers.FfbTelemetryCount > 1; }, "au moins deux points de télémétrie FFB");
            RgFfbSample* samples = stackalloc RgFfbSample[8];
            int count = -1;
            Require(copy(handle, samples, 8, &count) == 0, $"rg_host_copy_ffb_telemetry : {LastError()}");
            ReadOnlySpan<HostFfbPoint> points = host.Host.Buffers.FfbTelemetry;
            Require(count >= 2 && count <= points.Length, $"nombre copié {count}");
            for (int i = 0; i < count; i++)
            {
                HostFfbPoint p = points[i];
                RgFfbSample s = samples[i];
                Require(Bits(s.SentNormalized) == Bits(p.SentNormalized) && Bits(s.LateralNm) == Bits(p.LateralNm)
                    && Bits(s.VerticalNm) == Bits(p.VerticalNm) && Bits(s.LongitudinalNm) == Bits(p.LongitudinalNm)
                    && Bits(s.RawTorqueNm) == Bits(p.RawTorqueNm) && Bits(s.ProcessedTorqueNm) == Bits(p.ProcessedTorqueNm),
                    $"échantillon {i} : six premiers champs différents du point publié");
                Require(Bits(s.MeasuredTorqueNm) == Bits(p.MeasuredTorqueNm), $"échantillon {i} : couple mesuré {s.MeasuredTorqueNm} (attendu {p.MeasuredTorqueNm})");
                Require(s.Attempt == p.Attempt, $"échantillon {i} : essai {s.Attempt} (attendu {p.Attempt})");
                Require(s.MissedSamples == p.MissedSamples, $"échantillon {i} : échantillons manqués {s.MissedSamples} (attendu {p.MissedSamples})");
                Require(s.Saturated == (p.Saturated ? 1 : 0), $"échantillon {i} : saturation {s.Saturated} (attendu {p.Saturated})");
                Require(s.Status == p.Status, $"échantillon {i} : statut {s.Status} (attendu {p.Status})");
                for (int r = 0; r < 6; r++) Require(s.Reserved[r] == 0, $"échantillon {i} : octet réservé {r} non nul");
            }
            // L'horodatage de l'appel est pris une fois : age_i - age_0 = (Timestamp_0 - Timestamp_i) / fréquence, à l'arrondi flottant près.
            for (int i = 1; i < count; i++)
            {
                double expected = (points[0].Timestamp - points[i].Timestamp) / (double)Stopwatch.Frequency;
                double actual = samples[i].AgeSeconds - (double)samples[0].AgeSeconds;
                double ulp = 2 * MathF.BitIncrement(MathF.Max(MathF.Abs(samples[i].AgeSeconds), MathF.Abs(samples[0].AgeSeconds))) - 2 * MathF.Max(MathF.Abs(samples[i].AgeSeconds), MathF.Abs(samples[0].AgeSeconds));
                Require(Math.Abs(actual - expected) <= ulp, $"échantillon {i} : écart d'âge {actual} s (attendu {expected} s, ulp {ulp})");
            }
            Require(samples[count - 1].AgeSeconds >= 0f, "l'âge du plus récent échantillon est positif ou nul");
            Console.WriteLine($"    télémétrie FFB complète : {count} échantillons de 56 octets, champs au bit près, âges cohérents avec les horodatages");
        });
    }

    /// <summary>« natif : géométrie des pneus » : <c>enabled</c> à 0 sans appel puis à 1 après <c>rg_host_set_tire_points</c>, rayon de jante publié, arguments invalides refusés, pneu non mesurable remis à 0.</summary>
    public static void VerifyTireGeometry()
    {
        var set = (delegate* unmanaged[Cdecl]<nint, int, Vector3*, int, TireGeometryView*, int>)&Exports.SetTirePoints;
        WithNativeView((handle, host, viewPointer, frames) =>
        {
            FrameView* view = (FrameView*)viewPointer;
            int Send(int wheel, Vector3[] points, out TireGeometryView geometry)
            {
                TireGeometryView output = default;
                int code;
                fixed (Vector3* data = points) code = set(handle, wheel, data, points.Length, &output);
                geometry = output;
                return code;
            }
            Vector3[] tire = FrontiereClientScenarios.TirePoints(.3475f, .22f, .15f);
            frames(10);
            for (int i = 0; i < 4; i++) Require(view->Tyres.Shapes[i].Enabled == 0, $"roue {i} : enabled sans appel (attendu 0)");
            Require(Send(-1, tire, out _) < 0 && Send(4, tire, out _) < 0, "roue hors de 0 à 3 : erreur attendue");
            TireGeometryView ignored = default;
            Require(set(handle, 0, null, 16, &ignored) < 0 && set(handle, 0, null, -1, &ignored) < 0, "points nuls ou compte négatif : erreur attendue");
            Require(Send(0, tire[..8], out TireGeometryView few) == 0 && few.Measured == 0, "moins de 16 points : non mesuré attendu");
            frames(2);
            Require(view->Tyres.Shapes[0].Enabled == 0, "pneu non mesurable : la roue 0 reste à enabled 0");
            float[] rims = [.22f, .221f, .222f, .223f];
            for (int i = 0; i < 4; i++)
            {
                Require(Send(i, FrontiereClientScenarios.TirePoints(.3475f, rims[i], .15f), out TireGeometryView measured) == 0, $"rg_host_set_tire_points roue {i} : {LastError()}");
                Require(measured.Measured == 1 && Bits(measured.RimRadiusMeters) == Bits(rims[i]) && Bits(measured.HalfWidthMeters) == Bits(.15f), $"roue {i} : mesure rendue");
            }
            frames(10);
            for (int i = 0; i < 4; i++)
            {
                Require(view->Tyres.Shapes[i].Enabled == 1, $"roue {i} : enabled après l'appel (attendu 1)");
                Require(Bits(view->Tyres.Shapes[i].RimRadiusMeters) == Bits(rims[i]), $"roue {i} : rim_radius_meters {view->Tyres.Shapes[i].RimRadiusMeters} (attendu {rims[i]})");
                Require(Bits(view->Tyres.Shapes[i].OuterRadiusMeters) == Bits(.3475f), $"roue {i} : rayon extérieur {view->Tyres.Shapes[i].OuterRadiusMeters}");
            }
            Require(Send(0, [], out TireGeometryView none) == 0 && none.Measured == 0, "aucun point : non mesuré attendu");
            frames(2);
            Require(view->Tyres.Shapes[0].Enabled == 0 && view->Tyres.Shapes[1].Enabled == 1, "aucun point : seule la roue 0 revient au repos");
            Console.WriteLine("    géométrie des pneus : enabled 0 puis 1, rayons de jante publiés par roue, arguments invalides refusés");
        });
    }

    /// <summary>« natif : longueur du porte-clés » : <c>keychain.length_meters</c> égale <c>SessionInfo.Keychain.LengthMeters</c>, nulle sans peluche.</summary>
    public static void VerifyKeychainLength()
    {
        WithNativeView((handle, host, viewPointer, frames) =>
        {
            FrameView* view = (FrameView*)viewPointer;
            frames(30);
            KeychainInfo? keychain = host.Host.Info.Vehicle.Visual.Keychain;
            float expected = keychain?.LengthMeters ?? 0f;
            Require(keychain is null || expected > 0f, $"longueur de session {expected} (attendu > 0)");
            Require(Bits(view->Keychain.LengthMeters) == Bits(expected), $"keychain.length_meters {view->Keychain.LengthMeters} (attendu {expected})");
            Console.WriteLine($"    longueur du porte-clés : {view->Keychain.LengthMeters} m, égale à SessionInfo.Keychain");
        });
    }
}
