using System.Numerics;
using System.Text.Json;
using RacingGame.Physics.Contracts;
using RacingGame.Physics.Track;
using RacingGame.Session;

namespace RacingGame.Harness.PhysicsView;

/// <summary>Circuit vu par le solveur, pour l'outil de visualisation : bande de terrain de part et d'autre de l'axe, et repère de la route sous la voiture.</summary>
public static class PhysicsViewStage
{
    public const float RowSpacing = 2f, ColumnSpacing = .5f, HalfWidth = 14f;
    // Au-delà de cet écart de hauteur, le point appartient à autre chose que la route : pont, tribune, voie en contrebas.
    private const float MaximumStep = 4f;

    /// <summary>Hauteur et matière du terrain à un point de la bande ; hauteur non finie sans terrain.</summary>
    public static (float Height, SurfaceMaterialId Material) Sample(StageSetup stage, Vector2 point, float nearHeight)
    {
        if (!stage.Terrain.TryQuery(new Vector3(point, nearHeight + .5f), out TrackSurfaceSample sample) || MathF.Abs(sample.HeightMeters - nearHeight) > MaximumStep)
            return (float.NaN, SurfaceMaterialId.Grass);
        return (sample.HeightMeters, sample.MaterialId);
    }

    /// <summary>Écrit la bande : par rangée, centre (m) et direction gauche ; par point, hauteur relative au centre (cm, nul sans terrain) et matière (un chiffre).</summary>
    public static void Write(StageSetup stage, string id, string name, Stream output)
    {
        RoadAlignment road = stage.Course.Road;
        int rows = Math.Max(2, (int)MathF.Ceiling(road.Length / RowSpacing)), columns = (int)(2f * HalfWidth / ColumnSpacing) + 1;
        float spacing = road.Length / (road.IsLoop ? rows : rows - 1);
        using Utf8JsonWriter json = new(output, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        json.WriteStartObject();
        json.WriteNumber("version", PhysicsViewClip.Version);
        json.WriteString("id", id);
        json.WriteString("name", name);
        json.WriteBoolean("loop", road.IsLoop);
        json.WriteNumber("columns", columns);
        json.WriteNumber("columnSpacing", ColumnSpacing);
        json.WriteStartArray("rows");
        char[] materials = new char[columns];
        for (int row = 0; row < rows; row++)
        {
            RoadFrame frame = road.At(row * spacing);
            Vector2 left = frame.Left;
            json.WriteStartArray();
            json.WriteNumberValue(Math.Round((decimal)frame.Center.X, 2));
            json.WriteNumberValue(Math.Round((decimal)frame.Center.Y, 2));
            json.WriteNumberValue(Math.Round((decimal)frame.Center.Z, 3));
            json.WriteNumberValue(Math.Round((decimal)left.X, 4));
            json.WriteNumberValue(Math.Round((decimal)left.Y, 4));
            json.WriteStartArray();
            for (int column = 0; column < columns; column++)
            {
                (float height, SurfaceMaterialId material) = Sample(stage, frame.XY + left * (column * ColumnSpacing - HalfWidth), frame.Center.Z);
                materials[column] = (char)('0' + (int)material);
                if (float.IsFinite(height)) json.WriteNumberValue(Math.Round((decimal)(height - frame.Center.Z) * 100m, 1));
                else json.WriteNullValue();
            }
            json.WriteEndArray();
            json.WriteStringValue(materials);
            json.WriteEndArray();
        }
        json.WriteEndArray();
        json.WriteEndObject();
    }

    /// <summary>
    /// Plan de la route sous la voiture (moindres carrés sur 6 m par 2,4 m) : point sous le centre de gravité, normale, et cap de la voiture. La page
    /// dessine la voiture dans ce repère : montées et dévers inclinent la route, pas la voiture, et ne s'ajoutent pas aux mouvements agrandis.
    /// </summary>
    public static (Vector3 Origin, Quaternion Orientation) RoadUnder(StageSetup stage, Vector3 position, Quaternion orientation)
    {
        Vector3 ahead = Vector3.Transform(Vector3.UnitX, orientation);
        Vector2 forward = Vector2.Normalize(new Vector2(ahead.X, ahead.Y)), left = new(-forward.Y, forward.X), at = new(position.X, position.Y);
        float sum = 0f, slope = 0f, bank = 0f, weightX = 0f, weightY = 0f;
        int count = 0;
        // Points par paires opposées : une paire incomplète est ignorée, la grille reste centrée et les trois termes se séparent.
        ReadOnlySpan<Vector2> half = [new(3f, 0f), new(1.5f, 0f), new(0f, 1.2f), new(3f, 1.2f), new(1.5f, 1.2f), new(3f, -1.2f), new(1.5f, -1.2f)];
        foreach (Vector2 offset in half)
        {
            Vector2 shift = forward * offset.X + left * offset.Y;
            float a = Sample(stage, at + shift, position.Z).Height, b = Sample(stage, at - shift, position.Z).Height;
            if (!float.IsFinite(a) || !float.IsFinite(b)) continue;
            sum += a + b;
            count += 2;
            slope += (a - b) * offset.X;
            bank += (a - b) * offset.Y;
            weightX += 2f * offset.X * offset.X;
            weightY += 2f * offset.Y * offset.Y;
        }
        float height = count > 0 ? sum / count : position.Z;
        slope = weightX > 0f ? slope / weightX : 0f;
        bank = weightY > 0f ? bank / weightY : 0f;
        Vector3 x = Vector3.Normalize(new Vector3(forward, slope)), y = new(left, bank), z = Vector3.Normalize(Vector3.Cross(x, y));
        y = Vector3.Cross(z, x);
        Matrix4x4 basis = new(x.X, x.Y, x.Z, 0f, y.X, y.Y, y.Z, 0f, z.X, z.Y, z.Z, 0f, 0f, 0f, 0f, 1f);
        return (new Vector3(at, height), Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(basis)));
    }
}
