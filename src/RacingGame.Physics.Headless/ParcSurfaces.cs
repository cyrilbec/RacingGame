using RacingGame.Physics.Components.Systems;
using RacingGame.Physics.Surfaces;

namespace RacingGame.Physics.Headless;

/// <summary>
/// Mesures du prompt 03 du plan 109 : contact humide (<see cref="Aquaplaning"/>) et sol meuble (<see cref="SoilMechanics"/>,
/// neige et glace du <see cref="SurfaceCatalog"/>). Chaque mesure passe par le code de production et compare à la valeur de
/// <see cref="ParcAnalytique"/> ; références et tolérances ne sont jamais réglées sur la mesure.
/// </summary>
internal static class ParcSurfaces
{
    /// <summary>P5 : v_on, h_eff par sculpture et taux d'entaille, facteurs d'adhérence et de chasse à λ_h = 0,5 ; slick sans drainage.</summary>
    internal static void P5()
    {
        PhysiqueAnalytique.Ecarts e = new("P5 production");
        e.Near("v_on (m/s)", Aquaplaning.HorneSpeed(240f), 27.27, 1e-2);
        e.Near("h_eff pneu pluie (mm)", Aquaplaning.EffectiveDepth(.002f, 1f, .2f, .006f) * 1e3, .8, 1e-5);
        e.Near("h_eff slick (mm)", Aquaplaning.EffectiveDepth(.002f, 1f, .2f, 0f) * 1e3, 2.0, 1e-5);
        e.Near("facteur d'adhérence", Aquaplaning.GripFactor(.5f), .575, 1e-6);
        e.Near("facteur de chasse", Aquaplaning.TrailFactor(.5f), .6, 1e-6);
        // Même résultat par la voie historique de Lift (évacuation × sculpture restante) : h_eff identique au bit.
        e.Is("Lift : évacuation 1,2 mm équivaut à k_d φ_v d_t", Aquaplaning.Lift(.002f, 240f, 40f, .0012f, 1f) == Aquaplaning.Lift(.002f, 240f, 40f, 1f * .2f * .006f, 1f));
        // Un pneu pluie usé perd son drainage : sculpture nulle, même portance qu'un slick.
        e.Is("sculpture usée = slick", Aquaplaning.EffectiveDepth(.002f, 1f, .2f, 0f) == .002f);
        e.Verify();
    }

    /// <summary>SU2 : h_eff croissant avec le film, eau nulle égale au sec, de la portance nulle à la portance hydrodynamique continue.</summary>
    internal static void SU2()
    {
        PhysiqueAnalytique.Ecarts e = new("SU2 production");
        float previous = -1f, previousLift = -1f;
        foreach (float h in new[] { 0f, .0005f, .001f, .002f, .003f })
        {
            float heff = Aquaplaning.EffectiveDepth(h, 1f, .2f, .006f);
            e.Is($"h_eff croissant à {h * 1e3:F1} mm", heff >= previous);
            previous = heff;
            float lift = Aquaplaning.Lift(h, 240f, 60f, 1f * .2f * .006f, 1f);
            e.Is($"portance croissante à {h * 1e3:F1} mm", lift >= previousLift);
            previousLift = lift;
        }
        e.Near("h_eff à film nul (m)", Aquaplaning.EffectiveDepth(0f, 1f, .2f, .006f), 0, 1e-12);
        e.Is("film nul : portance nulle au bit près", Aquaplaning.Lift(0f, 240f, 80f, .0012f, 1f) == 0f);
        e.Near("adhérence à λ_h = 1", Aquaplaning.GripFactor(1f), .15, 1e-6);
        // Continuité en vitesse : aucune marche de portance entre deux vitesses voisines.
        float worst = 0f, last = Aquaplaning.Lift(.003f, 240f, 0f, 0f, 1f);
        for (float v = .1f; v <= 80f; v += .1f)
        {
            float l = Aquaplaning.Lift(.003f, 240f, v, 0f, 1f);
            worst = MathF.Max(worst, MathF.Abs(l - last));
            last = l;
        }
        e.Is($"portance continue en vitesse (saut max {worst:F4})", worst < .02f);
        // Restitution d'adhérence en sortie : la portance retombe à 0 quand l'eau disparaît.
        e.Is("restitution : λ = 0 et adhérence 1 sans eau", Aquaplaning.GripFactor(Aquaplaning.Lift(0f, 240f, 60f, 0f, 1f)) == 1f);
        e.Verify();
    }

    /// <summary>P6 : Janosi–Hanamoto, Bekker et traînée de compactage de la production (sable sec de Wong).</summary>
    internal static void P6()
    {
        PhysiqueAnalytique.Ecarts e = new("P6 production");
        const double kc = .99, kPhi = 1528.43, b = .3, n = 1.1, p = 100e3;
        double tau = SoilMechanics.Shear(1.04e3, 100e3, 28 * Math.PI / 180, .05, .025);
        double z = SoilMechanics.Sinkage(p, kc * 1e3, kPhi * 1e3, b, n);
        e.Near("τ (kPa)", tau / 1e3, 46.87, 1e-3);
        e.Near("z (mm)", z * 1e3, 83.7, 1e-3);
        e.Near("traînée de compactage (N)", SoilMechanics.CompactionDrag(p, b, z, n), 1195, 1e-3);
        e.Near("cisaillement nul sans déplacement", SoilMechanics.Shear(1.04e3, 100e3, .5, 0, .025), 0, 1e-12);
        e.Near("enfoncement nul sans charge", SoilMechanics.Sinkage(0, kc, kPhi, b, n), 0, 1e-12);
        // Dissipation : la traînée est un travail positif (p b z/(n+1) intégré de 0 à z), croissant avec l'enfoncement.
        e.Is("traînée croissante avec l'enfoncement", SoilMechanics.CompactionDrag(p, b, z * 1.2, n) > SoilMechanics.CompactionDrag(p, b, z, n));
        e.Verify();
    }

    /// <summary>Neige et glace du catalogue chargé : bornes de la littérature, croissance vers le froid, bornage hors plage.</summary>
    internal static void SnowIce()
    {
        PhysiqueAnalytique.Ecarts e = new("SU3 production");
        SurfaceCatalog catalog = SurfaceCatalog.Load(Path.Combine(AppContext.BaseDirectory, "surfaces", "surfaces.json"));
        (double imin, double imax) = ParcAnalytique.IceNearZero;
        (double smin, double smax) = ParcAnalytique.Snow;
        float ice0 = catalog.Ice.TemperatureDependent.At(0f), snow0 = catalog.Snow.TemperatureDependent.At(0f);
        e.Is($"glace à 0 °C ({ice0:F2}) dans {imin:F2}..{imax:F2}", ice0 >= imin && ice0 <= imax);
        e.Is($"neige à 0 °C ({snow0:F2}) dans {smin:F2}..{smax:F2}", snow0 >= smin && snow0 <= smax);
        e.Is("glace croissante vers le froid", catalog.Ice.TemperatureDependent.At(-10f) > ice0 && catalog.Ice.TemperatureDependent.At(-10f) < catalog.Ice.TemperatureDependent.At(-20f) + 1e-6f);
        e.Is("neige croissante vers le froid", catalog.Snow.TemperatureDependent.At(-8f) > snow0);
        e.Is("bornée au-delà de la fusion et du froid", catalog.Ice.TemperatureDependent.At(15f) == ice0 && catalog.Ice.TemperatureDependent.At(-60f) == catalog.Ice.TemperatureDependent.At(-20f));
        e.Is("neige et glace distinctes", Math.Abs(snow0 - ice0) > .02f);
        e.Verify();
    }
}
