# Chantier « plats sur les pneus et ressenti au volant » — plan par prompts

## Objectif

Une roue bloquée qui glisse use toujours la même portion de bande. Sur une vraie voiture, cela creuse un plat qui revient au contact une fois par tour de roue. On le ressent comme un martèlement dans le volant et dans la caisse, dont la fréquence suit la vitesse (environ 20 Hz à 150 km/h pour la Porsche). Ce chantier ajoute ce phénomène **par la physique**, sans effet artificiel :

1. **Formation.** L'énergie de glissement déposée sous l'empreinte creuse un profil de matière enlevée tout autour de la roue. Seule la partie non uniforme de ce profil est conservée : l'usure uniforme reste gérée par le modèle d'usure existant.
2. **Contact.** Quand le plat passe sous l'empreinte, la déflexion du pneu diminue. La charge normale, le rayon sous charge et les efforts du pneu varient donc une fois par tour.
3. **Ressenti.** Cette variation de charge passe déjà dans la composante « route » du FFB (variation, au-dessus de 4 Hz, du moment de la force normale autour du pivot) et dans les vibrations de l'habitacle, qui suivent `SuspensionForceNewtons`. Le chantier mesure ce qui arrive réellement au volant. La seule correction de routage prévue (Prompt 04) dépend de cette mesure.

État au 2026-11-27 : [`TireSpatialState`](../../../src/RacingGame.Physics/TireSpatialState.cs) découpe chaque pneu en 3 bandes × 8 secteurs et y calcule une usure locale. Seule la moyenne de cette usure (`MeanWear`) agit sur l'adhérence, et rien ne lit l'usure dans la chaîne FFB. Avec un secteur de 45°, plus grand que l'empreinte (environ 33°), cette grille est trop grossière pour représenter un plat : le plat a donc son propre état.

## Prérequis

- L'arbre de travail de `chore/economie-tokens` contient des modifications du pneu non commitées (`TireLoadScaling`, fiches de pneu, déformation). Elles doivent être commitées ou fusionnées avant de commencer. Ce chantier part ensuite d'une branche `feature/plats-pneus` créée depuis `main`.
- Les commits intermédiaires sont autorisés à la fin de chaque prompt, sur cette branche et avec des chemins explicites.

## Prompt de lancement (à coller dans une nouvelle session)

> Lis `docs/plans/05-plats-pneus.md` : sections Objectif, Règles communes, Contrats figés, puis le premier prompt marqué `À faire`, et lui seul. Exécute-le toi-même, sans sous-agent. Quand il est terminé et validé, passe sa ligne de titre à `Fait`, commite les fichiers touchés en citant leurs chemins, puis arrête-toi avec le compte rendu demandé.

Modèle conseillé pour chaque prompt : indiqué dans son titre de section (haiku pour le mécanique, sonnet pour le reste).

## Règles communes

- Respecter `CLAUDE.md` et `AGENTS.md`. Ne lire que les fichiers et plages cités ; chercher avec grep avant d'ouvrir.
- **Comportement par défaut inchangé au bit près** : avec `flatSpotDepthMmPerMJ` absent ou nul, chaque état publié reste identique. Le scénario de replay bit à bit et toutes les assertions existantes doivent passer sans modification de seuil.
- **Aucune allocation dans le pas** : tableaux alloués une fois avec le simulateur, comme `TireSpatialState`. Pas de LINQ, pas de `new` dans `Step`.
- **Déterminisme** : pas d'aléatoire, pas d'horloge. L'état du plat est remis à zéro à chaque `Reset` du simulateur, au même endroit que `_tireSpatial.Reset`.
- Le résultat doit être le même à 400 et à 4 000 Hz (voir les tolérances dans chaque prompt). Tout échantillonnage du profil se fait en moyenne sur l'angle balayé pendant le pas : aucun échantillonnage ponctuel.
- Itération : `dotnet build src/RacingGame.Physics.Headless -c Release -v q`, puis seulement les scénarios concernés avec `$env:RG_ONLY="<fragment du libellé>"; dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles src/RacingGame.Client/vehicles | Select-String 'FAIL|PASS|error'`. Fin de prompt : `./tools/verify-quick.ps1 -HeadlessOnly`. Le dernier prompt lance `./tools/verify-quick.ps1`.
- Si un scénario existant échoue, vérifier d'abord avec le paramètre à 0. S'il échoue encore, l'échec est préexistant : le signaler sans le corriger.
- Compte rendu de 5 lignes au plus : fichiers touchés, chiffres mesurés, contrôles et résultats, écarts au plan.

