namespace RacingGame.AI;

/// <summary>Traits d'un pilote IA, tirés une fois d'une graine et d'un emplacement (plan 141).</summary>
/// <param name="PaceOffset">Écart de tour en plus, sans unité.</param>
/// <param name="LapSigma">Écart type de l'écart d'un tour à l'autre.</param>
/// <param name="MistakeRate">Probabilité d'une erreur par freinage.</param>
/// <param name="WetOffset">Écart de tour en plus sur le mouillé.</param>
/// <param name="Aggression">De 0 à 1 ; réservé aux plans suivants.</param>
public readonly record struct DriverPersonality(float PaceOffset, float LapSigma, float MistakeRate, float WetOffset, float Aggression)
{
    public static DriverPersonality Neutral => new(0f, 0f, 0f, 0f, .5f);

    public static DriverPersonality Draw(ulong seed, int slot)
    {
        AiRandom random = AiRandom.For(seed, slot, 0);
        float u1 = random.NextFloat01(), u2 = random.NextFloat01(), u3 = random.NextFloat01(), u4 = random.NextFloat01(), u5 = random.NextFloat01();
        return new DriverPersonality(.008f * u1, .001f + .003f * u2, .03f * u3, .02f * u4, u5);
    }
}
