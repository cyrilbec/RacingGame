# Contrat — banc de calibrage réel

Lu par les prompts 02, 03, 05, 11. Signatures figées ; un prompt peut ajouter un membre, pas en renommer. `<véhicule>` = nom du dossier (`2024_porsche_992_gt3_r`, `mercedes_amg_gt3`, `porsche_992_gt3_cup`).

## Commun

- Cadence : `Hz = 1000`, `Dt = 1f / Hz` (`SimulationRate.DefaultFrequencyHz` ; constante recopiée si `RacingGame.Physics.Headless` ne référence pas `RacingGame.Session`). Jamais 400 Hz.
- Route plate : celle de `WetGripScenarios.Road()` / `Water()` / `Frozen` (`WetGripScenarios.cs` ~l.30-45), recopiée dans `CalibrationBenchSetup` (nouvelle classe, `CalibrationBench.Setup.cs`). `TrackWaterState? water` nul = sec ; sinon `water.Fill(depthMeters)` après la mise en vitesse.
- `CalibrationBenchSetup.WetnessReferenceMeters` : `float?` statique, nul par défaut (réglage de `TrackWaterSettings`) ; non nul, il remplace `TrackWaterSettings.WetnessReferenceMeters` de l'eau du banc (`with { WetnessReferenceMeters = x }`). Posé seulement par `--wetness-ref-mm`.
- Composé : `int compound` (0 = slick, index du composé `wet` sinon), sélectionné comme dans `WetTireScenarios` (le sous-agent lit ce fichier pour ce seul point).
- Pneus : avant chaque manœuvre, 3 s en ligne droite à la vitesse d'essai ; pas de rampe de vitesse qui chauffe les pneus pendant la mesure (bruit de ±0,1 g relevé sur `CalibrationScenarios.Circle`).
- Repère ISO 8855, SI : virage à gauche, braquage `DriverInputs.SteeringWheelAngleRad` positif (centre du cercle en +Y, comme `WetGripScenarios.LateralPeak` ~l.116-127), lacet r > 0. `g = 9.80665`. a_y = force latérale totale / masse (formule de `LateralPeak` ~l.132-133).
- Braquage à la roue : δ = `SteeringWheelAngleRad / specs.SteeringRatio` (rad).
- Aides : celles du manifeste. `specs.Abs is null` (Cup) = voiture sans ABS, freinage au seuil ci-dessous. Aucune aide ajoutée par le banc.
- Fichiers neufs, 500 lignes au plus chacun ; ne pas faire grossir `CalibrationScenarios.cs`.

## `HandlingBench` (prompt 02, `HandlingBench.cs`)

- `public static UndersteerResult UndersteerConstantRadius(VehicleSpecs specs, float radiusMeters, int compound, TrackWaterState? water)` : vitesse croissante de 0,1 m/s², départ 8 m/s, suivi du cercle par le correcteur de `LateralPeak`. Arrêt quand l'écart radial dépasse 3 m ou que a_y baisse de 5 % sous son maximum.
- `public static UndersteerResult UndersteerConstantSpeed(VehicleSpecs specs, float speedMps, int compound, TrackWaterState? water)` : vitesse tenue par un PI sur les gaz, braquage volant croissant de 5 °/s ; même arrêt (hors écart radial).
- `record struct UndersteerResult(float GradientDegPerG, float FitR2, float PeakLateralG, int Samples)`.
  - Échantillon tous les 10 ms : x = a_y / g, y = (δ − L·r / v) en degrés, L = `specs.WheelbaseMeters`, v vitesse, r lacet.
  - K = pente des moindres carrés de y sur x, pour x ∈ [0,15 ; 0,60]·`PeakLateralG`.
  - Cas de référence de la formule (test unitaire dans le scénario du banc) : points (0,2 ; 0,30), (0,4 ; 0,50), (0,6 ; 0,70) → K = 1,000 °/g, R² = 1 à 1e-5 près.
- `public static StepSteerResult StepSteer(VehicleSpecs specs, float speedMps, float targetLateralG, int compound, TrackWaterState? water)` :
  - ligne droite à v pendant 3 s (PI sur les gaz), puis gaz figés à leur dernière valeur ;
  - braquage volant de 0 à δ_sw en 0,1 s (rampe linéaire), puis tenu 4 s ;
  - δ_sw : passe 1 avec δ_sw0 = i_s·L·a_cible / v² (i_s = `SteeringRatio`) ; passe 2 avec δ_sw0·a_cible / a_ss1 (une seule correction) ; seule la passe 2 est rendue ;
  - t0 = instant où le braquage atteint 50 % ; r_ss et a_ss = moyennes sur [t0 + 2,5 ; t0 + 3,5] s ;
  - T90 lacet = premier t − t0 où r ≥ 0,9·r_ss ; T90 a_y idem ; dépassement = (max r sur [t0 ; t0 + 3,5] − r_ss) / r_ss.
- `record struct StepSteerResult(float SteeringWheelRad, float SteadyYawRateRadps, float SteadyLateralG, float YawGainPerS, float YawT90S, float LateralT90S, float YawOvershoot)` ; `YawGainPerS = r_ss / SteeringWheelRad`.

## `WetCalibrationBench` (prompt 03, `WetCalibrationBench.cs`)

