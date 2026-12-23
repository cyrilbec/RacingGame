using System.Text.Json;
using RacingGame.Physics.Contracts;

namespace RacingGame.Physics.Configuration;

/// <summary>Lecture des blocs optionnels <c>contactPatch</c> et <c>localFriction</c> d'un essieu du bloc <c>physicsModel</c> : bloc absent ou nul = null, clé inconnue ou hors bornes refusée en nommant le chemin JSON.</summary>
internal static class PhysicsModelContactPatchParser
{
    internal const string PatchKey = "contactPatch", FrictionKey = "localFriction";

    internal static PhysicsModelContactPatchSpecs? ParsePatch(JsonElement axle, string axlePath)
    {
        if (!Block(axle, PatchKey, axlePath, out JsonElement block, out string path)) return null;
        Reject(block, path, ["ribs", "pressureCrownPerDp", "bandLoadSensitivity", "camberThrustEmergentShare", "camberMomentEmergentShare", "spinSlipScale", "camberSpinScale", "groundHeightPerRib"]);
        double ribs = Number(block, "ribs", path, 1, PhysicsModelContactPatchSpecs.MaxRibs, 1);
        if (ribs != Math.Floor(ribs) || ((int)ribs & 1) == 0)
            throw new InvalidDataException($"{path}.ribs = {ribs:R} must be an odd integer from 1 to {PhysicsModelContactPatchSpecs.MaxRibs}.");
        bool groundHeight = Flag(block, "groundHeightPerRib", path);
        if (groundHeight && ribs < 3)
            throw new InvalidDataException($"{path}.groundHeightPerRib requires ribs >= 3 (ribs = {ribs:R}).");
        return new PhysicsModelContactPatchSpecs
        {
            Ribs = (int)ribs,
            PressureCrownPerDp = (float)Number(block, "pressureCrownPerDp", path, -3, 3, .5),
            BandLoadSensitivity = (float)Number(block, "bandLoadSensitivity", path, 0, .5, .15),
            CamberThrustEmergentShare = (float)Number(block, "camberThrustEmergentShare", path, 0, 1, 0),
            CamberMomentEmergentShare = (float)Number(block, "camberMomentEmergentShare", path, 0, 1, 0),
            SpinSlipScale = (float)Number(block, "spinSlipScale", path, 0, 2, 1),
            CamberSpinScale = (float)Number(block, "camberSpinScale", path, 0, 2, 1),
            GroundHeightPerRib = groundHeight
        };
    }

    internal static PhysicsModelLocalFrictionSpecs? ParseFriction(JsonElement axle, string axlePath)
    {
        if (!Block(axle, FrictionKey, axlePath, out JsonElement block, out string path)) return null;
        Reject(block, path, ["wlfC1", "wlfC2Kelvin", "referenceSlipSpeedMps", "maxShiftKelvin", "flashScale", "maxFlashKelvin"]);
        return new PhysicsModelLocalFrictionSpecs
        {
            WlfC1 = (float)Number(block, "wlfC1", path, 1, 30, 8.86),
            WlfC2Kelvin = (float)Number(block, "wlfC2Kelvin", path, 20, 300, 101.6),
            ReferenceSlipSpeedMps = (float)Number(block, "referenceSlipSpeedMps", path, .05, 10, 2),
            MaxShiftKelvin = (float)Number(block, "maxShiftKelvin", path, 0, 60, 25),
            FlashScale = (float)Number(block, "flashScale", path, 0, 2, 1),
            MaxFlashKelvin = (float)Number(block, "maxFlashKelvin", path, 0, 300, 120)
        };
    }

    private static bool Block(JsonElement axle, string key, string axlePath, out JsonElement block, out string path)
    {
        path = $"{axlePath}.{key}";
        block = default;
        foreach (JsonProperty property in axle.EnumerateObject())
        {
            if (!string.Equals(property.Name, key, StringComparison.OrdinalIgnoreCase)) continue;
            if (property.Value.ValueKind == JsonValueKind.Null) return false;
            if (property.Value.ValueKind != JsonValueKind.Object) throw new InvalidDataException($"{path} must be an object.");
            block = property.Value;
            return true;
        }
        return false;
    }

    private static void Reject(JsonElement block, string path, string[] known)
    {
        foreach (JsonProperty property in block.EnumerateObject())
            if (!known.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException($"{path}.{property.Name} is not a parameter of the physics model (closed list, no identification test).");
    }

    private static bool Flag(JsonElement block, string key, string path)
    {
        foreach (JsonProperty property in block.EnumerateObject())
        {
            if (!string.Equals(property.Name, key, StringComparison.OrdinalIgnoreCase)) continue;
            return property.Value.ValueKind switch
            {
                JsonValueKind.True => true,
                JsonValueKind.False or JsonValueKind.Null => false,
                _ => throw new InvalidDataException($"{path}.{key} must be a boolean.")
            };
        }
        return false;
    }

    private static double Number(JsonElement block, string key, string path, double min, double max, double fallback)
    {
        foreach (JsonProperty property in block.EnumerateObject())
        {
            if (!string.Equals(property.Name, key, StringComparison.OrdinalIgnoreCase)) continue;
            if (property.Value.ValueKind == JsonValueKind.Null) return fallback;
            if (property.Value.ValueKind != JsonValueKind.Number || !property.Value.TryGetDouble(out double value) || !double.IsFinite(value))
                throw new InvalidDataException($"{path}.{key} must be a finite number.");
            if (value < min || value > max)
                throw new InvalidDataException($"{path}.{key} = {value:R} is outside [{min:R}, {max:R}].");
            return value;
        }
        return fallback;
    }
}
