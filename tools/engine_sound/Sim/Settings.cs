using RacingGame.Audio;
using RacingGame.Physics.Contracts;

namespace EngineSound.Sim;

/// <summary>Réglages du son d'une voiture : conduits, reste de la voiture, compléments à l'essai du son et du moteur physique.</summary>
public sealed record Tuned(PipeEngineSpec Pipes, CarSynthSpec Car, PipeRealism Extra, EngineIrregularitySpecs Defects)
{
    public Tuned Copy()
    {
        CarSynthSpec car = new();
        foreach (CarSynthField f in CarSynthSpec.Fields) f.Set(car, f.Get(Car));
        return new Tuned(PipeEngineSpec.Parse(Pipes.ToJson()), car, new PipeRealism
        {
            Shock = Extra.Shock, Heat = Extra.Heat, Uneven = Extra.Uneven, Mechanics = Extra.Mechanics, Jet = Extra.Jet, Trim = Extra.Trim, Width = Extra.Width,
            Buzz = Extra.Buzz, Microphone = Extra.Microphone
        }, new EngineIrregularitySpecs { Burn = Defects.Burn, Drift = Defects.Drift, Transients = Defects.Transients });
    }
}

/// <summary>Où un réglage est rangé, donc comment il s'enregistre et se compare.</summary>
public enum SettingKind
{
    /// <summary>Bloc du véhicule : enregistré, comparable à l'oreille.</summary>
    Vehicle,
    /// <summary>Complément à l'essai : comparable, jamais enregistré.</summary>
    Extra,
    /// <summary>Complément calculé par la physique : effet immédiat, jamais enregistré ; les deux voix d'une comparaison suivant la même physique, il ne se repère pas.</summary>
    Defect,
    /// <summary>Commande du simulateur : effet immédiat, ni enregistrée ni comparée.</summary>
    Bench
}

/// <summary>
/// Un réglage et ce qu'il fait entendre. <see cref="What"/> : ce qu'il représente et son effet ; <see cref="Low"/> et
/// <see cref="High"/> : ce que l'on entend à chaque bout.
/// </summary>
public sealed record Setting(string Name, string What, string Low, string High, double Min, double Max, Func<Tuned, double> Get, Action<Tuned, double> Set)
{
    public SettingKind Kind { get; init; }
    public string Unit { get; init; } = "";
    public int Decimals { get; init; } = 2;
    /// <summary>Quand l'entendre ; vide : tout le temps.</summary>
    public string When { get; init; } = "";
    /// <summary>Valeur opposée pendant un repérage ; nulle : 0 si le curseur en part (sans l'effet), sinon le bout le plus éloigné.</summary>
    public double? Without { get; init; }
    /// <summary>Valeurs nommées ; la valeur est alors leur rang.</summary>
    public string[]? Choices { get; init; }
    /// <summary>Boutons à la place du curseur.</summary>
    public (string Name, Action Press)[]? Actions { get; init; }

    /// <summary>Valeur à opposer à <paramref name="now"/> pour faire ressortir l'effet du réglage.</summary>
    public double Opposite(double now)
    {
        double far = now - Min > Max - now ? Min : Max;
        if (Choices is not null) return now == 0 ? 1 : 0;
        double? without = Without ?? (Min == 0 ? 0 : null);
        return without is { } none && Math.Abs(now - none) > .02 * (Max - Min) ? none : far;
    }

    public string Show(double value) => Choices is { } names ? names[Math.Clamp((int)value, 0, names.Length - 1)]
        : value.ToString(Decimals == 0 ? "#,0" : "0." + new string('#', Decimals)) + (Unit.Length > 0 ? " " + Unit : "");
}

/// <summary>Une page de réglages et ce qu'elle regroupe.</summary>
public sealed record SettingPage(string Name, string Intro, Setting[] Settings);
