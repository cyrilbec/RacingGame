using RacingGame.Session.Race;
using Xunit;

namespace RacingGame.AI.Tests;

/// <summary>Plan 142, prompt 04 : valeurs de référence du § 5 de <c>contrat-planificateur.md</c> (circuit fermé de 1 000 m, <c>me</c> d'indice 1 en 100).</summary>
public sealed class TacticalPlannerTests
{
    private const float Tolerance = .01f;
    private static readonly TacticalSelf Open = new(0f, 6f, -6f, 15f);

    private readonly record struct Other(int Id, float Station, float Lateral, float Speed, float Sigma = 0f);

    private static RaceView Build(float meStation, float meLateral, float meSpeed, params Other[] others)
    {
        RaceView view = new(1000f, true);
        view.Set(1, new RaceViewCar(true, false, meStation, meLateral, meSpeed, 0f, 2.2f, .95f, 0f, 0f));
        foreach (Other o in others)
            view.Set(o.Id, new RaceViewCar(true, false, o.Station, o.Lateral, o.Speed, 0f, 2.2f, .95f, 0f, o.Sigma));
        view.Seal();
        return view;
    }

    private static TacticalPlan Run(RaceView view, TacticalSelf? self = null, float aggression = .5f) =>
        new TacticalPlanner(aggression).Decide(view, 1, self ?? Open);

    private static void Expect(TacticalPlan plan, float shift, float cap)
    {
        Assert.Equal(shift, plan.LateralShiftMeters, Tolerance);
        if (float.IsPositiveInfinity(cap)) Assert.True(float.IsPositiveInfinity(plan.SpeedCapMps), $"plafond {plan.SpeedCapMps}");
        else Assert.Equal(cap, plan.SpeedCapMps, Tolerance);
    }

    [Fact(DisplayName = "tactique A : suivi à distance sûre")]
    public void A_Suivi() => Expect(Run(Build(100, 0, 50, new Other(2, 130, 0, 48))), 0f, 48.90f);

    [Fact(DisplayName = "tactique B : trop près, plafond sous la vitesse de la voiture devant")]
    public void B_TropPres() => Expect(Run(Build(100, 0, 50, new Other(2, 120, 0, 48))), 0f, 45.90f);

    [Fact(DisplayName = "tactique C : voie libre à 3 m de côté")]
    public void C_VoieLibre() => Expect(Run(Build(100, 0, 50, new Other(2, 130, 3f, 48))), 0f, float.PositiveInfinity);

    [Fact(DisplayName = "tactique C' : l'incertitude élargit le dégagement")]
    public void CPrime_Incertitude() => Expect(Run(Build(100, 0, 50, new Other(2, 130, 2.4f, 48, .14f))), 0f, 48.90f);

    [Fact(DisplayName = "tactique D : voiture arrêtée, côtés libres, on passe à gauche")]
    public void D_ArreteeCotesLibres() => Expect(Run(Build(100, 0, 50, new Other(2, 160, 0, 0))), 2.30f, 28.09f);

    [Fact(DisplayName = "tactique D' : plus en recouvrement, le décalage reste et le plafond tombe")]
    public void DPrime_PlusEnRecouvrement() => Expect(Run(Build(100, 2.4f, 50, new Other(2, 160, 0, 0))), 2.30f, float.PositiveInfinity);

    [Fact(DisplayName = "tactique E : voiture arrêtée, côtés bloqués par le couloir")]
    public void E_ArreteeCotesBloques() => Expect(Run(Build(100, 0, 50, new Other(2, 160, 0, 0)), new TacticalSelf(0f, 1f, -1f, 15f)), 0f, 28.09f);

    [Fact(DisplayName = "tactique F : voiture à côté, on s'écarte sans plafond")]
    public void F_ACote() => Expect(Run(Build(100, 0, 50, new Other(2, 101, 1.5f, 50))), -.80f, float.PositiveInfinity);

    [Fact(DisplayName = "tactique J : pressée entre deux voitures, aucun décalage")]
    public void J_Pressee() => Expect(Run(Build(100, 0, 50, new Other(2, 100, 1.5f, 50), new Other(3, 100, -1.5f, 50))), 0f, float.PositiveInfinity);

    [Fact(DisplayName = "tactique K : voiture derrière, ignorée")]
    public void K_Derriere() => Expect(Run(Build(100, 0, 50, new Other(2, 70, 0, 48))), 0f, float.PositiveInfinity);

    [Fact(DisplayName = "tactique L : la voiture devant est de l'autre côté de la ligne d'arrivée")]
    public void L_Anneau() => Expect(Run(Build(990, 0, 50, new Other(2, 20, 0, 48))), 0f, 48.90f);

    [Fact(DisplayName = "tactique M : hors horizon, ignorée")]
    public void M_HorsHorizon() => Expect(Run(Build(100, 0, 20, new Other(2, 180, 0, 0))), 0f, float.PositiveInfinity);

    [Fact(DisplayName = "tactique N : agressivité 0, intervalle de 0,45 s")]
    public void N_AgressiviteNulle() => Expect(Run(Build(100, 0, 50, new Other(2, 130, 0, 48)), aggression: 0f), 0f, 48.16f);

    [Fact(DisplayName = "tactique O : agressivité 1, intervalle de 0,25 s")]
    public void O_AgressiviteMax() => Expect(Run(Build(100, 0, 50, new Other(2, 130, 0, 48)), aggression: 1f), 0f, 49.63f);

    [Fact(DisplayName = "tactique : l'intervalle suit l'agressivité, bornée à [0, 1]")]
    public void HeadwaySeconds_SuitLAgressivite()
    {
        Assert.Equal(.35f, new TacticalPlanner(.5f).HeadwaySeconds, 1e-4f);
        Assert.Equal(.45f, new TacticalPlanner(0f).HeadwaySeconds, 1e-4f);
        Assert.Equal(.25f, new TacticalPlanner(1f).HeadwaySeconds, 1e-4f);
        Assert.Equal(.25f, new TacticalPlanner(7f).HeadwaySeconds, 1e-4f);
    }

    [Fact(DisplayName = "tactique : vue sans la voiture, plan neutre")]
    public void VueSansSoi_PlanNeutre()
    {
        RaceView view = new(1000f, true);
        view.Set(2, new RaceViewCar(true, false, 130, 0, 48, 0, 2.2f, .95f, 0, 0));
        view.Seal();
        Expect(new TacticalPlanner(.5f).Decide(view, 1, Open), 0f, float.PositiveInfinity);
    }
}
