using System.Numerics;
using RacingGame.Physics.Track;
using RacingGame.Tests.Support;
using Xunit;

namespace RacingGame.Physics.Tests.Piste;

/// <summary>
/// Le mémo de <see cref="RoadAlignment.Project(Vector2, ref int)"/> ne fait qu'éviter des segments : quel que soit son contenu (juste, faux, hors bornes),
/// la réponse est au bit celle de la recherche complète, égalités comprises.
/// </summary>
public sealed class RoadProjectionHintTests
{
    [Theory]
    [InlineData("sebring")]
    [InlineData("long_beach")]
    [InlineData("road_atlanta")]
    [InlineData("daytona")]
    public void Le_memo_ne_change_aucun_bit(string stageId)
    {
        RoadAlignment road = HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), stageId).Course.Road;
        Random random = new(12345);
        int hint = 0, blocks = road.Frames.Count / 16 + 1, tried = 0;

        // Trajectoire : le mémo suit, avec des sauts de côté et un passage par le raccord.
        for (float station = road.Length - 300f; station < road.Length + 2500f; station += .37f)
        {
            RoadFrame frame = road.At(station % road.Length);
            Compare(road, frame.XY + Side(frame) * (8f * MathF.Sin(station / 23f)), ref hint, tried++);
        }

        // Points quelconques, près et loin de la route, mémo quelconque.
        for (int i = 0; i < 6000; i++)
        {
            RoadFrame frame = road.Frames[random.Next(road.Frames.Count)];
            float spread = (i % 3) switch { 0 => 5f, 1 => 60f, _ => 1500f };
            Vector2 point = frame.XY + new Vector2(random.NextSingle() - .5f, random.NextSingle() - .5f) * (2f * spread);
            int wrong = random.Next(-3, blocks + 3);
            Compare(road, point, ref wrong, tried++);
        }

        // Sommets exacts : deux segments à la même distance.
        for (int i = 0; i < road.Frames.Count; i += 3)
        {
            int wrong = random.Next(blocks);
            Compare(road, road.Frames[i].XY, ref wrong, tried++);
        }
    }

    [Fact]
    public void A_egalite_le_premier_segment_l_emporte_quel_que_soit_le_memo()
    {
        // Carré de 40 m à un point par mètre : le centre et les diagonales sont à égale distance de plusieurs côtés.
        Vector2[] corners = [new(0, 0), new(40, 0), new(40, 40), new(0, 40), new(0, 1)];
        List<RoadFrame> frames = [];
        float station = 0;
        for (int side = 0; side < corners.Length - 1; side++)
        {
            float length = Vector2.Distance(corners[side], corners[side + 1]);
            Vector2 forward = (corners[side + 1] - corners[side]) / length;
            for (float along = side == 0 ? 0 : 1; along <= length; along++)
            {
                Vector2 at = corners[side] + forward * along;
                frames.Add(new(station, new Vector3(at, 0), forward, 0, 0));
                if (station > 0 || along == 0) station += 1;
            }
        }
        RoadAlignment road = new(frames, []);

        for (float k = 0; k <= 40; k += .5f)
            foreach (Vector2 point in new[] { new Vector2(k, k), new Vector2(k, 40 - k), new Vector2(20, k) })
                for (int block = 0; block <= road.Frames.Count / 16; block++)
                {
                    int hint = block;
                    Compare(road, point, ref hint, 0);
                }
    }

    [Fact]
    public void Le_memo_n_alloue_rien()
    {
        RoadAlignment road = HarnessLoader.LoadStage(Path.Combine(TestPaths.Content, "stages"), "sebring").Course.Road;
        int hint = 0;
        float sum = 0;
        road.Project(road.Frames[0].XY, ref hint);
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < road.Frames.Count; i += 2) sum += road.Project(road.Frames[i].XY, ref hint).Distance;
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        Assert.True(float.IsFinite(sum));
    }

    private static Vector2 Side(RoadFrame frame) => new(-frame.Forward.Y, frame.Forward.X);

    private static void Compare(RoadAlignment road, Vector2 point, ref int hint, int index)
    {
        RoadProjection full = road.Project(point);
        RoadProjection hinted = road.Project(point, ref hint);
        AssertSameBits(full, hinted, point);
        // La recherche complète elle-même, contrôlée par un balayage de tous les segments.
        if (index % 16 == 0) AssertSameBits(Exhaustive(road, point), hinted, point);
    }

    private static void AssertSameBits(RoadProjection expected, RoadProjection actual, Vector2 point)
    {
        if (BitConverter.SingleToInt32Bits(expected.Station) != BitConverter.SingleToInt32Bits(actual.Station) ||
            BitConverter.SingleToInt32Bits(expected.Offset) != BitConverter.SingleToInt32Bits(actual.Offset) ||
            BitConverter.SingleToInt32Bits(expected.Distance) != BitConverter.SingleToInt32Bits(actual.Distance))
            Assert.Fail($"{point} : {expected} attendu, {actual} obtenu");
    }

    private static RoadProjection Exhaustive(RoadAlignment road, Vector2 point)
    {
        float best = float.PositiveInfinity, station = 0, offset = 0;
        for (int i = 0; i < road.Frames.Count - 1; i++)
        {
            RoadFrame a = road.Frames[i], b = road.Frames[i + 1];
            Vector2 delta = b.XY - a.XY;
            float t = Math.Clamp(Vector2.Dot(point - a.XY, delta) / delta.LengthSquared(), 0, 1);
            Vector2 difference = point - (a.XY + delta * t);
            float distance = difference.LengthSquared();
            if (distance >= best) continue;
            best = distance;
            station = float.Lerp(a.Station, b.Station, t);
            offset = MathF.CopySign(MathF.Sqrt(distance), delta.X * difference.Y - delta.Y * difference.X);
        }
        return new(station, offset, MathF.Sqrt(best));
    }
}