## Contrats figés

### Paramètres (`TireModelSettings`, par essieu)

Propriétés `init` facultatives, sur le modèle de `NominalLoadNewtons` (absentes = 0) :

| Propriété C# / clé JSON (`physics.tires.frontModel` / `rearModel`) | Rôle | Unité | Plage | Défaut |
| --- | --- | --- | --- | --- |
| `FlatSpotDepthMmPerMJ` / `flatSpotDepthMmPerMJ` | Profondeur creusée par mégajoule de glissement déposé sur une même portion de bande | mm/MJ | 0 à 50 | 0 (aucun plat) |
| `FlatSpotMaxDepthMm` / `flatSpotMaxDepthMm` | Profondeur maximale d'un plat (épaisseur de gomme utile) | mm | 0, ou 0,2 à 8 | 0 |

`IsValid` accepte deux cas : les deux valeurs nulles, ou une profondeur par mégajoule > 0 avec un maximum compris entre 0,2 et 8. Valeurs de départ pour la Porsche, à calibrer au Prompt 05 : 3 mm/MJ et 3 mm.

### État (`src/RacingGame.Physics/TireFlatSpotState.cs`, créé par le Prompt 01)

```csharp
/// Profil circonférentiel de matière enlevée, 64 cases par roue, partie non uniforme seulement (minimum ramené à 0).
public sealed class TireFlatSpotState
{
    public const int Bins = 64;
    public void Reset();
    /// Dépose energyJ (≥ 0) sur l'intervalle matériel [fromRad, toRad] élargi de ±halfPatchRad, réparti au prorata du recouvrement de chaque case.
    /// Un intervalle élargi ≥ 2π ne crée aucun plat (dépôt uniforme) et ne fait rien.
    public void Deposit(int wheel, float fromRad, float toRad, float halfPatchRad, float energyJ, in TireModelSettings settings, float patchAreaM2);
    /// Écart moyen de rayon (m, ≥ 0 = rayon plus petit que la moyenne) sur [fromRad − halfPatchRad, toRad + halfPatchRad]. 0 si aucun plat.
    public float MeanDeficitMeters(int wheel, float fromRad, float toRad, float halfPatchRad);
    /// Profondeur du plat le plus marqué (max − min du profil), m.
    public float DepthMeters(int wheel);
}
```

- Convention d'angle : l'angle matériel au contact vaut `−angleRoue` (modulo 2π). Le dépôt et la lecture utilisent la même convention.
- `MeanDeficitMeters` lit une table de sommes cumulées du profil centré (profil − moyenne). Cette table n'est recalculée qu'après un dépôt qui a modifié le profil (drapeau). La lecture coûte donc O(1).
- Formule du dépôt : `profondeur ajoutée (m) = energyJ × FlatSpotDepthMmPerMJ × 1e-9 × (surface de référence / patchAreaM2)`. La surface de référence est 2 × `ContactPatchHalfLengthMeters` × `WidthMeters` de l'essieu, donc le dernier facteur vaut 1 pour la surface nominale. Le profil est ensuite borné à `FlatSpotMaxDepthMm`.

### Angle de roue (simulateur)

`private readonly float[] _wheelSpinAngle = new float[4]` et `_wheelSpinAnglePrevious`. L'angle est intégré juste après `_wheelAngularSpeed[wheel] = nextSpeed;` ([VehicleSimulator.cs](../../../src/RacingGame.Physics/VehicleSimulator.cs), vers la ligne 482) et ramené dans [0 ; 2π). L'intervalle balayé par un pas est `[−précédent, −courant]`, en déroulant le saut de 2π.

