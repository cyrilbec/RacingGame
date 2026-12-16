using RacingGame.Physics;
using System.Numerics;
using System.Reflection;
using RacingGame.Host;
using RacingGame.Physics.Configuration;
using RacingGame.Physics.Dashboard;
using RacingGame.Physics.Presentation;

namespace RacingGame.Host.Tests;

/// <summary>
/// Équivalence de la configuration et du tableau de bord : <see cref="WipersInfo"/> et <see cref="DashboardDisplayInfo"/>
/// égalent les sections du manifeste de la Porsche 992 GT3 R et de l'AMG GT3 (valeurs relevées avant migration, puis figées) ; les noms de sources
/// jumellent <see cref="DashboardSource"/> et <see cref="DashboardSourceId"/> par réflexion ; les essuie-glaces résolus par l'hôte
/// égalent <see cref="VehicleWipersConfiguration.ToSpecs"/> plus les repères du modèle ; <see cref="WiperRehearsal"/> égale
/// <see cref="WiperSystem"/> et <see cref="WiperDynamics"/> au bit près.
/// </summary>
internal static class FrontiereConfigurationScenarios
{
    public static void Verify(string porschePath, string amgPath)
    {
        VerifyNames(typeof(DashboardSource), typeof(DashboardSourceId));

        VehiclePackageDefinition porsche = VehicleConfigLoader.LoadPackage(porschePath);
        VehiclePackageDefinition amg = VehicleConfigLoader.LoadPackage(amgPath);

        // Valeurs relevées sur le manifeste d'avant migration (vehicle.json) puis figées.
        WipersInfo porscheWipers = VehicleConfigurationInfo.Wipers(porsche.Visual.Wipers)!;
        Require(porscheWipers.MotorMarker == "WiperMotor" && porscheWipers.Blades.Count == 1, "Porsche : moteur ou nombre de lames");
        Require(porscheWipers.Blades[0] == new WiperBladeInfo("Asset/WIPER_329", "WiperPivot", -160f, 80f, 90f, 0.57f), "Porsche : lame");
        WipersInfo amgWipers = VehicleConfigurationInfo.Wipers(amg.Visual.Wipers)!;
        Require(amgWipers.Blades.Count == 2 && amgWipers.Blades[0] == new WiperBladeInfo("Asset/Body/WiperLeft", "WiperPivot", -75f, 0f, 0f, 0.6f)
            && amgWipers.Blades[1] == new WiperBladeInfo("Asset/Body/WiperRight", "WiperPivot2", -55f, 0f, 0f, 0.5f), "AMG : lames");
        (DashboardDisplayInfo? noMain, DashboardDisplayInfo? noTimer) = VehicleConfigurationInfo.Displays(null, null);
        Require(VehicleConfigurationInfo.Wipers(null) is null && noMain is null && noTimer is null, "sections absentes");

        (DashboardDisplayInfo? gt3Main, DashboardDisplayInfo? gt3Timer) = VehicleConfigurationInfo.Displays(porsche);
        DashboardDisplayInfo gt3 = gt3Main!;
        Require(gt3.Node == "Asset/COCKPIT_HR_185/DISPLAY_243" && gt3.WidthPixels == 1024 && gt3.HeightPixels == 390
            && !gt3.UvTransposed && gt3.FirstPage == "race1" && gt3.Pages.SequenceEqual(["race1", "race2", "qual"])
            && gt3.UvOrigin.SequenceEqual([0f, 1.885f]) && gt3.UvSize.SequenceEqual([1f, -0.76f]), "Porsche : écran");
        DashboardDisplayInfo timer = gt3Timer!;
        Require(timer.UvTransposed && timer.WidthPixels == 512 && timer.HeightPixels == 130
            && timer.Pages.SequenceEqual(["timer"]) && timer.FirstPage is null
            && timer.PageLayouts[0].Elements.Any(e => e.Kind == DashboardPrimitiveKind.Text && e.Font == DashboardFont.SevenSegment), "Porsche : chrono (page, sept segments)");
        DashboardDisplayInfo amgDisplay = VehicleConfigurationInfo.Displays(amg).Main!;
        Require(amgDisplay.HeightPixels == 776 && amgDisplay.FirstPage == "drive"
            && amgDisplay.Pages.SequenceEqual(["drive", "tyres", "timing"]), "AMG : écran");

        int screens = 0;
        foreach (VehiclePackageDefinition vehicle in new[] { porsche, amg })
        {
            (DashboardDisplayInfo? main, DashboardDisplayInfo? lapTimer) = VehicleConfigurationInfo.Displays(vehicle);
            VerifyDisplay(vehicle.DashboardDisplay!, main!);
            VerifyDisplay(vehicle.LapTimerDisplay!, lapTimer!);
            VerifySlots(main!, lapTimer!);
            VerifySpecs(vehicle.Visual.Wipers!);
            screens += 2;
        }
        VerifyRehearsal(amg.Visual.Wipers!);
        Console.WriteLine($"  configuration : {porscheWipers.Blades.Count + amgWipers.Blades.Count} lames, {screens} écrans, essuie-glaces joués égaux au bit près");
    }

