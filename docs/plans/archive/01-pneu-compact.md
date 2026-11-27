# Chantier « pneu compact » — plan par lots

## Objectif

Rapprocher le modèle de pneu d'un ressenti « physique pure » (façon rFactor 2) sans données de manufacturier : peu de paramètres, tous traçables vers une source publique ou une règle de la théorie des brosses, et calés sur des comportements mesurables. Ce plan couvre la première vague, exécutable par Haiku (H1 à H3). La suite (S1 à S5) est dans [06-pneu-physique.md](../06-pneu-physique.md).

## Bilan (2026-11-27)

- Livré : champ `peakSlipAngleLoadExponent` (0 par défaut, comportement inchangé), `TireLoadScaling`, scénario « angle de saturation selon la charge (Porsche 992) », `tools/tire_sheet.py` et la fiche `tools/tire_sheets/porsche_992_gt3r_dry.json`, documentation.
- **Exposant Porsche retenu : 0.** À 0,3, trois scénarios FFB échouent (valeurs 0 → 0,3) :
  - « couple FFB en virage lent sur asphalte sec » : couple limite / pic 0,83 → 1,00 (seuil < 0,92), chasse à la limite 1,7 → 16,3 mm ;
  - « le couple et la saturation de l’avant annoncent le sous-virage sur sec » : baisse de 20 % du couple 2 078 ms avant le pic d’effort avant → aucune ;
  - « composantes cohérentes entre 400 et 4 000 Hz » : saturation avant 31,4/34,9 → 27,1/32,4 N·m (écart toléré ≈ 3,6 ; l’écart à 0 est déjà à 97 % de la tolérance, fragilité préexistante).
  - Cause : le pneu avant extérieur, plus chargé, sature plus tard ; l’allègement du volant avant la limite disparaît. Réactiver l’exposant demande de revoir la chasse (croissance avec la charge, forme de décroissance) en même temps : à traiter avec S5.
- Corrigé en revue : le scénario vérifie aussi l’absence d’allocation de `ScaleForLoad` et que le solveur applique l’exposant (départ braqué différent de la référence) ; replis 0,7 / 4 m/s de l’outil alignés sur `BrushTireModel` ; charge nominale de la fiche documentée (avant, 3 100 N ; arrière 3 770 N).
- Reste : l’outil ne connaît qu’une charge nominale (une fiche par essieu viendra avec S1).

## Prompt de lancement (Haiku, à coller dans une nouvelle session)

> Lis `docs/plans/archive/01-pneu-compact.md` et exécute les lots H1, H2 puis H3, dans l'ordre, toi-même (pas de sous-agent). Respecte les « Règles communes » et les contrats figés à la lettre. N'ouvre que les fichiers et plages cités ; cherche avec grep avant de lire. Ne commite rien. Termine par le compte rendu demandé en H3.

## Prompt de lancement (Sonnet coordinateur, à coller dans une nouvelle session)

