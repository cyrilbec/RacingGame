# Contrat — courses de référence : format, comparaison, enregistrement

Lu par les prompts 02, 03, 05, 06 et 09. Espace de noms `RacingGame.Harness.References`, dossier `src/RacingGame.Harness/References/`. Un prompt peut ajouter un membre, pas renommer.

## Types

```csharp
public sealed record ReferenceChannel(string Name, string Unit, double Abs, double Rel, double[] Values);
public sealed record ReferenceTrace(string Id, string Description, int Hz, int SampleHz, ReferenceChannel[] Channels);

public static class ReferenceFile {
    public static ReferenceTrace Read(string path);
    public static void Write(string path, ReferenceTrace trace);   // UTF-8 sans BOM, LF, culture invariante, "R"
    public static string Sha256(string path);                      // SHA-256 hexadécimal minuscule des octets du fichier
}

// Premier échantillon hors tolérance d'un canal ; Count = nombre d'échantillons hors tolérance de ce canal.
public sealed record ReferenceDeviation(string Channel, string Unit, int Sample, double TimeSeconds,
    double Actual, double Expected, double Tolerance, double Excess, int Count);

public static class ReferenceComparer {
    public static IReadOnlyList<ReferenceDeviation> Compare(ReferenceTrace expected, ReferenceTrace actual);
    public static string Format(string id, IReadOnlyList<ReferenceDeviation> deviations);
}

public interface IReferenceCourse {
    string Id { get; }
    ReferenceTrace Run(Func<VehicleSpecs, VehicleSpecs>? perturb = null);   // perturb : appliqué aux spécifications avant la construction du solveur
}
public static class ReferenceCatalog {
    public static IReadOnlyList<IReferenceCourse> All { get; }              // vide jusqu'au prompt 05
    public static IReferenceCourse Get(string id);
}

public sealed class ReferenceRecorder(string id, string description, int hz, int sampleHz = 20) {
    public void Sample(in VehicleState state, in PhysicsTelemetry telemetry, float roadWheelAngleRad);
    public void Extra(string name, string unit, double abs, double rel, double value);   // canal propre à une course, une valeur par échantillon
    public ReferenceTrace Build();
}
```

`hz` doit être multiple de `sampleHz`, sinon `ArgumentException`. La course appelle `Sample` au pas 0 (état après `Reset`) puis tous les `hz / sampleHz` pas.

## Grandeurs et tolérances par défaut

Convention : repère monde ISO 8855 (x avant, y gauche, z haut), unités SI. Tolérance d'un échantillon : `Abs + Rel × |attendu|`.

| Canal | Unité | Abs | Rel | Source |
|---|---|---|---|---|
| `x`, `y` | m | 0,05 | 0 | `VehicleState.PositionMeters` |
| `speed_mps` | m/s | 0,02 | 0,001 | norme de `LinearVelocityMps` |
| `yaw_rad` | rad | 0,002 | 0 | `atan2(f.Y, f.X)`, `f` = axe x de l'orientation dans le monde ; déroulé : `yaw[k] = yaw[k-1] + wrap(brut - yaw[k-1])`, `wrap` dans ]-π, π] |
| `yaw_rate_rps` | rad/s | 0,005 | 0,01 | `AngularVelocityRadPerSec.Z` |
| `rpm` | tr/min | 20 | 0,002 | `VehicleState.EngineRpm` |
| `gear` | – | 0 | 0 | `VehicleState.Gear` |
| `steer_rad` | rad | 0,002 | 0,01 | `roadWheelAngleRad` |
| `fz_fl`, `fz_fr`, `fz_rl`, `fz_rr` | N | 25 | 0,01 | `NormalLoadNewtons` des roues de `PhysicsTelemetry` |

## Comparaison

Pour chaque canal attendu, dans l'ordre du fichier : canal absent de `actual` → écart `Sample = -1`, `Count = 1` ; longueurs différentes → même chose ; sinon écart au premier échantillon où `|actual - expected| > tolérance` ou `actual` est NaN (`Excess = +∞`, sinon `|actual - expected| - tolérance`). `Hz` ou `SampleHz` différents → écart de canal `@hz`. Canal de `actual` absent de `expected` → écart de canal `+<nom>`.

`Format` : `"<id> : <n> canal(aux) hors tolérance"` puis, par écart, `"  <canal> à t=<t:0.###> s : obtenu <actual:G6> <unité>, attendu <expected:G6>, tolérance ±<tol:G3>, excès <excess:G3> (<count> échantillon(s))"`, culture invariante. Rien d'autre.

## Cas numériques (tests du prompt 02)

- Canal `speed_mps` (0,02 ; 0,001), attendu `[10,10,10]`. Obtenu identique : aucun écart. Obtenu `[10.029,10,10]` : aucun écart. Obtenu `[10.031,10,10]` : un écart, `Sample 0`, `Tolerance 0,03`, `Excess ≈ 0,001` (±1e-6), `Count 1`.
- Obtenu `[10,NaN,10]` : un écart, `Sample 1`, `Excess = +∞`. Obtenu de longueur 2 : un écart, `Sample = -1`. Canal absent : un écart, `Sample = -1`.
- Sur `SampleHz 20`, `Sample 30` : `TimeSeconds 1,5`. Texte attendu de `Format("x", …)` pour `[10,…,10.031]` à l'échantillon 30 : `"x : 1 canal(aux) hors tolérance\n  speed_mps à t=1.5 s : obtenu 10.031 m/s, attendu 10, tolérance ±0.03, excès 0.001 (1 échantillon(s))"`.
- `Write` puis `Read` : doubles égaux au bit ; sous `fr-FR` ou `tr-TR` les octets du fichier sont identiques à ceux de la culture invariante.

## Fichier `.rgref`

Texte : `rgref 1`, `id <id>`, `description <texte>`, `hz <n>`, `sample_hz <n>`, `samples <n>`, puis pour chaque canal une ligne `channel <nom> <unité> <abs> <rel>` suivie d'une ligne de `samples` valeurs séparées par une espace. Dossier : `tests/RacingGame.Reference.Tests/Data/<id>.rgref`.

## Enregistrement et journal

- Outil : `RacingGame.DevTools`, mode `--reference-record <id|all> --justification "<texte>"` (au moins 15 caractères, sinon code 2) : écrit chaque `.rgref`, ajoute au journal `tests/RacingGame.Reference.Tests/Data/journal.tsv` une ligne `date<TAB>id<TAB>sha256<TAB>justification` (en-tête `date  id  sha256  justification`). Enveloppe : `tools/references.ps1 -Record <id|all> -Justification <texte>`.
- Test `Journal` : pour chaque `.rgref` de `Data/`, la dernière ligne du journal pour son `id` porte `ReferenceFile.Sha256` du fichier ; sinon échec « référence modifiée hors commande ».
- Test `Course_conforme_a_sa_reference(id)` : `Compare(Read(Data/<id>.rgref), course.Run())` vide, sinon échec portant `Format`.
- Régénérer sans lire l'écart est interdit : le message de commit cite l'écart (canal, instant) et la justification.

## Sensibilité (prompt 09)

Perturbations de ×1,01 : rigidité latérale des pneus, masse du véhicule, coefficient d'appui aérodynamique. Pour chacune, au moins une course du catalogue doit avoir `Compare` non vide. Sinon : tolérances `Abs` et `Rel` de la course la plus proche divisées par 2 et référence réenregistrée (justification « sensibilité : <perturbation> ») ; deux fois au plus par perturbation, puis `Bloqué (échec : sensibilité <perturbation>)`.
