using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using System.Runtime.InteropServices;
using RacingGame.Host;
using RacingGame.Host.Native;

namespace RacingGame.Harness;

public static unsafe partial class NativeHostScenarios
{
    /// <summary>
    /// Ancrages de caméra d'un client natif : sans eux, la vue intérieure n'est jamais atteinte (<c>CameraAnchors.Default</c>, état du
    /// client Unreal avant l'export) ; <c>rg_host_set_anchors</c> (bloc écrit aux décalages de rg_host.h) donne les mêmes ancrages que
    /// <c>HostCommands.SetAnchors</c>, refuse un bloc invalide (-1), et <c>NextCameraView</c> atteint alors la vue intérieure.
    /// </summary>
    public static void VerifyCameraAnchors()
    {
        const int AnchorsSize = 88;
        var start = (delegate* unmanaged[Cdecl]<nint, int>)&Exports.Start;
        var tick = (delegate* unmanaged[Cdecl]<nint, double, FrameView*, int>)&Exports.Tick;
        var sendAction = (delegate* unmanaged[Cdecl]<nint, int, int>)&Exports.SendAction;
        string clientRoot = GameHostScenarios.FindClientRoot();
        using UserScope scope = new();
        using Utf8 s = new();
        RgHostOptions o = Make(s, clientRoot, scope.Sub("user"), VehicleId, StageId);
        using NativePace pace = new();
        int code;
        nint handle;
        using (pace.Inject()) code = CreateHost(&o, out handle);
        FrameView* view = (FrameView*)NativeMemory.AllocZeroed(1, (nuint)sizeof(FrameView));
        byte* block = (byte*)NativeMemory.AllocZeroed(AnchorsSize + 8);
        try
        {
            Require(code == 0 && handle != 0, $"création : {code} {LastError()}");
            Require(start(handle) == 0, "rg_host_start");
            pace.Attach(HostOf(handle));

            void Frames(int count)
            {
                for (int i = 0; i < count; i++)
                {
                    Require(tick(handle, 1d / 60d, view) == 0, "rg_host_tick");
                    pace.Advance(1d / 60d);
                }
            }

            // Un tour du cycle de vues : indices publiés et distance caméra-caisse (unités du moteur) dans la vue intérieure.
            (HashSet<int> Seen, float InteriorDistance) Cycle()
            {
                HashSet<int> seen = [];
                float distance = float.NaN;
                for (int i = 0; i < 3; i++)
                {
                    Require(sendAction(handle, (int)HostAction.NextCameraView) == 0, "NextCameraView");
                    Frames(6);
                    seen.Add(view->Camera.ViewIndex);
                    if (view->Camera.ViewIndex == 2) distance = Vector3.Distance(view->Camera.Pose.Position, view->Body.Position);
                }
                return (seen, distance);
            }

            Frames(60);   // la caméra n'a une pose qu'après les premiers échantillons de la physique
            (HashSet<int> before, _) = Cycle();
            Require(!before.Contains(2), "sans ancrages : vue intérieure inattendue");

            MethodInfo? export = typeof(Exports).GetMethods(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)
                .FirstOrDefault(m => m.GetCustomAttribute<UnmanagedCallersOnlyAttribute>()?.EntryPoint == "rg_host_set_anchors");
            Require(export is not null,
                $"export rg_host_set_anchors absent : un client natif reste sur CameraAnchors.Default, vues atteintes {{{string.Join(", ", before)}}} sans la vue intérieure (2)");
            var setAnchors = (delegate* unmanaged[Cdecl]<nint, byte*, int>)export!.MethodHandle.GetFunctionPointer();

            Vector3 hood = new(.6f, 0f, 1.1f), interior = new(-.25f, .32f, .96f), rear = new(-2.4f, 0f, 1.2f);
            Vector3 left = new(.2f, .95f, .95f), right = new(.2f, -.95f, .95f), head = new(.01f, .02f, .03f);
            void Put(int offset, Vector3 v) => *(Vector3*)(block + offset) = v;
            void Fill(uint size, uint flags)
            {
                new Span<byte>(block, AnchorsSize + 8).Clear();
                *(uint*)block = size;
                *(uint*)(block + 4) = flags;
                Put(8, hood);
                Put(20, interior);
                Put(32, rear);
                Put(44, left);
                Put(56, right);
                Put(68, head);
                *(float*)(block + 80) = .04f;
                *(float*)(block + 84) = .05f;
            }

            GameHost host = Exports.Resolve(handle).Host as GameHost ?? throw new InvalidCastException();
            Fill(AnchorsSize, 3);
            Require(setAnchors(handle, block) == 0, $"rg_host_set_anchors : {LastError()}");
            Require(host.Anchors == new CameraAnchors(hood, interior, rear), $"ancrages {host.Anchors}");
            Require(host.Camera.SideMirrorsIso == (left, right) && host.Camera.HeadOffsetIso == head
                && host.Camera.HeadPitchDownRadians == .04f && host.Camera.HeadRollLeftRadians == .05f, "rétroviseurs et tête");

            Fill(AnchorsSize, 0);
            Require(setAnchors(handle, block) == 0, $"drapeaux nuls : {LastError()}");
            Require(host.Anchors.Interior is null && host.Camera.SideMirrorsIso is null && host.Anchors.Hood == hood, "drapeaux nuls : ni habitacle ni rétroviseurs");
            Fill(AnchorsSize - 4, 3);
            Require(setAnchors(handle, block) == -1, "struct_size 84 : -1 attendu");
            Fill(AnchorsSize, 3);
            *(float*)(block + 24) = float.NaN;
            Require(setAnchors(handle, block) == -1, "coordonnée non finie : -1 attendu");
            Require(setAnchors(handle, null) == -1 && setAnchors(0, block) == -1, "bloc nul ou poignée nulle : -1 attendu");
            Require(host.Anchors.Interior is null, "un bloc refusé ne change rien");

            Fill(AnchorsSize, 3);
            Require(setAnchors(handle, block) == 0, $"rg_host_set_anchors : {LastError()}");
            (HashSet<int> after, float distance) = Cycle();
            Require(after.Contains(2), $"avec ancrages : vue intérieure non atteinte (vues {{{string.Join(", ", after)}}})");
            Require(distance is > 0f and < 250f, $"vue intérieure à {distance:F1} cm de la caisse (attendu moins de 250)");
            Console.WriteLine($"    ancrages natifs : sizeof {AnchorsSize}, vues sans ancrages {{{string.Join(", ", before)}}}, avec {{{string.Join(", ", after)}}}, " +
                $"œil à {distance:F0} cm du centre de la caisse, refus -1 vérifiés");
        }
        finally
        {
            pace.Dispose();
            DestroyHost(handle);
            NativeMemory.Free(view);
            NativeMemory.Free(block);
        }
    }
}
