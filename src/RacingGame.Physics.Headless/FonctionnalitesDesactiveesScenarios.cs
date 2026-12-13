using System.Runtime.InteropServices;
using RacingGame.Audio;
using RacingGame.Controls;
using RacingGame.Frontend.Content;
using RacingGame.Host;
using RacingGame.Host.Features;
using RacingGame.Physics.Contracts;
using RacingGame.Session;

namespace RacingGame.Physics.Headless;

/// <summary>
/// « fonctionnalités : désactivées » (plan 118) : session du client factice avec tout ce qui s'éteint éteint (adversaires, eau, saisons,
/// billes et débris, oiseaux, audio, traces de pneus, dégâts). Aucun module correspondant n'est composé, <c>Tick</c> n'alloue rien, les blocs
/// éteints valent <c>default</c>, et le solveur est identique à celui d'une session aux mêmes options physiques mais aux modules de
/// présentation allumés : éteindre la présentation ne change pas la physique.
/// </summary>
internal static class FonctionnalitesDesactiveesScenarios
{
    private const int Frames = 300;

    /// <summary>Modules que cette session éteint, avec le champ de premier niveau qu'ils laissent à <c>default</c>.</summary>
    private static readonly string[] OffModules = ["opponents", "spray", "seasons", "scatter", "birds"];

    private static readonly string[] SolverFields = [nameof(FrameView.Body), nameof(FrameView.Wheels), nameof(FrameView.Dynamics), nameof(FrameView.Powertrain)];

    private sealed record Played(string[] Modules, ulong[][] Solver, long TickBytes, bool BlocksDefault, string? Failure, uint SkidPoints, bool Audio, bool Verge);

    public static void Verify()
    {
        Played off = Play(presentation: false);
        Played on = Play(presentation: true);

        foreach (string module in OffModules)
            if (off.Modules.Contains(module)) throw new InvalidOperationException($"module {module} composé alors que sa fonctionnalité est éteinte");
        if (off.Audio) throw new InvalidOperationException("runtime audio composé avec HostAudio.None");
        if (off.Failure is not null) throw new InvalidOperationException($"blocs éteints : {off.Failure}");
        if (off.TickBytes != 0) throw new InvalidOperationException($"Tick alloue {off.TickBytes} octets sur {Frames} images, attendu 0");
        if (off.SkidPoints != 0) throw new InvalidOperationException($"SkidPointCount {off.SkidPoints} avec les traces de pneus éteintes");
        foreach (string module in new[] { "seasons", "scatter", "birds" })
            if (!on.Modules.Contains(module)) throw new InvalidOperationException($"module {module} absent de la session aux modules de présentation allumés");
        if (!on.Audio) throw new InvalidOperationException("runtime audio absent de la session aux modules de présentation allumés");

        for (int frame = 0; frame < Frames; frame++)
            for (int f = 0; f < SolverFields.Length; f++)
                if (off.Solver[frame][f] != on.Solver[frame][f])
                    throw new InvalidOperationException($"solveur : image {frame}, champ {SolverFields[f]} différent selon que les modules de présentation sont éteints ou allumés");
        Console.WriteLine($"  fonctionnalités désactivées : {off.Modules.Length} modules composés (contre {on.Modules.Length}), 0 octet par Tick, solveur identique sur {Frames} images");
    }

