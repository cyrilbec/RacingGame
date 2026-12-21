using System.Numerics;
using System.Security.Cryptography;
using RacingGame.Physics;
using RacingGame.Physics.Contracts;
using RacingGame.Session;
using RacingGame.Session.Replay;
using RacingGame.Session.Rollback;

namespace RacingGame.Harness;

/// <summary>
/// Lissage de la pose et du couple, replay avec bascules (contrat-rollback.md, sections 6, 7 et 9) : même course B que <see cref="RollbackSpreadScenarios"/>
/// (une correction du contrat reçue D pas plus tard, pas cadencés pour que la copie rattrape).
/// </summary>
public static class RollbackLissageScenarios
{
    /// <param name="Expected">Longueur attendue du décalage <c>0,5 · e^{−1}</c> m, 100 ms après un saut de 0,5 m.</param>
    public sealed record PoseResult(int Hz, float Expected, float Measured);

    /// <summary>Un saut de pose de 0,5 m, puis 100 ms de pas : le décalage vaut <c>0,5 · e^{−1}</c> m. Un saut de plus de 2 m n'est pas lissé.</summary>
    public static (PoseResult Jump, bool LargeJumpSmoothed) PoseDecay(int hz)
    {
        var rate = new SimulationRate(hz);
        PresentationSmoother smoother = new(rate.StepDeltaSeconds);
        smoother.OnPoseSwitch(new Vector3(0.5f, 0f, 0f), Quaternion.Identity, Vector3.Zero, Quaternion.Identity);
        for (int i = 0; i < hz / 10; i++) smoother.Advance();
        var jump = new PoseResult(hz, .5f * MathF.Exp(-1f), smoother.PoseShift.Length());
        PresentationSmoother large = new(rate.StepDeltaSeconds);
        large.OnPoseSwitch(new Vector3(2.5f, 0f, 0f), Quaternion.Identity, Vector3.Zero, Quaternion.Identity);
        return (jump, large.HasPoseShift);
    }

    /// <param name="SwitchStep">Pas de la bascule ; 0 s'il n'y en a pas eu.</param>
    /// <param name="MaxWindowNm">Plus grand <c>|ΔT_pub − ΔT_phys|</c> sur une fenêtre de 10 ms qui ne contient pas la bascule.</param>
    /// <param name="SwitchStepJumpNm">Saut du couple publié au pas de la bascule (continuité attendue).</param>
    /// <param name="PhysicalJumpNm">Saut du couple physique au même pas (ce que le lissage cache).</param>
    /// <param name="PoseShiftMeters">Décalage de pose publié juste après la bascule.</param>
    public sealed record TorqueResult(int Hz, int Depth, long SwitchStep, float LimitNm, float MaxWindowNm, float SwitchStepJumpNm, float PhysicalJumpNm,
        float PoseShiftMeters, float PoseShiftAfter100msMeters, long Switches);

    /// <summary>Critère de la rampe : <c>0,1 · TorqueReferenceNm</c> sur 10 ms.</summary>
    public static float TorqueLimitNm => .1f * PresentationSmoother.DefaultTorqueReferenceNm;

    public static TorqueResult Torque(int hz, int depth)
    {
        ContactCorrection correction = RollbackScenarios.Correction(hz);
        long first = correction.FirstStep, received = first + depth, cap = received + hz;
        var (b, _) = RollbackScenarios.Compose(hz);
        try
        {
            RollbackPacer pacer = new(hz);
            List<float> published = [0f], physical = [0f];
            long switchStep = 0;
            float poseShift = 0f, poseShiftLater = 0f;
            for (long n = 1; n <= cap; n++)
            {
                if (n == received) { b.InjectLateCorrection(in correction); pacer.Restart(); }
                b.Advance();
                published.Add(b.InstantPublishedTorqueNm);
                physical.Add(b.PhysicalSteeringTorqueNm);
                if (n >= received) pacer.Wait();
                if (switchStep == 0 && b.RollbackSwitches > 0)
                {
                    switchStep = n;
                    poseShift = b.PublishedPoseShift.Length();
                    cap = n + hz / 2;
                }
                if (switchStep != 0 && n == switchStep + hz / 10) poseShiftLater = b.PublishedPoseShift.Length();
            }
            int window = hz / 100;
            float max = 0f;
            for (long n = Math.Max(window + 1, first); n + 0 < published.Count; n++)
            {
                long from = n - window;
                // La fenêtre qui contient le pas de la bascule est jugée à part (le décalage y saute pour garder le couple publié continu).
                if (switchStep != 0 && from < switchStep && switchStep <= n) continue;
                float diff = MathF.Abs((published[(int)n] - published[(int)from]) - (physical[(int)n] - physical[(int)from]));
                if (diff > max) max = diff;
            }
            float stepJump = switchStep == 0 ? float.NaN : MathF.Abs(published[(int)switchStep] - published[(int)switchStep - 1]);
            float physicalJump = switchStep == 0 ? float.NaN : MathF.Abs(physical[(int)switchStep] - physical[(int)switchStep - 1]);
            return new TorqueResult(hz, depth, switchStep, TorqueLimitNm, max, stepJump, physicalJump, poseShift, poseShiftLater, b.RollbackSwitches);
        }
        finally { b.Dispose(); }
    }

