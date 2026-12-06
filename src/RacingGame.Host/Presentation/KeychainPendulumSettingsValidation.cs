namespace RacingGame.Host.Presentation;

internal static class KeychainPendulumSettingsValidation
{
    /// <summary>Throws <see cref="InvalidDataException"/> with the name of the first invalid setting.</summary>
    internal static void Validate(this KeychainPendulumSettings s)
    {
        Positive(s.LengthMeters, "length (visual.keychain.lengthMeters)");
        Positive(s.MassKg, "mass (visual.keychain.massKg)");
        NonNegative(s.DampingNsPerM, "damping (visual.keychain.dampingNsPerM)");
        if (!float.IsFinite(s.StringRestitution) || s.StringRestitution is < 0f or > 1f)
            throw new InvalidDataException("Keychain string restitution (visual.keychain.stringRestitution) must be between 0 and 1.");
        Positive(s.TwistPeriodSeconds, "twist period (visual.keychain.twistPeriodSeconds)");
        NonNegative(s.TwistDampingRatio, "twist damping ratio (visual.keychain.twistDampingRatio)");
        NonNegative(s.ContactStiffnessNPerM, "contact stiffness (visual.keychain.contactStiffnessNPerM)");
        NonNegative(s.ContactDampingNsPerM, "contact damping (visual.keychain.contactDampingNsPerM)");
        Positive(s.ContactRadiusMeters, "contact radius");
        Positive(s.SubstepSeconds, "substep");
    }

    private static void Positive(float value, string name)
    {
        if (!(value > 0f) || !float.IsFinite(value)) throw new InvalidDataException($"Keychain {name} must be positive and finite.");
    }

    private static void NonNegative(float value, string name)
    {
        if (!(value >= 0f) || !float.IsFinite(value)) throw new InvalidDataException($"Keychain {name} must be zero or positive and finite.");
    }
}
