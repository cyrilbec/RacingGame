using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using RacingGame.Controls;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

public static unsafe partial class NativeHostScenarios
{
    /// <summary>
    /// Balais d'essuie-glace d'un client natif : sans géométrie, l'hôte ne configure aucun balai (<c>blade_count</c> 0, état du client
    /// Unreal avant l'export) ; avec <c>rg_host_set_wiper_geometry</c> (bloc écrit aux décalages de rg_host.h) avant <c>rg_host_start</c>,
    /// chaque voiture de <c>vehicles/</c> publie ses balais et leur angle balaie la course quand la touche liée met l'essuie-glace en lent.
    /// Refus : après le démarrage (-2), bloc invalide (-1).
    /// </summary>
    public static void VerifyWiperGeometry()
    {
        const int GeometrySize = 132, BladeStride = 28, WiperKey = HostKeys.H;
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var notifyKey = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.NotifyKey;
        string clientRoot = GameHostScenarios.FindClientRoot();
        string[] vehicles =
        [
            .. Directory.GetDirectories(Path.Combine(clientRoot, "vehicles"))
                .Where(d => DeclaresWipers(Path.Combine(d, "vehicle.json"))).Select(d => Path.GetFileName(d)).Order(StringComparer.Ordinal),
        ];
        Require(vehicles.Length >= 3, $"{vehicles.Length} voitures dans vehicles/ (attendu au moins 3)");

        // Une monoplace sans pare-brise (IndyCar) ne déclare pas visual.wipers : hors du périmètre de ce contrôle.
        static bool DeclaresWipers(string manifest) =>
            File.Exists(manifest) && System.Text.Json.JsonDocument.Parse(File.ReadAllText(manifest)).RootElement
                .TryGetProperty("visual", out var visual) && visual.TryGetProperty("wipers", out _);

        MethodInfo? export = typeof(Exports).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
            .FirstOrDefault(m => m.GetCustomAttribute<UnmanagedCallersOnlyAttribute>()?.EntryPoint == "rg_host_set_wiper_geometry");

        using UserScope scope = new();
        using Utf8 s = new();
        string userData = scope.Sub("user");
        ControlProfile profile = ControlDefaults.Keyboard("Clavier", HostKeyboard.Default);
        profile.Bindings.Add(new ActionBindings(ControlActionKind.WiperModeCycle, Primary: new DigitalBinding(ControlDefaults.KeyboardDevice, WiperKey)));
        new ProfileStore(Path.Combine(userData, "controls")).Save(new ProfileLibrary { ActiveProfileId = profile.Id, Profiles = [profile] });

        FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        byte* block = (byte*)NativeMemory.AllocZeroed(GeometrySize + 8);
        try
        {
            // Bloc plausible : vitre inclinée vers l'avant, pivots au pied du pare-brise, moteur dessous.
            void Fill(int blades)
            {
                new Span<byte>(block, GeometrySize + 8).Clear();
                *(uint*)block = GeometrySize;
                *(int*)(block + 4) = blades;
                for (int i = 0; i < blades; i++)
                {
                    byte* blade = block + 8 + i * BladeStride;
                    *(Quaternion*)blade = Quaternion.CreateFromYawPitchRoll(0f, 0f, 0f);
                    *(Vector3*)(blade + 16) = new Vector3(.9f, -.2f * i, .75f);
                }
                *(Vector3*)(block + 120) = new Vector3(.85f, 0f, .65f);
            }

            // Une session : géométrie facultative avant le départ, essuie-glace en lent (deux appuis), 2 s d'images échantillonnées.
            (int Declared, int Published, float[] Range, float[] Sweep) Drive(string vehicle, delegate* unmanaged[Cdecl]<nint, byte*, int> setGeometry)
            {
                RgHostOptions o = Make(s, clientRoot, userData, vehicle, StageId);
                using NativePace pace = new();
                int code;
                nint handle;
                using (pace.Inject()) code = CreateHost(&o, out handle);
                try
                {
                    Require(code == 0 && handle != 0, $"{vehicle} : création {code} {LastError()}");
                    WipersInfo? wipers = Exports.Resolve(handle).Host.Info.Vehicle.Visual.Wipers;
                    Require(wipers is { Blades.Count: > 0 }, $"{vehicle} : visual.wipers absent");
                    int declared = wipers!.Blades.Count;
                    if (setGeometry != null)
                    {
                        Fill(declared);
                        *(uint*)block = GeometrySize - 4;
                        Require(setGeometry(handle, block) == -1, $"{vehicle} : struct_size 128, -1 attendu");
                        Fill(declared);
                        *(int*)(block + 4) = declared + 1;
                        Require(setGeometry(handle, block) == -1, $"{vehicle} : blade_count {declared + 1}, -1 attendu");
                        Fill(declared);
                        *(float*)(block + 8 + 16) = float.NaN;
                        Require(setGeometry(handle, block) == -1, $"{vehicle} : pivot non fini, -1 attendu");
                        Fill(declared);
                        *(Quaternion*)(block + 8) = default;
                        Require(setGeometry(handle, block) == -1, $"{vehicle} : quaternion nul, -1 attendu");
                        Require(setGeometry(handle, null) == -1 && setGeometry(0, block) == -1, "bloc nul ou poignée nulle : -1 attendu");
                        Fill(declared);
                        Require(setGeometry(handle, block) == 0, $"{vehicle} : rg_host_set_wiper_geometry : {LastError()}");
                    }
                    Require(start(handle) == 0, $"{vehicle} : rg_host_start : {LastError()}");
                    pace.Attach(HostOf(handle));
                    if (setGeometry != null)
                        Require(setGeometry(handle, block) == -2, $"{vehicle} : géométrie après rg_host_start, -2 attendu");

                    void Frame()
                    {
                        Require(tick(handle, 1d / 60d, view) == 0, "rg_host_tick");
                        pace.Advance(1d / 60d);
                    }
                    for (int i = 0; i < 30; i++) Frame();
                    for (int press = 0; press < 2; press++)   // arrêt -> intermittent -> lent
                    {
                        Require(notifyKey(handle, WiperKey) == 0, "rg_host_notify_key");
                        for (int i = 0; i < 3; i++) Frame();
                    }
                    float[] low = [.. Enumerable.Repeat(float.MaxValue, 4)], high = [.. Enumerable.Repeat(float.MinValue, 4)];
                    int published = 0;
                    for (int image = 0; image < 120; image++)   // 2 s de temps virtuel
                    {
                        Frame();
                        published = Math.Max(published, view->Wipers.BladeCount);
                        for (int i = 0; i < view->Wipers.BladeCount; i++)
                        {
                            float angle = view->Wipers.DriveAnglesRad[i];
                            low[i] = Math.Min(low[i], angle);
                            high[i] = Math.Max(high[i], angle);
                        }
                    }
                    return (declared, published,
                        [.. Enumerable.Range(0, published).Select(i => high[i] - low[i])],
                        [.. wipers.Blades.Select(b => MathF.Abs(b.SweepAngleDeg) * MathF.PI / 180f)]);
                }
                finally
                {
                    pace.Dispose();
                    DestroyHost(handle);
                }
            }

            (int declaredBefore, int publishedBefore, _, _) = Drive(vehicles[0], null);
            Require(publishedBefore == 0, $"{vehicles[0]} sans géométrie : blade_count {publishedBefore} (attendu 0)");
            Require(export is not null,
                $"export rg_host_set_wiper_geometry absent : un client natif ne donne aucune géométrie de balais, {vehicles[0]} en lent publie " +
                $"blade_count {publishedBefore} pour {declaredBefore} balai(s) déclaré(s)");
            var setGeometry = (delegate* unmanaged[Cdecl]<nint, byte*, int>)export!.MethodHandle.GetFunctionPointer();

            List<string> report = [];
            foreach (string vehicle in vehicles)
            {
                (int declared, int published, float[] range, float[] sweep) = Drive(vehicle, setGeometry);
                Require(published == declared, $"{vehicle} : blade_count {published} (attendu {declared})");
                for (int i = 0; i < declared; i++)
                    Require(range[i] > .8f * sweep[i] && range[i] < 1.05f * sweep[i],
                        $"{vehicle} balai {i} : angle mené sur {range[i]:F2} rad en 2 s (course {sweep[i]:F2} rad)");
                report.Add($"{vehicle} {published} balai(s) {string.Join('/', range.Select(r => (r * 180f / MathF.PI).ToString("F0")))}°");
            }
            Console.WriteLine($"    balais natifs : sans géométrie blade_count 0 ; avec : {string.Join(", ", report)} ; refus -1 et -2 vérifiés");
        }
        finally
        {
            NativeMemory.Free(view);
            NativeMemory.Free(block);
        }
    }
}
