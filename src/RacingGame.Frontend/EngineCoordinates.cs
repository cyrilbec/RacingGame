using System.Numerics;

namespace RacingGame.Frontend;

/// <summary>Repère du moteur cible. Le repère ISO 8855 (+X avant, +Y gauche, +Z haut, m) est la référence du cœur.</summary>
public enum EngineAxes : byte
{
    Godot = 0,
    Unreal = 1,
    Unity = 2,
}

/// <summary>Conversion ISO 8855 vers un repère moteur : positions, directions et orientations.</summary>
public readonly record struct EngineCoordinates(EngineAxes Axes)
{
    public float MetersToEngineUnits => Axes switch
    {
        EngineAxes.Unreal => 100f,
        _ => 1f,
    };

    public Vector3 Position(Vector3 iso)
    {
        Vector3 direction = Direction(iso);
        // Godot reste sans multiplication : l'égalité au bit avec Direction est requise.
        return Axes == EngineAxes.Godot ? direction : direction * MetersToEngineUnits;
    }

    public Vector3 Direction(Vector3 iso) => Axes switch
    {
        EngineAxes.Unreal => new Vector3(iso.X, -iso.Y, iso.Z),
        EngineAxes.Unity => new Vector3(-iso.Y, iso.Z, iso.X),
        _ => new Vector3(-iso.Y, iso.Z, -iso.X),
    };

    public Quaternion Rotation(Quaternion iso)
    {
        if (iso.LengthSquared() < 1e-12f)
            return Quaternion.Identity;

        switch (Axes)
        {
            case EngineAxes.Unreal:
            {
                Quaternion n = Quaternion.Normalize(iso);
                return new Quaternion(-n.X, n.Y, -n.Z, n.W);
            }
            case EngineAxes.Unity:
            {
                Quaternion n = Quaternion.Normalize(iso);
                return new Quaternion(n.Y, -n.Z, -n.X, n.W);
            }
            default:
                return GodotRotation(iso);
        }
    }

    public Vector3 ToIsoPosition(Vector3 engine)
    {
        Vector3 d = engine / MetersToEngineUnits;
        return Axes switch
        {
            EngineAxes.Unreal => new Vector3(d.X, -d.Y, d.Z),
            EngineAxes.Unity => new Vector3(d.Z, -d.X, d.Y),
            _ => new Vector3(-d.Z, -d.X, d.Y),
        };
    }

    /// <summary>Inverse de <see cref="Rotation"/> : orientation moteur vers orientation ISO (rotation normalisée).</summary>
    public Quaternion ToIsoRotation(Quaternion engine) => Axes switch
    {
        EngineAxes.Unreal => Quaternion.Normalize(new Quaternion(-engine.X, engine.Y, -engine.Z, engine.W)),
        EngineAxes.Unity => Quaternion.Normalize(new Quaternion(-engine.Z, engine.X, -engine.Y, engine.W)),
        _ => Quaternion.Normalize(Quaternion.Inverse(GodotAxes) * engine * GodotAxes),
    };

    // Matrice de passage ISO -> Godot (lignes = images des axes ISO) et rotation qui envoie les axes ISO sur leurs images.
    private static readonly Matrix4x4 GodotChange = new(0, 0, -1, 0, -1, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 1);
    private static readonly Quaternion GodotAxes = Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(GodotChange));

    // For System.Numerics row-vector matrices, coordinates change as vGodot = vIso * C.
    // Therefore RGodot = C^-1 * Riso * C. This preserves forward/up axes and rotation handedness.
    private static Quaternion GodotRotation(Quaternion iso)
    {
        Matrix4x4 r = Matrix4x4.CreateFromQuaternion(Quaternion.Normalize(iso));
        Matrix4x4 c = GodotChange;
        Matrix4x4.Invert(c, out Matrix4x4 cInverse);
        Matrix4x4 converted = cInverse * r * c;
        return Quaternion.Normalize(Quaternion.CreateFromRotationMatrix(converted));
    }
}
