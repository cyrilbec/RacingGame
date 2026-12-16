using System.Reflection;
using RacingGame.Physics.Contracts;
using Xunit;

namespace RacingGame.Reference.Tests.Sensibilite;

/// <summary>
/// Sensibilité des références : une perturbation de 1 % d'un paramètre de véhicule doit faire dévier au moins une
/// course du catalogue de sa référence enregistrée (contrat-reference.md, « Sensibilité »).
/// </summary>
public sealed class SensibiliteTests
{
    private const float Facteur = 1.01f;

    public static TheoryData<string> Perturbations() => new() { "rigidite-laterale-pneus", "masse", "appui-aero" };

    [Theory]
    [MemberData(nameof(Perturbations))]
    public void Une_perturbation_de_un_pour_cent_devie_d_une_course(string nom)
    {
        Func<VehicleSpecs, VehicleSpecs> perturb = nom switch
        {
            "rigidite-laterale-pneus" => RigiditeLaterale,
            "masse" => Masse,
            "appui-aero" => Appui,
            _ => throw new ArgumentException(nom),
        };

        var sans = new List<string>();
        string premier = "";
        foreach (IReferenceCourse course in ReferenceCatalog.All)
        {
            string chemin = Path.Combine(AppContext.BaseDirectory, "Data", course.Id + ".rgref");
            var ecarts = ReferenceComparer.Compare(ReferenceFile.Read(chemin), course.Run(perturb));
            if (ecarts.Count > 0)
            {
                premier = ReferenceComparer.Format(course.Id, ecarts);
                break;
            }
            sans.Add(course.Id);
        }

        Assert.True(premier.Length > 0,
            $"sensibilité {nom} : aucune course ne dévie à ×{Facteur.ToString(System.Globalization.CultureInfo.InvariantCulture)} ({string.Join(", ", sans)})");
    }

    private static VehicleSpecs Masse(VehicleSpecs s)
    {
        s.MassKg *= Facteur;
        return s;
    }

    private static VehicleSpecs RigiditeLaterale(VehicleSpecs s)
    {
        if (s.PhysicsModel is { } modele)
        {
            s.PhysicsModel = new PhysicsModelSpecs
            {
                Revision = modele.Revision,
                Front = Essieu(modele.Front),
                Rear = Essieu(modele.Rear),
                SuspensionProducer = modele.SuspensionProducer,
            };
        }
        return s;
    }

    private static PhysicsModelAxleSpecs Essieu(PhysicsModelAxleSpecs source)
    {
        var copie = (PhysicsModelAxleSpecs)typeof(object)
            .GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(source, null)!;
        typeof(PhysicsModelAxleSpecs).GetProperty(nameof(PhysicsModelAxleSpecs.CarcassLateralStiffnessNPerM))!
            .SetValue(copie, source.CarcassLateralStiffnessNPerM * Facteur);
        return copie;
    }

    private static VehicleSpecs Appui(VehicleSpecs s)
    {
        if (s.Aerodynamics is not { } aero)
            return s;
        AeroMapSpec? carte = aero.AeroMap;
        if (carte is not null)
        {
            carte = carte with
            {
                Cells = carte.Cells.Select(ligne => ligne
                    .Select(c => c with { DownforceCoefficient = c.DownforceCoefficient * Facteur }).ToArray()).ToArray(),
            };
        }
        s.Aerodynamics = aero with
        {
            AeroMap = carte,
            Elements = aero.Elements.Select(e => e with { DownforceCoefficient = e.DownforceCoefficient * Facteur }).ToArray(),
        };
        return s;
    }
}
