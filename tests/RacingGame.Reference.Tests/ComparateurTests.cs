using Xunit;

namespace RacingGame.Reference.Tests;

public sealed class ComparateurTests
{
    private static readonly ReferenceTrace Attendu = Traces.Of(Traces.Speed(10, 10, 10));

    [Fact]
    public void Aucun_ecart_si_identique() =>
        Assert.Empty(ReferenceComparer.Compare(Attendu, Traces.Of(Traces.Speed(10, 10, 10))));

    [Fact]
    public void Dans_la_tolerance_aucun_ecart() =>
        Assert.Empty(ReferenceComparer.Compare(Attendu, Traces.Of(Traces.Speed(10.029, 10, 10))));

    [Fact]
    public void Hors_tolerance_un_ecart()
    {
        var ecarts = ReferenceComparer.Compare(Attendu, Traces.Of(Traces.Speed(10.031, 10, 10)));
        var e = Assert.Single(ecarts);
        Assert.Equal("speed_mps", e.Channel);
        Assert.Equal(0, e.Sample);
        Assert.Equal(0.03, e.Tolerance, 1e-9);
        Assert.Equal(0.001, e.Excess, 1e-6);
        Assert.Equal(1, e.Count);
    }

    [Fact]
    public void Nan_est_un_ecart_infini()
    {
        var e = Assert.Single(ReferenceComparer.Compare(Attendu, Traces.Of(Traces.Speed(10, double.NaN, 10))));
        Assert.Equal(1, e.Sample);
        Assert.Equal(double.PositiveInfinity, e.Excess);
    }

    [Fact]
    public void Longueur_differente_donne_echantillon_moins_un()
    {
        var e = Assert.Single(ReferenceComparer.Compare(Attendu, Traces.Of(Traces.Speed(10, 10))));
        Assert.Equal(-1, e.Sample);
        Assert.Equal(1, e.Count);
    }

    [Fact]
    public void Canal_absent_donne_echantillon_moins_un()
    {
        var e = Assert.Single(ReferenceComparer.Compare(Attendu, Traces.Of()));
        Assert.Equal("speed_mps", e.Channel);
        Assert.Equal(-1, e.Sample);
    }

    [Fact]
    public void Canal_inattendu_est_signale_avec_plus()
    {
        var obtenu = Traces.Of(Traces.Speed(10, 10, 10), new ReferenceChannel("extra", "m", 0, 0, [1, 2, 3]));
        var e = Assert.Single(ReferenceComparer.Compare(Attendu, obtenu));
        Assert.Equal("+extra", e.Channel);
    }

    [Fact]
    public void Cadence_differente_donne_canal_hz()
    {
        var obtenu = Traces.Of(200, 20, Traces.Speed(10, 10, 10));
        Assert.Contains(ReferenceComparer.Compare(Attendu, obtenu), e => e.Channel == "@hz");
    }

    [Fact]
    public void Echantillon_30_a_20_hz_vaut_une_seconde_et_demie()
    {
        double[] attendu = Traces.Constant(31, 10);
        double[] obtenu = Traces.Constant(31, 10);
        obtenu[30] = 10.031;
        var e = Assert.Single(ReferenceComparer.Compare(Traces.Of(Traces.Speed(attendu)), Traces.Of(Traces.Speed(obtenu))));
        Assert.Equal(30, e.Sample);
        Assert.Equal(1.5, e.TimeSeconds, 1e-9);
    }

    [Fact]
    public void Format_produit_le_texte_du_contrat()
    {
        double[] attendu = Traces.Constant(31, 10);
        double[] obtenu = Traces.Constant(31, 10);
        obtenu[30] = 10.031;
        var ecarts = ReferenceComparer.Compare(Traces.Of(Traces.Speed(attendu)), Traces.Of(Traces.Speed(obtenu)));
        Assert.Equal(
            "x : 1 canal(aux) hors tolérance\n  speed_mps à t=1.5 s : obtenu 10.031 m/s, attendu 10, tolérance ±0.03, excès 0.001 (1 échantillon(s))",
            ReferenceComparer.Format("x", ecarts).Replace("\r\n", "\n"));
    }
}