- `public static readonly float[] DepthsMeters = [0f, 1e-4f, 5e-4f, 1e-3f, 2.5e-3f]` (sec, H1, H2, H3, H4) ; `public static readonly float[] SpeedsKph = [80f, 150f, 220f]`.
- `public static float[] BrakingDecelG(VehicleSpecs specs, int compound, float depthMeters)` : décélération longitudinale moyenne (g) sur [v − 10 ; v + 10] km/h pour chaque v de `SpeedsKph`.
  - Avec ABS : une seule passe, mise en vitesse à 240 km/h sur le sec, `Fill(depth)`, `Brake = 1`.
  - Sans ABS (freinage au seuil) : une recherche par vitesse v. Passe à pédale constante p : mise en vitesse à v + 25 km/h sur le sec, `Fill(depth)`, `Brake = p` jusqu'à v − 15 km/h. « Blocage » = le plus petit `LongitudinalSlipRatio` des quatre roues reste < −0,5 pendant plus de 0,05 s d'affilée (critère de `CalibrationScenarios.Braking` ~l.206-208). Dichotomie sur p : bas = 0,2, haut = 1 ; si p = 1 ne bloque pas, résultat à p = 1 ; si p = 0,2 bloque, `float.NaN` ; sinon 6 itérations (milieu bloque → haut = milieu, sinon bas = milieu). Résultat = décélération de la passe à p = bas.
- `public static float BrakingDistanceMeters(VehicleSpecs specs, float fromKph)` : sec, slick, de `fromKph` à 0,3 m/s. Avec ABS : `Brake = 1`. Sans ABS : même dichotomie sur une pédale constante, blocage compté au-dessus de 3 m/s ; distance de la passe à p = bas.
- `public static float LateralPeakG(VehicleSpecs specs, int compound, float depthMeters, float speedKph)` = `HandlingBench.UndersteerConstantSpeed(...).PeakLateralG`.
- `public static WetTable Measure(VehicleSpecs specs)` : les deux composés × `DepthsMeters` × (`BrakingDecelG`, `LateralPeakG` à 80 km/h). `WetTable` expose `Ratio(compound, depthIndex, kind, speedIndex)` (kind : `Lateral` ou `Braking`), dénominateur = slick, sec, même vitesse.

## QSS à hauteur uniforme (prompt 03)

- `CalibrationQss.ImolaSeconds(VehicleSpecs specs, int compound, float depthMeters)` (`CalibrationQss.cs`) : enveloppe mesurée comme `CalibrationScenarios.MeasureEnvelope` mais sur la route plate avec `Fill(depth)` (surcharge ou paramètre optionnel, sans changer le résultat sec au bit), puis temps QSS d'Imola par le chemin de `LAP_QSS_ONLY` de `LapDriver`. Sec, slick : même valeur que `--lap` avec `LAP_QSS_ONLY=1` à 0,1 s près (écart dû à la cadence du banc admis et affiché).

## Mesure de chaque bande

| Bandes | Groupe | Mesure |
|---|---|---|
| D1, D6 | dry | `UndersteerConstantRadius(40 m, slick, sec)` : `PeakLateralG`, `GradientDegPerG` |
| D2, D7 | dry | `UndersteerConstantSpeed(150 km/h, slick, sec)` : idem |
| D3, D4 | dry | `BrakingDecelG(slick, 0)` à 220 et 80 km/h |
| D5 | dry | `BrakingDistanceMeters(200)` |
| D8, D9, D10 | dry | `StepSteer(100 km/h, 0,4 g, slick, sec)` : `YawT90S`, `YawOvershoot` × 100, `LateralT90S − YawT90S` |
| P2, C2 | dry | `CalibrationScenarios.Measure(specs).VmaxKph` (banc existant, cadence inchangée : régime établi) |
| W1 à W11, W15, W16 | wet | `WetCalibrationBench.Measure` ; « lat et frein » = les deux ratios dans la bande (deux lignes `REF`, suffixes `lat` et `frein`) |
| W14 | wet | `UndersteerConstantRadius(40 m, pluie, H3)` |
| P1, M1, C1, W12, W13 | qss | `CalibrationQss.ImolaSeconds` ; C1 charge aussi `2024_porsche_992_gt3_r` |

## Sorties

- CLI : `--calibrate-real <véhicule> [--group dry|wet|qss] [--wetness-ref-mm <x>]` affiche les lignes `REF` de `contrat-references.md` (rapport seul, code de retour 0). Sans `--group` : les trois groupes. Un groupe ne calcule que ses mesures. Dernière ligne : `DUREE <groupe> <secondes>` par groupe calculé.
- Scénario du banc (`Program.cs`, `Run("banc réel : <véhicule>", …)`, trois voitures) : formule de K, résultats finis, a_y sec slick décroissant strictement avec la hauteur, deux exécutions identiques au bit ; Cup : pédale au seuil du freinage sec à 80 km/h dans ]0,2 ; 1[ et aucun blocage de plus de 0,05 s dans la passe rendue.
- Scénarios des bandes (prompt 05) : `Run("calibrage réel : <véhicule> : <groupe>", …)`, un par groupe et par voiture, un `Require` par bande.
- Budget : `banc réel` et `calibrage réel` réunis, trois voitures, 300 s au plus dans la suite headless (mesuré au prompt 05).