> Tu coordonnes le chantier `docs/plans/archive/01-pneu-compact.md` (lots H1 à H3). Lis d'abord ce plan en entier, puis `CLAUDE.md`. Tu ne codes pas toi-même : tu délègues à des sous-agents **haiku**, tu relis et tu valides. Ne pas faire les lots S1 à S5.
>
> **Vague 1, en parallèle (deux agents haiku, même arbre de travail, sans worktree : leurs fichiers sont disjoints).**
> - Agent H1 : « Lis `docs/plans/archive/01-pneu-compact.md`, sections Règles communes, Contrats figés et H1. Exécute H1 uniquement. Ne touche ni `tools/` ni la documentation. Tu es le seul à lancer `dotnet`. Rends un compte rendu de 10 lignes au plus : fichiers modifiés, exposant retenu pour la Porsche, lignes FAIL éventuelles, appels `LateralSlope`/`Evaluate` laissés hors des boucles. »
> - Agent H2 : « Lis `docs/plans/archive/01-pneu-compact.md`, sections Règles communes, Contrats figés et H2. Exécute H2 uniquement, en Python standard. Ne lance pas `dotnet` et ne modifie aucun fichier sous `src/`. Mets `peakSlipAngleLoadExponent` = 0.3 dans la fiche Porsche ; un écart `--check` sur ce seul champ est attendu tant que H1 n'a pas fini. Rends un compte rendu de 10 lignes au plus : fichiers créés, résumé Cα et angles des pics à charge 1 et 2, résultat de `--check`. »
>
> **Revue après la vague 1 (toi).**
> - `git diff --stat`, puis seulement le diff des fichiers de H1.
> - Vérifier : les deux boucles de `ComputeTireForces` passent par `TireLoadScaling.ScaleForLoad` ; la plage est contrôlée dans `HasValidTireResponse` ; le champ est recopié dans `ToSpec()` et dans le repli de `ConfigureSurfaceProfiles` ; aucun seuil existant n'est modifié ; aucune allocation dans le pas.
> - Aligner l'exposant de la fiche Porsche sur la valeur retenue par H1, puis relancer `python -I tools/tire_sheet.py tools/tire_sheets/porsche_992_gt3r_dry.json --check src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` jusqu'à n'avoir aucun écart.
> - Corriger un défaut toi-même seulement s'il tient en quelques lignes ; sinon, renvoyer à l'agent concerné (SendMessage) un correctif précis.
>
> **Vague 2 (un agent haiku).** Agent H3 : « Lis `docs/plans/archive/01-pneu-compact.md`, sections Règles communes et H3. Exécute seulement H3.1 (documentation), avec ces faits : <exposant retenu, résumé de l'outil, nom du scénario>. Ne lance aucune validation. Rends la liste des sections modifiées. »
>
> **Fin (toi).** Lancer la validation complète H3.2 une seule fois, en ne lisant que les lignes `FAIL|error` du journal. Diagnostiquer un échec avant de conclure ; s'il touche un fichier hors chantier, le signaler comme probablement préexistant. Ne rien commiter.
>
> **Compte rendu final** (bref, en français) : fichiers modifiés, exposant retenu, chiffres de l'outil, contrôles et résultats, défauts corrigés en revue, essais à faire sur la Moza R12.

## Règles communes

- Respecter `CLAUDE.md` et `AGENTS.md`. Ne pas parcourir `artifacts/`, `bin/`, `obj/`, `fmod/`, `Godot_exe/`.
- L'arbre de travail contient déjà des modifications sans rapport (README de la physique, README du headless, contrôles, FFB…). Ne pas les annuler, ne pas utiliser `git stash`, `git checkout --` ni `git reset`. **Aucun commit** : l'utilisateur committera.
- Modifications ciblées avec Edit. Pas de réécriture de fichier entier, pas de reformatage.
- Comportement par défaut **inchangé** : un champ absent ou nul redonne exactement le résultat actuel.
- Ne modifier aucun seuil ni aucune assertion existants. Si un scénario existant échoue, revenir à la valeur neutre du paramètre concerné, relancer et rapporter la ligne `FAIL` sans chercher plus loin.
- Pendant l'itération : `dotnet build src/RacingGame.Physics.Headless -c Release -v q`, puis la suite headless (commande en H1.6). Ne relancer que si quelque chose a changé.
- Filtrer les sorties : `| Select-String 'error|FAIL|PASS'` ou équivalent. Ne jamais afficher un journal entier.

## Contrats figés

- `SurfacePhysicsProfile.PeakSlipAngleLoadExponent` (`float`, propriété `init`) : exposant sans unité, plage valide [0 ; 1], **0 par défaut** (comportement actuel).
- `public static class TireLoadScaling` (namespace `RacingGame.Physics`, fichier `src/RacingGame.Physics/TireLoadScaling.cs`) avec :
  ```csharp
  /// α* effectif = α*0 · clamp(Fz/Fz0, 0.2, 3)^exposant, borné à 1.2 rad. Exposant 0 : profil renvoyé tel quel.
  public static SurfacePhysicsProfile ScaleForLoad(in SurfacePhysicsProfile profile, float relativeLoad)
  ```
  Sans allocation (copie de struct via `with`).
