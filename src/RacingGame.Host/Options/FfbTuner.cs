using System.Globalization;
using RacingGame.Controls;

namespace RacingGame.Host;

/// <summary>
/// Réglage du retour de force au volant (contrat-options.md) : sélectionne une option <c>ffb.*</c> de la liste, la modifie par le
/// catalogue et annonce la valeur par une notice. Interne à <c>Host</c>.
/// </summary>
internal sealed class FfbTuner(OptionCatalog options, Action<string> notice)
{
    private static readonly string[] Ids =
        ["ffb.gain", "ffb.nominalGain", "ffb.lateral", "ffb.vertical", "ffb.longitudinal", "ffb.steeringSystem", "ffb.detail", "ffb.filter"];

    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    private int _selected;

    public void Run(ControlActionKind kind)
    {
        switch (kind)
        {
            case ControlActionKind.FfbTuneNext: Move(1); break;
            case ControlActionKind.FfbTunePrevious: Move(-1); break;
            case ControlActionKind.FfbTuneIncrease: Adjust(1); break;
            case ControlActionKind.FfbTuneDecrease: Adjust(-1); break;
        }
        Announce();
    }

    /// <summary>Annonce le réglage sélectionné et sa valeur (action <c>FfbSettings</c>).</summary>
    public void Announce()
    {
        if (!Visible(_selected)) Move(1);
        OptionDescriptor d = Descriptor(_selected);
        double value = options.GetState(d.Id).Value.Number;
        string text = value.ToString("F" + Decimals(d.Step), French);
        notice($"FFB · {d.Label} : {(d.Unit.Length == 0 ? text : text + " " + d.Unit)}");
    }

    private void Move(int direction)
    {
        for (int i = 0; i < Ids.Length; i++)
        {
            _selected = (_selected + direction + Ids.Length) % Ids.Length;
            if (Visible(_selected)) return;
        }
    }

    private void Adjust(int direction)
    {
        if (!Visible(_selected)) Move(1);
        OptionDescriptor d = Descriptor(_selected);
        double value = options.GetState(d.Id).Value.Number;
        options.Set(d.Id, OptionValue.Of(value + direction * d.Step));
    }

    private bool Visible(int index) => options.GetState(Ids[index]).Visible;

    private OptionDescriptor Descriptor(int index) => options.Descriptors.First(d => d.Id == Ids[index]);

    private static int Decimals(double step)
    {
        int decimals = 0;
        while (decimals < 6 && Math.Abs(step * Math.Pow(10, decimals) - Math.Round(step * Math.Pow(10, decimals))) > 1e-9) decimals++;
        return decimals;
    }
}