    /// <param name="FirstMismatchStep">Premier pas où le solveur du rejeu diffère de la course enregistrée ; -1 s'il est identique à chaque pas.</param>
    public sealed record ReplayResult(int Hz, int Depth, int Steps, int FirstMismatchStep, int Corrections, int CorrectionsRead, long FileBytes, int FormatVersion,
        long SwitchStep);

    /// <summary>La course B (D pas) enregistrée avec ses bascules, écrite en format 8 puis relue, est rejouée dans une session sans rollback : même solveur à chaque pas.</summary>
    public static ReplayResult Replay(int hz, int depth)
    {
        ContactCorrection correction = RollbackScenarios.Correction(hz);
        long received = correction.FirstStep + depth;
        var (b, playerB) = RollbackScenarios.Compose(hz);
        HybridReplayRecorder recorder = new();
        recorder.Prefill(hz, 1, 20);
        b.HybridRecorder = recorder;
        byte[] buffer = new byte[playerB.StateSizeBytes];
        List<byte[]> hashes = [];
        long switchStep = 0;
        try
        {
            RollbackPacer pacer = new(hz);
            long last = long.MaxValue;
            for (long n = 1; n <= last; n++)
            {
                if (n == received) { b.InjectLateCorrection(in correction); pacer.Restart(); }
                b.Advance();
                playerB.SaveState(buffer);
                hashes.Add(SHA256.HashData(buffer));
                if (n >= received && switchStep == 0) pacer.Wait();
                if (switchStep == 0 && b.RollbackSwitches > 0) { switchStep = n; last = n + 1000; }
                else if (switchStep == 0 && n > received + hz) throw new InvalidOperationException("Replay : aucune bascule.");
            }
            recorder.Reset(2);
            if (!recorder.TryTakeCompleted(out HybridAttempt? attempt) || attempt is null) throw new InvalidOperationException("Replay : aucun essai hybride.");
            HybridReplayData data = recorder.ToData(attempt, []);
            ReplayHeader header = new() { VehicleId = RollbackScenarios.VehicleId, StageId = "oval", PhysicsHz = hz, Origin = ReplayOrigin.Player };
            ReplayFile file = new(header, new VehicleSpawn(Vector3.Zero, Quaternion.Identity, 1), new DriverInputs[hashes.Count]) { Hybrid = data };
            using MemoryStream stream = new();
            file.Write(stream);
            stream.Position = 0;
            ReplayFile loaded = ReplayFile.Read(stream);

            var (c, playerC) = RollbackScenarios.Compose(hz, withRollback: false);
            try
            {
                c.ConfigureCorrectionReplay(loaded.Hybrid?.Corrections ?? []);
                int mismatch = -1;
                for (int n = 1; n <= hashes.Count; n++)
                {
                    c.Advance();
                    playerC.SaveState(buffer);
                    if (mismatch < 0 && !SHA256.HashData(buffer).AsSpan().SequenceEqual(hashes[n - 1])) mismatch = n;
                }
                return new ReplayResult(hz, depth, hashes.Count, mismatch, data.Corrections.Length, loaded.Hybrid?.Corrections.Length ?? 0, stream.Length,
                    loaded.Header.FormatVersion, switchStep);
            }
            finally { c.Dispose(); }
        }
        finally { b.Dispose(); }
    }
}