- Clé du manifeste : `physics.surfaces.<surface>.peakSlipAngleLoadExponent` (nombre, 0 à 1, facultatif).
- Fiche de pneu : format JSON décrit en H2. Outil : `tools/tire_sheet.py`, Python standard sans dépendance.

## Prompt 01 — H1 : angle de saturation dépendant de la charge (code physique) — Fait

Effet attendu : sur un vrai pneu, l'angle où l'empreinte glisse entièrement (α\*) augmente avec la charge. La raideur de dérive croît donc moins vite que la charge, et le volant s'alourdit moins linéairement pendant les transferts de charge. Avec un exposant 0, rien ne change.

1. `src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs` : ajouter la propriété `PeakSlipAngleLoadExponent` (commentaire `///` d'une ligne) après `SlidingVelocityScaleMps`. Ajouter `&& PeakSlipAngleLoadExponent is >= 0f and <= 1f` à `HasValidTireResponse`.
2. `src/RacingGame.Physics/Configuration/VehicleConfigLoader.cs`, classe `SurfaceProfileConfiguration` : ajouter la propriété `PeakSlipAngleLoadExponent` et la recopier dans le bloc d'initialisation de `ToSpec()`.
3. `src/RacingGame.Physics/VehicleSimulator.Tires.cs`, méthode `ConfigureSurfaceProfiles` : dans le bloc de repli `new SurfacePhysicsProfile(...) { ... }`, recopier `PeakSlipAngleLoadExponent = profile.PeakSlipAngleLoadExponent`.
4. Créer `src/RacingGame.Physics/TireLoadScaling.cs` selon le contrat figé.
5. `VehicleSimulator.Tires.cs`, méthode `ComputeTireForces` : il y a deux boucles `for (int i = 0; i < patch.Length; i++)` qui lisent `SurfacePhysicsProfile profile = _surfaceProfiles[i];`. La première calcule `cornering` et `longitudinalSlope`, la seconde appelle `_tireForceModel.Evaluate`. Dans **les deux**, remplacer la ligne par `SurfacePhysicsProfile profile = TireLoadScaling.ScaleForLoad(_surfaceProfiles[i], relativeLoad);` (`relativeLoad` est déjà calculé avant la première boucle). Chercher ensuite `_surfaceProfiles[` dans tout `src/RacingGame.Physics`. S'il reste un appel à `LateralSlope` ou `Evaluate` hors de ces boucles, ne pas le modifier et le signaler dans le compte rendu.
6. Scénario : dans `src/RacingGame.Physics.Headless/TireBrushScenarios.cs`, ajouter `public static void LoadDependentSaturation(VehicleSpecs specs)`. Il part du profil `TarmacDry` de la Porsche avec `with { PeakSlipAngleLoadExponent = 0.3f }` et vérifie, en levant `InvalidOperationException` avec la valeur mesurée dans le message :
   - avec l'exposant 0 (profil d'origine), `ScaleForLoad(p, 2f)` renvoie le même `PeakSlipAngleRadians` ;
   - avec 0,3 et une charge relative de 2, α\* vaut α\*0 · 2^0,3 à 1e-4 près ;
   - la pente initiale normalisée `BrushTireForceModel` / `LateralSlope` est plus faible à une charge relative de 2 qu'à 1 ;
   - à une charge relative de 2, sur un balayage de 0 à 15°, l'angle du pic de Mz (`TrailShape × Fy`, comme dans `Curves`) reste inférieur à celui du pic de Fy.

   Afficher une ligne de résultats (α\* à 0,5 / 1 / 2, angles des pics). Enregistrer dans `Program.cs` juste après le `Run("courbes du modèle de pneu à brosses …")` :
   `Run("angle de saturation selon la charge (Porsche 992)", () => TireBrushScenarios.LoadDependentSaturation(LoadSpecs(porscheConfigPath)));`
   Commande de la suite : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles | Select-String 'FAIL|PASS'`.
7. Schéma `src/RacingGame.Client/vehicles/vehicle.schema.json` : après la propriété `peakSlipAngleDegrees` (vers la ligne 3773), ajouter `peakSlipAngleLoadExponent` au même style (`"type": "number"`, `"minimum": 0`, `"maximum": 1`, description en anglais : `"Exponent of the saturation slip angle growth with relative load, alpha* = alpha*0 (Fz/Fz0)^n. 0 keeps a constant angle."`). Vérifier avec `python -I tools/validate_vehicle_schema.py`.
8. Activation sur la Porsche : dans `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json`, `physics.surfaces.tarmacDry`, ajouter `"peakSlipAngleLoadExponent": 0.3` après `peakSlipAngleDegrees`. Lancer la suite headless. Si une ligne `FAIL` apparaît, remettre la valeur à 0 (en gardant le champ), relancer pour confirmer que l'échec disparaît, et rapporter les libellés en échec.

## Prompt 02 — H2 : fiche de pneu et générateur (`tools/tire_sheet.py`) — Fait

Effet attendu : un pneu se décrit par une fiche courte et sourcée. L'outil la transforme en bloc `surfaces.tarmacDry` et en courbes, ce qui permet de régler un composé sans toucher au solveur.

1. Format de fiche (`tools/tire_sheets/<nom>.json`) :
   ```json
   {
     "name": "porsche_992_gt3r_dry",
     "radiusMeters": 0.3475,
     "contactPatchHalfLengthMeters": 0.1,
     "nominalLoadNewtons": 3100,
     "mu": { "lateral": 2.2, "longitudinal": 1.85, "loadSensitivity": 0.15 },
     "lateral": { "peakSlipAngleDegrees": 8, "peakSlipAngleLoadExponent": 0.3,
                  "slidingGripFraction": 0.72, "relaxationLengthMeters": 0.27 },
     "longitudinal": { "brakePeakSlipRatio": 0.16, "lockedGripFraction": 0.73,
                       "tractionPeakSlipRatio": 0.15, "spinningGripFraction": 0.8, "slipStiffness": 25 },
     "slidingVelocityScaleMps": 5,
     "staticGripMultiplier": 1.1,
     "rollingResistance": 0.014,
     "trail": { "nominalMeters": 0.034, "loadExponent": 0.2, "decayExponent": 2.0, "slidingTrailFraction": -0.12 },
     "sources": { "mu": "calibration actuelle du jeu, confiance faible", "radiusMeters": "Porsche Motorsport, 30/68-18 et 31/71-18" }
   }
   ```
   Valeurs par défaut quand le champ manque : `trail.nominalMeters` = `contactPatchHalfLengthMeters / 3` (théorie des brosses, pression parabolique) ; `lateral.relaxationLengthMeters` = `0.78 × radiusMeters` ; `peakSlipAngleLoadExponent` = 0 ; `nominalLoadNewtons` = 3100. Toute clé de `sources` est libre.
2. Correspondance avec le manifeste (`physics.surfaces.tarmacDry`) : `lateralGrip`, `longitudinalGrip`, `loadSensitivity`, `peakSlipAngleDegrees`, `peakSlipAngleLoadExponent`, `lateralSlidingGripFraction`, `lateralRelaxationLengthMeters`, `brakeSlip{peakSlipRatio, lockedGripFraction}`, `tractionSlip{peakSlipRatio, spinningGripFraction}`, `longitudinalSlipStiffness`, `slidingVelocityScaleMps`, `staticGripMultiplier`, `rollingResistance`, `pneumaticTrail{nominalMeters, loadExponent, decayExponent, slidingTrailFraction}`.
3. Commandes :
   - `python -I tools/tire_sheet.py <fiche.json>` : affiche le fragment JSON du manifeste, puis un résumé pour des charges relatives de 0,5, 1 et 2 : Cα (N/°), pic de Fy (N) et son angle, pic de Mz (N·m) et son angle. Écrit `artifacts/tire-sheet/<name>.csv` avec les colonnes `rel_load,alpha_deg,fy_n,mz_nm`, α de 0 à 15° par pas de 0,1°.
   - `--check <vehicle.json>` : compare le fragment au `physics.surfaces.tarmacDry` du manifeste, n'affiche que les écarts (tolérance 1e-6) et renvoie un code de sortie 1 s'il y en a.
4. Formules : reproduire **exactement** `src/RacingGame.Physics/BrushTireModel.cs` (lire tout le fichier, 63 lignes) pour Fy normalisé et `TrailShape`. La vitesse de glissement vaut `30 m/s × √(κ² + tan²α)` en dérive pure (κ = 0). Charge : `Fz = rel × Fz0`, `μ_eff = μ × max(rel, 0.05)^(−loadSensitivity)`, α\* effectif selon `TireLoadScaling` (H1). Mz suit `VehicleSimulator.Tires.cs` (chercher `Brush trail`) : `trail = nominalMeters × clamp(rel, 0.2, 3)^loadExponent × TrailShape(...)`, `Mz = trail × Fy`.
5. Créer `tools/tire_sheets/porsche_992_gt3r_dry.json` avec les valeurs actuelles du manifeste Porsche (exemple ci-dessus ; `peakSlipAngleLoadExponent` = valeur finalement retenue en H1.8). `python -I tools/tire_sheet.py tools/tire_sheets/porsche_992_gt3r_dry.json --check src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` doit sortir sans écart.
6. Ajouter à `tools/README.md` une ligne au tableau (au format des lignes existantes) pour `tire_sheet.py` et le dossier `tire_sheets/`.

## Prompt 03 — H3 : documentation, validation complète, compte rendu — Fait

1. Documentation par sections ciblées, sans réécrire :
   - `src/RacingGame.Physics/README.md`, section « Forces des pneus », puce « Saturation et glisse » : une phrase sur `peakSlipAngleLoadExponent` (rôle, sans unité, 0 par défaut, `α* = α*0 · clamp(Fz/Fz0, 0.2, 3)^n`).
   - `docs/tire-model.md`, section « Modèle d’efforts à brosses » : même paramètre ; section « Réglage de simulation » : un paragraphe sur la fiche de pneu et `tools/tire_sheet.py`, avec la règle `traînée₀ = a/3`.
   - `src/RacingGame.Physics.Headless/README.md`, section « Pneus, freinage et suspension » : une puce pour le scénario « angle de saturation selon la charge ».
   - `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/SPECIFICATIONS.md` : chercher `peakSlipAngle` ou la section pneus ; ajouter la valeur retenue et la mention « estimation, confiance faible ».
2. Validation complète, une seule fois :
   `cmd /c "powershell -NoProfile -ExecutionPolicy Bypass -File tools\verify.ps1 -GodotPath .\Godot_exe\Godot_v4.7.2-stable_mono_win64_console.exe > %TEMP%\rg_verify.log 2>&1"`
   puis `Select-String -Path $env:TEMP\rg_verify.log -Pattern 'FAIL|error' -Context 2,2`. Si un échec concerne un fichier non touché par ce chantier, le signaler comme probablement préexistant sans tenter de le corriger.
3. Compte rendu bref : fichiers modifiés, exposant retenu pour la Porsche (0,3 ou 0 et pourquoi), résumé de l'outil pour la Porsche (Cα et angles des pics à charge 1 et 2), contrôles exécutés et résultats, appels `LateralSlope`/`Evaluate` laissés hors des boucles s'il y en a, essais en jeu restant à faire (poids du volant pendant les transferts de charge, sur la Moza R12).

## Suite

Les lots S1 à S5 sont repris dans [06-pneu-physique.md](../06-pneu-physique.md).
