using System.Numerics;
using RacingGame.Frontend.Weather;
using RacingGame.Host;
using RacingGame.Physics.Track;
using RacingGame.Physics.Weather;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Équivalence de la météo (plan 22, prompt 10) : sur trois chronologies (sèche, pluie montante, pluie décroissante) et 20 s simulées,
/// <see cref="WeatherView"/> égale la sortie lissée de <see cref="WeatherLookModel"/> (mêmes pas), le débit de <see cref="RainIntensity"/>,
/// la tendance et l'état de piste de <see cref="RainHudStatus"/> à la position de la voiture (en piste et hors piste).
/// </summary>
internal static class FrontiereMeteoScenarios
{
    private const int Frames = 1200;                  // 20 s à 60 Hz
    private const double Step = 1d / 60d;
    // Valeurs relevées sur le code d'avant migration (RainIntensity, lissage de 2 s) puis figées.
    private const float RainRateAt50Percent = 20.15f;
    private const double SmoothingSecondsReference = 2.0;
    private const float WetnessReference = 0.00015f;

    private static readonly WeatherBaseCommand Dry = new(1.2f, 0.8f, 1.1f, 0.22f, new Vector4(0.4f, 0.5f, 0.6f, 1f), new Vector4(0.55f, 0.66f, 0.8f, 1f));

    public static void Verify()
    {
        Require(WeatherLookModel.SmoothingSeconds == SmoothingSecondsReference, "lissage de la météo modifié");
        Require(MathF.Abs(RainIntensity.ToMillimetersPerHour(50f) - RainRateAt50Percent) < 1e-4f, "débit de pluie à 50 %");
        RequireTwin<RainTrend, HostRainTrend>();
        RequireTwin<TrackWaterLevel, HostWaterLevel>();

        RoadAlignment road = new([new RoadFrame(0, Vector3.Zero, Vector2.UnitX, 0, 0), new RoadFrame(200f, new(200f, 0, 0), Vector2.UnitX, 0, 0)], []);
        RoadGridLayout layout = TrackDrainageMap.CreateLayout(road.Length, 12f);
        byte[] r8 = new byte[layout.StationCells * layout.LateralCells];
        for (int i = 0; i < r8.Length; i++) r8[i] = (byte)(i * 7 % 256);

        WeatherTimeline[] timelines =
        [
            WeatherTimeline.Dry,
            new([new WeatherKey(0, 0, 0.2f, 15f), new WeatherKey(10, 80, 0.9f, 12f)], 1),
            new([new WeatherKey(0, 90, 1f, 12f), new WeatherKey(300, 0, 0.3f, 16f)], 30),
        ];
        string?[] compounds = [null, "Pluie", "Compose de pneu tres long qui depasse trente et un octets"];
        int inTrack = 0, offTrack = 0;
        int[] trends = new int[3];
        for (int t = 0; t < timelines.Length; t++)
        {
            WeatherTimeline timeline = timelines[t];
            bool hasWater = t != 0;
            WeatherPublisher publisher = new();
            publisher.SetBase(in Dry);
            WeatherLookBase reference = new(Dry.SunEnergy, Dry.AmbientEnergy, Dry.BackgroundEnergy, Dry.SkyAffect, Dry.AmbientColor, Dry.FogColor);
            WeatherInputs expected = default;
            WeatherView view = default;
            for (int frame = 0; frame < Frames; frame++)
            {
                double time = frame * Step;
                WeatherSample sample = timeline.Evaluate(time);
                WaterSnapshot? snapshot = hasWater ? new WaterSnapshot(frame, layout, r8, sample.Intensity, sample.CloudCover01, 0.0004f * (frame % 5)) : null;
                publisher.Update(hasWater, snapshot, Step);
                if (hasWater)
                    expected = WeatherLookModel.Smooth(expected, WeatherLookModel.Target(true, sample.CloudCover01, sample.Intensity, snapshot!.OffRoadDepthMeters), Step);
                Vector2 position = new(10f + frame * 0.15f, (frame % 9 - 4) * 4f);
                string? compound = compounds[frame % compounds.Length];
                publisher.Fill(ref view, timeline, hasWater, snapshot, hasWater ? road : null, WetnessReference, position, time, compound);

                Require(Bits(view.Rain01) == Bits(expected.Rain), $"chronologie {t}, image {frame} : pluie {view.Rain01:R} au lieu de {expected.Rain:R}");
                WeatherLookState look = WeatherLookModel.Compute(in reference, expected);
                Require(Bits(view.Look.SunEnergy) == Bits(look.SunEnergy) && Bits(view.Look.AmbientEnergy) == Bits(look.AmbientEnergy)
                    && Bits(view.Look.BackgroundEnergy) == Bits(look.BackgroundEnergy) && Bits(view.Look.FogSkyAffect) == Bits(look.FogSkyAffect)
                    && Bits(view.Look.FogDensity) == Bits(look.FogDensity) && Bits(view.Look.AdjustmentSaturation) == Bits(look.AdjustmentSaturation)
                    && Bits(view.Look.OffRoadWetness) == Bits(look.OffRoadWetness) && (view.Look.AdjustmentEnabled != 0) == look.AdjustmentEnabled
                    && view.Look.AmbientColor == look.AmbientColor && view.Look.FogColor == look.FogColor, $"chronologie {t}, image {frame} : aspect");
                Require(Bits(view.RainRateMmPerHour) == Bits(RainIntensity.ToMillimetersPerHour(expected.Rain * 100f)), $"chronologie {t}, image {frame} : débit");
                Require(Bits(view.HudIntensityPercent) == Bits(sample.Intensity), $"chronologie {t}, image {frame} : intensité du HUD");
                RainTrend trend = RainHudStatus.Trend(timeline, time);
                Require(view.HudTrend == (int)trend, $"chronologie {t}, image {frame} : tendance {view.HudTrend} au lieu de {(int)trend}");
                trends[(int)trend]++;
                TrackWaterLevel level = TrackWaterLevel.Dry;
                if (hasWater)
                {
                    RoadProjection projection = road.Project(position);
                    if (layout.TryLocate(projection.Station, projection.Offset, out int s, out int l, out _, out _))
                    {
                        level = RainHudStatus.Classify(RainHudStatus.DepthFromR8(r8[s * layout.LateralCells + l]), WetnessReference);
                        inTrack++;
                    }
                    else
                    {
                        level = RainHudStatus.Classify(snapshot!.OffRoadDepthMeters, WetnessReference);
                        offTrack++;
                    }
                }
                Require(view.HudWaterLevel == (int)level, $"chronologie {t}, image {frame} : état de piste {view.HudWaterLevel} au lieu de {(int)level}");
                Require((view.HudVisible != 0) == !(timeline.IsDry && !hasWater), $"chronologie {t}, image {frame} : visibilité du HUD");
                string text = view.TireCompound.Text();
                string expectedText = compound is null ? "" : compound.Length > 31 ? compound[..31] : compound;
                Require(text == expectedText, $"chronologie {t}, image {frame} : composé « {text} » au lieu de « {expectedText} »");
            }
        }
        Require(inTrack > 0 && offTrack > 0, $"cas en piste ({inTrack}) et hors piste ({offTrack}) tous deux requis");
        Require(trends[(int)RainTrend.Rising] > 0 && trends[(int)RainTrend.Falling] > 0 && trends[(int)RainTrend.Steady] > 0, "les trois tendances doivent apparaître");

        WeatherPublisher forced = new();
        forced.SetBase(in Dry);
        WeatherView forcedView = default;
        forced.SetRainOverride(0.5f);
        forced.Fill(ref forcedView, WeatherTimeline.Dry, false, null, null, WetnessReference, default, 0d, null);
        Require(forcedView.Rain01 == 0.5f && MathF.Abs(forcedView.RainRateMmPerHour - RainRateAt50Percent) < 1e-4f, "pluie imposée");
        forced.SetRainOverride(-1f);
        forced.Fill(ref forcedView, WeatherTimeline.Dry, false, null, null, WetnessReference, default, 0d, null);
        Require(forcedView.Rain01 == 0f && forcedView.RainRateMmPerHour == 0f, "pluie imposée levée");

        WeatherPublisher bench = new();
        bench.SetBase(in Dry);
        WeatherView benchView = default;
        WeatherSample bs = timelines[1].Evaluate(5d);
        WaterSnapshot benchSnapshot = new(1, layout, r8, bs.Intensity, bs.CloudCover01, 0.0003f);
        bench.Update(true, benchSnapshot, Step);
        bench.Fill(ref benchView, timelines[1], true, benchSnapshot, road, WetnessReference, new Vector2(50f, 1f), 5d, "Pluie");
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 500; i++)
        {
            bench.Update(true, benchSnapshot, Step);
            bench.Fill(ref benchView, timelines[1], true, benchSnapshot, road, WetnessReference, new Vector2(50f, 1f), 5d, "Pluie");
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Require(allocated == 0, $"{allocated} octets alloués par la publication de la météo");
        Console.WriteLine($"  météo : 3 chronologies x {Frames} images, {inTrack} cas en piste, {offTrack} hors piste, égaux au bit près, 0 octet");
    }