    private static Played Play(bool presentation)
    {
        string clientRoot = GameHostScenarios.FindClientRoot();
        string userData = Path.Combine(Path.GetTempPath(), HeadlessEnvironment.UniqueName("rg-eteint-"));
        Directory.CreateDirectory(userData);
        try
        {
            if (!presentation)
            {
                // Saisons et billes et débris : effets de rendu coupés dans le dossier utilisateur.
                RenderSettingsFile file = new() { DisabledEffects = (1 << (int)HostRenderEffect.MotionBlur) | (1 << (int)HostRenderEffect.Seasons) | (1 << (int)HostRenderEffect.Scatter) };
                if (!file.Save(userData)) throw new InvalidOperationException("réglages de rendu non écrits");
            }
            DriverInputs[] commands = new DriverInputs[Frames * 20];
            for (int i = 0; i < commands.Length; i++)
            {
                double seconds = i / 1000d;
                commands[i] = new DriverInputs { RequestedGear = 1 + (seconds > 3 ? 1 : 0), Throttle = .6f, SteeringWheelAngleRad = seconds < 1 ? 0f : .3f * MathF.Sin((float)seconds) };
            }
            SteppedHost pace = new();
            HostOptions options = FrontiereClientScenarios.PhysicalOptions(clientRoot, userData, pace, new ScriptedDriver(commands)) with
            {
                Birds = presentation ? HostBirdDensity.Normal : HostBirdDensity.None,
                SkidMarks = presentation,
                AudioBackendFactory = presentation ? () => new NullAudioBackend() : null,
            };
            using GameHost host = GameHost.Create(options);
            host.Compose();
            host.Controls.SetDamageMode(HostDamageMode.Off);
            ProbeClient client = new(host.Info);
            using SteppedHost running = pace.Start(host);
            List<HoteReferenceScenarios.Field> fields = HoteReferenceScenarios.FieldsOf();
            int[] solverIndex = [.. SolverFields.Select(n => fields.FindIndex(f => f.Name == n))];
            List<ulong[]> solver = [];
            HashSet<string> zeroFields = [];
            string? failure = null;
            long tickBytes = 0;
            uint skid = 0;
            FrameView view = default;
            for (int i = 0; i < Frames; i++)
            {
                host.UpdateControls(FrontiereClientScenarios.FrameSeconds);
                long a0 = GC.GetAllocatedBytesForCurrentThread();
                host.Tick(FrontiereClientScenarios.FrameSeconds, ref view);
                long a1 = GC.GetAllocatedBytesForCurrentThread();
                if (i >= 30) tickBytes += a1 - a0;
                client.Apply(in view, host.Buffers, host.Events);
                ulong[] hashes = HoteReferenceScenarios.Fingerprint(fields, in view);
                solver.Add([.. solverIndex.Select(k => hashes[k])]);
                skid = Math.Max(skid, view.Ground.SkidPointCount);
                if (!presentation && failure is null) failure = CheckOffBlocks(fields, in view);
                pace.Advance(FrontiereClientScenarios.FrameSeconds);
            }
            return new Played([.. host.Features.Select(f => f.Name)], [.. solver], tickBytes, failure is null, failure, skid, host.HasAudioRuntime, false);
        }
        finally
        {
            try { Directory.Delete(userData, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    /// <summary>Blocs des modules éteints : octets à zéro (<c>default</c>).</summary>
    private static string? CheckOffBlocks(List<HoteReferenceScenarios.Field> fields, in FrameView view)
    {
        ReadOnlySpan<byte> bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(in view, 1));
        foreach (string name in new[]
        {
            nameof(FrameView.Opponents), nameof(FrameView.OpponentCount), nameof(FrameView.OpponentExtras), nameof(FrameView.SprayCars),
            nameof(FrameView.SprayPuffs), nameof(FrameView.SprayPuffCount), nameof(FrameView.WindscreenSprayKgPerM2PerS),
            nameof(FrameView.Season), nameof(FrameView.Scatter), nameof(FrameView.BirdCount),
        })
        {
            HoteReferenceScenarios.Field field = fields.First(f => f.Name == name);
            if (bytes.Slice(field.Offset, field.Size).ContainsAnyExcept((byte)0)) return $"{name} différent de default";
        }
        return null;
    }
}

internal static partial class FrontiereClientScenarios
{
    internal const double FrameSeconds = Frame;

    /// <summary>Options de la session « fonctionnalités : désactivées » : celles du client factice, sans adversaire, sans eau (conditions sèches).</summary>
    internal static HostOptions PhysicalOptions(string clientRoot, string userData, SteppedHost pace, IDriverCommandSource driver) =>
        Options(clientRoot, userData, pace, driver);
}