### Télémétrie

`WheelTelemetry` reçoit `FlatSpotDepthMeters` (profondeur du plat) et `FlatSpotDeficitMeters` (écart appliqué au pas). L'état publié reçoit `TireFlatSpotDepthMm` (`Vector4?`, Prompt 06).

## Prompt 01 — État du plat, paramètres et schéma (sonnet) — Fait

Effet attendu : le code et la configuration existent, mais rien n'est encore branché dans le solveur.

1. Créer `TireFlatSpotState` selon le contrat : tableaux `float[4 × Bins]` pour le profil et `float[4 × (Bins + 1)]` pour les sommes cumulées, plus un drapeau par roue. Le recouvrement d'un intervalle avec les cases doit gérer le passage par 0 et 2π.
2. `TireModelSettings` : ajouter les deux propriétés, un commentaire `///` d'une ligne chacune, et la règle de validité.
3. Schéma `src/RacingGame.Client/vehicles/vehicle.schema.json`, définition du modèle de pneu d'essieu (vers la ligne 3651) : ajouter les deux clés, facultatives, description en anglais. Corriger la phrase « All fields but nominalLoadNewtons are read » pour citer aussi les deux nouvelles clés. Vérifier avec `python -I tools/validate_vehicle_schema.py`.
4. Scénario `TireFlatSpotScenarios.State` (nouveau fichier `src/RacingGame.Physics.Headless/TireFlatSpotScenarios.cs`), enregistré après « température, pression, usure spatiale… ». Il vérifie :
   - un dépôt sur une roue fixe (intervalle nul, demi-empreinte 0,29 rad) creuse un plat centré, de profondeur conforme à la formule à 1 % près, et borné au maximum ;
   - un dépôt sur un tour complet ne crée aucun plat (profondeur < 1e-9 m) ;
   - 1 000 petits dépôts d'un tour entier découpés en pas de 0,36 rad (rotation par pas à 400 Hz et 50 m/s) puis en pas de 0,036 rad (4 000 Hz) donnent une profondeur < 2 % de celle d'un blocage de même énergie (aucun motif de battement) ;
   - `MeanDeficitMeters` vaut en moyenne 0 sur un tour, est maximal face au plat et passe sans saut par 0 et 2π ;
   - avec un taux nul, tout reste à 0 ;
   - `GC.GetAllocatedBytesForCurrentThread` ne varie pas pendant 10 000 appels ;
   - la validation refuse un taux de 60, un taux de 3 avec un maximum à 0, et un maximum de 9.
5. Ne pas toucher à `VehicleSimulator`.

## Prompt 02 — Formation du plat dans le solveur (sonnet) — Fait

Effet attendu : un blocage creuse un plat sur la roue bloquée. En roulant normalement, aucun plat n'apparaît.