    /// <summary>Météo publiée (prompt 09) : nuages et température interpolés à t = 50 s ; 0,2 et 20 sans chronologie.</summary>
    public static void VerifyPublished()
    {
        WeatherTimeline timeline = new([new WeatherKey(0, 0, 0.1f, 15f), new WeatherKey(100, 0, 0.9f, 25f)]);
        WeatherPublisher publisher = new();
        publisher.SetBase(in Dry);
        WeatherView view = default;
        publisher.Fill(ref view, timeline, false, null, null, WetnessReference, default, 50d, null);
        Require(MathF.Abs(view.CloudCover01 - 0.5f) <= 0.01f, $"nuages publiés {view.CloudCover01:R} au lieu de 0,5 ± 0,01");
        Require(MathF.Abs(view.AirTemperatureC - 20f) <= 0.05f, $"température publiée {view.AirTemperatureC:R} au lieu de 20 ± 0,05 °C");
        publisher.Fill(ref view, null, false, null, null, WetnessReference, default, 50d, null);
        Require(view.CloudCover01 == 0.2f && view.AirTemperatureC == 20f, $"sans chronologie : nuages {view.CloudCover01:R}, température {view.AirTemperatureC:R}");
        Console.WriteLine($"  météo publiée : nuages {view.CloudCover01:0.00} et température {view.AirTemperatureC:0.0} °C sans chronologie, interpolation à t = 50 s vérifiée");
    }

    private static void RequireTwin<TSource, TTwin>() where TSource : struct, Enum where TTwin : struct, Enum
    {
        string[] source = Enum.GetNames<TSource>(), twin = Enum.GetNames<TTwin>();
        Require(source.Length == twin.Length, $"{typeof(TTwin).Name} : nombre de valeurs");
        foreach (string name in source)
            Require(Enum.TryParse(name, out TTwin value) && Convert.ToInt32(value) == Convert.ToInt32(Enum.Parse<TSource>(name)), $"{typeof(TTwin).Name}.{name}");
    }

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