    private static void VerifyNames(Type physics, Type twin)
    {
        FieldInfo[] source = physics.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(string)).ToArray();
        FieldInfo[] mirror = twin.GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.IsLiteral && f.FieldType == typeof(string)).ToArray();
        Require(source.Length == mirror.Length, $"{twin.Name} : {mirror.Length} constantes au lieu de {source.Length}");
        foreach (FieldInfo field in source)
        {
            FieldInfo? other = twin.GetField(field.Name);
            Require(other is not null && (string?)other.GetRawConstantValue() == (string?)field.GetRawConstantValue(), $"{twin.Name}.{field.Name} différent");
        }
    }

    private static void VerifyDisplay(DashboardDisplayConfiguration source, DashboardDisplayInfo twin)
    {
        Require(twin.Node == source.Node && twin.WidthPixels == source.WidthPixels && twin.HeightPixels == source.HeightPixels
            && twin.UvOrigin.SequenceEqual(source.UvOrigin) && twin.UvSize.SequenceEqual(source.UvSize) && twin.UvTransposed == source.UvTransposed
            && twin.Pages.SequenceEqual(source.PageIds) && twin.FirstPage == source.FirstPage && twin.FontFile == source.FontFile
            && twin.PageLayouts.Select(p => p.Id).SequenceEqual(source.PageIds), $"écran {source.Node}");
    }

    /// <summary>Créneaux : dans <see cref="DashElements.MaxElements"/>, distincts entre calques d'un écran et entre écrans ; les pages partagent la plage après les calques.</summary>
    private static void VerifySlots(DashboardDisplayInfo main, DashboardDisplayInfo lapTimer)
    {
        HashSet<int> used = [];
        foreach (DashboardDisplayInfo screen in new[] { main, lapTimer })
        {
            HashSet<int> layers = [.. screen.Layers.Select(e => e.Slot)];
            Require(layers.Count == screen.Layers.Count, $"écran {screen.Node} : créneaux de calques en double");
            HashSet<int> screenSlots = [.. layers];
            foreach (DashboardPageInfo page in screen.PageLayouts)
            {
                HashSet<int> slots = [.. page.Elements.Select(e => e.Slot)];
                Require(slots.Count == page.Elements.Count && !slots.Overlaps(layers), $"écran {screen.Node}, page {page.Id} : créneaux en double");
                screenSlots.UnionWith(slots);
            }
            Require(screenSlots.All(s => s is >= 0 and < DashElements.MaxElements) && !screenSlots.Overlaps(used), $"écran {screen.Node} : créneaux hors bornes ou partagés");
            used.UnionWith(screenSlots);
        }
    }

    private static void VerifySpecs(VehicleWipersConfiguration config)
    {
        WiperSpecs reference = config.ToSpecs();
        WiperGeometry geometry = Geometry(reference.Blades.Count);
        WiperSpecs resolved = VehicleConfigurationInfo.ResolveSpecs(config, geometry);
        Require(resolved.Motor == reference.Motor && resolved.Friction == reference.Friction && resolved.Dynamics == reference.Dynamics
            && resolved.DrivenYawFactor == reference.DrivenYawFactor && resolved.MotorBodyMeters == geometry.MotorBodyMeters, "spécifications : moteur, friction ou dynamique");
        for (int i = 0; i < reference.Blades.Count; i++)
            Require(resolved.Blades[i] == reference.Blades[i] with { GlassFromBody = geometry.Blades[i].GlassFromBody, PivotBodyMeters = geometry.Blades[i].PivotBodyMeters },
                $"spécifications : lame {i}");
        try
        {
            VehicleConfigurationInfo.ResolveSpecs(config, Geometry(reference.Blades.Count + 1));
            Require(false, "un nombre de lames différent doit échouer");
        }
        catch (InvalidOperationException) { }
    }

    private static void VerifyRehearsal(VehicleWipersConfiguration config)
    {
        WiperSpecs specs = VehicleConfigurationInfo.ResolveSpecs(config, Geometry(config.Blades.Count));
        WiperRehearsal rehearsal = new(specs);
        WiperSystem reference = new(specs);
        Vector3 gravity = new(0f, 0f, 9.80665f);
        for (int step = 0; step < 1200; step++)
        {
            WiperMode mode = step < 800 ? (WiperMode)(1 + step / 300) : WiperMode.Off;
            rehearsal.Step(1f / 400f, (int)mode, step == 0, Vector3.Zero, gravity);
            reference.Step(1f / 400f, mode, step == 0, Vector3.Zero, gravity);
            WipersView view = rehearsal.View();
            WiperPresentation expected = reference.Presentation();
            Require(view.BladeCount == expected.BladeCount && rehearsal.IsParked == reference.IsParked, $"pas {step} : lames ou parking");
            for (int b = 0; b < 4; b++)
                Require(Bits(view.YawRad[b]) == Bits(expected.YawRad[b]) && Bits(view.DriveAnglesRad[b]) == Bits(expected.DriveAnglesRad[b])
                    && Bits(view.LiftRad[b]) == Bits(expected.LiftRad[b]), $"pas {step}, lame {b} : angles");
            for (int b = 0; b < view.BladeCount; b++)
                Require(Bits(rehearsal.DriveAngleRad(b)) == Bits(reference.Blade(b).DriveAngleRad), $"pas {step}, lame {b} : angle mené");
        }
        WiperDynamics dynamics = new(specs.Dynamics);
        Vector3 air = new(25f, 0f, 3f), force = new(2f, 1f, 9.8f);
        for (int i = 0; i < 240; i++) dynamics.Step(1f / 120f, air, force);
        WipersView settled = default;
        for (int i = 0; i < 240; i++) settled = rehearsal.StepPassive(1f / 120f, air, force);
        Require(Bits(settled.YawRad.X) == Bits(dynamics.YawRad) && Bits(settled.LiftRad.X) == Bits(dynamics.LiftRad) && settled.BladeCount == 1, "dynamique passive");
    }

    private static WiperGeometry Geometry(int blades) => new(
        [.. Enumerable.Range(0, blades).Select(i => new WiperBladeGeometry(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, 0.3f * (i + 1)), new Vector3(0.5f + i, -0.2f * i, 1.1f)))],
        new Vector3(0.4f, 0.1f, 1.0f));

    private static int Bits(float value) => BitConverter.SingleToInt32Bits(value);

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