1. Intégrer l'angle de roue selon le contrat. Remettre les angles et `TireFlatSpotState` à zéro au même endroit que `_tireSpatial.Reset` ([VehicleSimulator.cs](../../../src/RacingGame.Physics/VehicleSimulator.cs), vers la ligne 136).
2. Dans [VehicleSimulator.Tires.cs](../../../src/RacingGame.Physics/VehicleSimulator.Tires.cs), à côté de l'appel `_tireSpatial.Step(...)` avec contact (vers la ligne 377), appeler `Deposit`. L'énergie est `tireSlipHeating × dt`, sans `casingFlexHeating` : seule la puissance de glissement use la bande. L'intervalle est celui du pas, et la demi-empreinte vaut `ContactPatchHalfLengthMeters / WheelRadiusMeters`. Ne rien appeler si `FlatSpotDepthMmPerMJ == 0`. Hors contact, aucun dépôt.
3. Publier `FlatSpotDepthMeters` dans `WheelTelemetry`.
4. Scénario `TireFlatSpotScenarios.Lockup` (Porsche, piste plane des scénarios de freinage, ABS coupé avec `CockpitSelection { AbsLevel = 0 }` ou l'équivalent trouvé dans `AbsModulatorScenarios`), lancé avec `FlatSpotDepthMmPerMJ = 3` et `FlatSpotMaxDepthMm = 3` injectés par `with` :
   - un freinage à fond à 180 km/h pendant 0,8 s creuse un plat sur au moins une roue avant, entre 0,1 et 3 mm. Afficher la profondeur de chaque roue ;
   - le même parcours avec ABS (niveau par défaut) donne un plat au moins 5 fois moins profond ;
   - 60 s de virage stabilisé sans blocage donnent un plat < 0,02 mm ;
   - les profondeurs à 400 et à 4 000 Hz diffèrent de moins de 15 %.
5. Le plat n'agit pas encore sur le contact : toutes les autres sorties restent identiques au bit près. Le vérifier en comparant `VehicleState` pas à pas avec et sans le paramètre, sur 2 s de blocage.

## Prompt 03 — Effet du plat sur le contact (sonnet) — Fait

Effet attendu : une fois par tour de roue, la charge normale chute quand le plat passe sous l'empreinte, et le rayon sous charge varie avec elle. La masse non suspendue, déjà dynamique, et l'amortissement du pneu filtrent naturellement ce choc.

1. Dans `SampleWheel` ([VehicleSimulator.Suspension.cs](../../../src/RacingGame.Physics/VehicleSimulator.Suspension.cs), vers la ligne 75), branche à roue non suspendue dynamique seulement : soustraire de `deflection` `MeanDeficitMeters` lu sur l'intervalle du pas précédent. Faire cette soustraction avant le calcul de `armCompression` et de `normalLoad`, et garder `deflection` positive ou nulle. La branche historique sans roue non suspendue n'est pas modifiée ; le documenter. `TireDeflection` porte alors la valeur corrigée, et le rayon de la ligne 263 de `VehicleSimulator.cs` suit sans autre changement.
2. Si le taux est nul, ne rien lire : `deflection` reste identique au bit près.
3. Publier `FlatSpotDeficitMeters`.
4. Scénario `TireFlatSpotScenarios.RollingLoad`. On crée d'abord un plat par blocage (Prompt 02). Si le blocage n'est pas reproductible, on injecte un dépôt direct de 1 mm sur l'avant gauche. On roule ensuite tout droit à 150 km/h, à 400 puis à 4 000 Hz, et on mesure la charge normale de la roue sur 2 s :
   - la composante à la fréquence de roue `f = ω / 2π` (méthode de Goertzel) dépasse 10 fois celle de la roue opposée sans plat, et 10 fois celle du même parcours sans plat ;
   - le pic de cette composante tombe à moins de 5 % de `f` ;
   - l'amplitude crête de la variation de charge est comprise entre 0,2 et 1,2 × `TireRateNPerMeter` × profondeur. Afficher la valeur ;
   - l'écart d'amplitude entre 400 et 4 000 Hz est inférieur à 20 % ;
   - roue bloquée à l'arrêt sur son plat, la charge statique est stable (aucune oscillation), et la voiture reste posée.
5. Relancer les scénarios « vibreurs », « bosse » et « vibrations des roues » sans paramètre : ils doivent rester identiques. Avec le paramètre et sans blocage, ils doivent aussi rester identiques, puisque le profil est nul.

## Prompt 04 — Ressenti au volant (sonnet) — Fait

Effet attendu : un plat sur une roue avant se ressent comme une vibration à la fréquence de roue, dans la bande haute du FFB (non filtrée, réglée par `RoadGain`), et non dans la bande basse où l'avance `LowBandLeadSeconds` amplifierait d'environ 5 fois une composante de 20 à 30 Hz.

1. **Mesure d'abord.** Reprendre le parcours du Prompt 03 et mesurer, à la fréquence de roue, l'amplitude de `RoadNm` et celle de `AlignmentNm` dans `ForceFeedbackOutput`. Mesurer aussi la contribution de chaque moment de pivot publié dans `WheelTelemetry` (normal, longitudinal, latéral, auto-alignement). Afficher les quatre amplitudes au volant, c'est-à-dire multipliées par `WheelPerColumn`.
2. **Règle de décision.**
   - Si `AlignmentNm` porte moins de 30 % de l'amplitude totale à la fréquence de roue, ne rien changer au routage.
   - Sinon, ajouter à `SteeringCueSpecs` ([SteeringSpecs.cs](../../../src/RacingGame.Physics/Contracts/SteeringSpecs.cs)) `RoadLongitudinalShare`, sans unité, entre 0 et 1, défaut 0, clé `physics.steering.cues.roadLongitudinalShare`. Dans `BuildSteeringOutput` ([VehicleSimulator.SteeringCues.cs](../../../src/RacingGame.Physics/VehicleSimulator.SteeringCues.cs), ligne 99), le signal passé au passe-haut devient `vertical + share × (moments longitudinaux avant × WheelPerColumn)`. `AlignmentNm = pure − road` reste vrai.
   - Ne pas étendre au moment latéral sans une mesure qui le justifie : il porte le ressenti du braquage rapide.
3. Scénario `TireFlatSpotScenarios.SteeringCue`, sur le parcours du Prompt 03, à 4 000 Hz avec décimation par lots de 1 ms comme `PhysicsSession`. Si le paramètre de partage a été ajouté, le scénario utilise le réglage livré.
   - L'amplitude au volant à la fréquence de roue est ≥ 0,15 N·m pour un plat de 1 mm. Afficher la valeur et la part bande haute / bande basse.
   - Elle est nulle (< 0,005 N·m) sans plat.
   - Elle est 5 fois plus faible pour un plat sur une roue arrière : seule la caisse la transmet.
   - Faire passer `ForceFeedbackOutput` dans `ForceFeedbackProcessor` avec les réglages par défaut. La consigne ne dépasse jamais le plafond, et la composante à la fréquence de roue n'est pas amplifiée de plus de 1,5 fois par rapport à l'entrée.
4. Vérifier que la vibration de l'habitacle (`CabinVibrationScenarios`, signal `SuspensionForceNewtons`) porte la fréquence de roue : énergie 5 fois supérieure au parcours sans plat. Il n'y a aucun code à écrire, seulement une assertion dans `SteeringCue`.
5. Si `RoadLongitudinalShare` a été ajouté et mis à 1 sur la Porsche, relancer tous les scénarios « vibreurs », « route », « retour de force », « Imola » et « IA ». Aucun seuil ne doit être modifié. Si un scénario échoue, livrer la valeur à 0 et le signaler.

## Prompt 05 — Calibrage et activation sur la Porsche (sonnet) — Fait

Effet attendu : des valeurs plausibles et documentées comme estimations, sans donnée de manufacturier.

1. Cibles de comportement (estimations à documenter dans `SPECIFICATIONS.md`) :
   - un blocage franc de 0,5 s à 180 km/h laisse un plat que l'on sent sans qu'il gêne (0,2 à 0,5 mm) ;
   - un blocage de 1,5 s et plus laisse un plat marqué (≥ 1 mm) ;
   - avec l'ABS au niveau par défaut, aucun plat ne dépasse 0,05 mm sur un tour d'Imola de l'IA.
2. Ajuster `flatSpotDepthMmPerMJ` (front et rear) et `flatSpotMaxDepthMm` dans `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/vehicle.json` pour tenir ces cibles. Ajouter au scénario `Lockup` une variante qui charge les valeurs livrées et vérifie les deux premières cibles.
3. Tour d'Imola de l'IA, déjà présent dans la suite, avec les valeurs livrées : vérifier la troisième cible en ajoutant un relevé au scénario existant le moins coûteux qui fait ce tour. Pas de nouveau tour complet.
4. Coût : comparer le temps de calcul moyen par pas avec et sans le paramètre sur 20 s à 4 000 Hz. L'écart doit être inférieur à 5 %. Afficher les deux valeurs.
5. Si la Mercedes-AMG GT3 a déjà un `vehicle.json` avec `frontModel`, ne pas l'activer : la signaler dans le compte rendu.

## Prompt 06 — Affichage : HUD et tableau de bord (haiku) — Fait

Effet attendu : le pilote voit qu'un pneu a un plat.

1. `VehicleState` ([IVehicleSimulation.cs](../../../src/RacingGame.Physics/Contracts/IVehicleSimulation.cs)) reçoit `TireFlatSpotDepthMm` (`Vector4?`, valeur nulle par défaut), rempli par `VehicleSimulator` à partir de `DepthMeters`. Recopier ce champ comme `TireWear01` dans `VehicleRenderSnapshot` et dans `VehiclePresentationInterpolator` : on garde l'échantillon le plus récent, sans interpolation.
2. `MinimalHud` : sur la ligne d'usure de chaque roue, ajouter « · plat x,x » en orange quand le plat dépasse 0,1 mm. Garder « —% » sans donnée.
3. Page `tyres` de `GenericDashboardScreen` : petit marqueur rouge sur la barre d'usure au-delà de 0,3 mm.
4. Scénario de présentation : le champ est transmis, l'interpolation renvoie l'échantillon le plus récent, et une valeur nulle n'affiche rien. Le réutiliser si `PresentationScenarios` a une méthode similaire pour l'usure.
5. Contrôle Godot : aucun script `tools/verify_*.gd` n'est nécessaire si le HUD n'est pas déjà couvert. Sinon, compléter celui qui couvre le HUD.

## Prompt 07 — Documentation et validation complète (haiku) — Fait

1. Mettre à jour par sections ciblées :
   - `docs/tire-model.md` : nouvelle section « Plats » (formation, contact, limites) ;
   - `docs/force-feedback.md` : tableau des composantes, ligne « Route et vibreurs » (le plat y apparaît), et paramètre `RoadLongitudinalShare` s'il existe ;
   - `src/RacingGame.Physics/README.md` ;
   - `src/RacingGame.Physics.Headless/README.md` : section « Pneus, freinage et suspension », avec les scénarios et la commande `RG_ONLY` ;
   - `src/RacingGame.Client/vehicles/README.md` : clés du manifeste ;
   - `SPECIFICATIONS.md` de la Porsche : valeurs et origine estimée.
2. Lancer `./tools/verify-quick.ps1` une fois, en ne lisant que les lignes `FAIL|error`.
3. Compte rendu : contrôles et résultats, chiffres clés (profondeur après blocage, amplitude au volant à 150 km/h, coût), documents mis à jour. Ajouter les essais à faire sur la Moza R12 V2 à 4 000 Hz :
   - plat avant gauche de 0,5 et 1 mm, à 80, 150 et 250 km/h ;
   - l'impression produite (martèlement ou bourdonnement) ;
   - l'absence de pompage aux basses vitesses ;
   - la cohérence avec le curseur « Route ».
4. Tous les prompts sont `Fait` : `git mv docs/plans/05-plats-pneus.md docs/plans/archive/05-plats-pneus.md`, puis corriger les liens qui citent le plan.

## Hors chantier (suite possible)

- **Audio** : un « wouf-wouf » à la fréquence de roue dans FMOD Studio, via un paramètre `FlatSpotIntensity` par roue.
- **Rendu** : la phase de rotation visuelle du client n'est pas celle du solveur, donc le plat ne se voit pas.
- **Adhérence** : un plat profond réduit localement la surface de contact. Aujourd'hui, seule l'usure moyenne agit sur le grip.
- **Balourd** : la masse de gomme enlevée (quelques grammes) est négligée.
- **Chauffe locale** : la surchauffe du plat est négligée. La grille de 24 cellules chauffe déjà au contact, mais sans lien avec le profil du plat.
- **Changement de pneus au stand** : le plat est remis à zéro avec l'usure, quand cette fonction existera.

## Décisions prises (2026-11-27)

- **Effet physique, sans composante FFB artificielle** : le plat agit sur la déflexion. Le volant et l'habitacle le ressentent par les chemins existants.
- **État séparé à 64 cases**, sans réutiliser la grille de 8 secteurs, trop grossière, ni la modifier : la température et l'usure ne changent pas.
- **Seule la partie non uniforme est conservée** : l'usure uniforme reste dans le modèle existant.
- **Branche historique sans roue non suspendue dynamique** : non traitée.
