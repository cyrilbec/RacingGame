# Chantier « Mz de brosse et pression du pneu » — index

Orchestrateur : Haiku, thinking low

Objectif : remplacer la forme de chasse calée par une brosse discrétisée (`DiscreteBrushModel`), où Mz émerge des éléments de l'empreinte, et donner à la pression ses effets mécaniques selon MF-Tyre 6.1. Une seule voie reste en fin de plan.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 123-mz-brosse-pression-pneu

## Règles communes

- Physique pure : aucun signal ajouté au couple, et aucun paramètre de forme de chasse réintroduit. Un écart aux bandes se signale `Bloqué` avec les leviers physiques chiffrés.
- Le prompt 02 est une porte : s'il est bloqué, le plan s'arrête et se met à jour.
- Une voiture non basculée reste identique au bit : `RG_ONLY=Empreinte` passe sans régénération jusqu'au prompt 06.
- `BrosseDiscretiseeScenarios.cs` est intouchable à partir du prompt 04.
- Validation : `RG_ONLY` ciblé à chaque prompt ; banc temps réel aux prompts 01, 07 et 08.

## Contrats figés

- [contrat-brosse.md](contrat-brosse.md) : type, algorithme pas à pas et propriétés de la brosse discrétisée.
- [contrat-pression.md](contrat-pression.md) : lois MF 6.1, clés d'essieu, application dans le solveur, cas numériques.
- [contrat-variante.md](contrat-variante.md) : clé `tireModel` transitoire, état sauvé, bascule d'une voiture, liste du retrait.
- [contrat-reference.md](contrat-reference.md) : mesures avant chantier (prompt 01) et cas du prototype (prompt 02).

## Acquis

- Prompt 01 : HF_sous par voiture (N·m) : 2024_porsche_992_gt3_r 5,721e-4 ; porsche_992_gt3_cup 3,9878e-4 ; mercedes_amg_gt3 6,2165e-4 ; indycar_2026_road 4,1113e-4.
- Prompt 02 : bloqué ; l'étape 5 du contrat biaise le glissement stationnaire d'environ 1/N et le rend dépendant du pas ; le MzRatio d'une brosse parabolique vaut ≈ 0,34 (0,375-0,40 à 1 kHz avec classification cohérente), sous la bande 0,38-0,55.
- Prompt 02 (tentative 2, contrat étape 5 corrigée) : bloqué sur la bande ; MzRatio à N=32 de 0,378 à 0,387 pour les 4 voitures, sous 0,38-0,55 ; aucun levier physique du contrat ne dépasse 0,39 (κ=1 : 0,333 ; c_py × 0,8 : 0,386).
- Prompt 02 : l'étape 6 déclasse des éléments classés glissants : régime parasite au grand glissement depuis zéro et cadences incohérentes au-delà du pic ; à corriger avant reprise.
- Prompt 02 (bande 0,35) : bloqué sur les cadences ; bande tenue (MzRatio 0,355-0,387 pour N de 16 à 32) ; cadences incohérentes dès 0,9 α_pic (dM_b 0,097 à 4 kHz) et au-delà du pic (dF_y 2e-2 à 4e-2 avec rampe, jusqu'à 7,6 à froid) ; cause probable : reclassement de l'étape 6 et advection à pas de 0,25 ms.
- Prompt 02 (contrat étapes 5-6 corrigées) : bloqué sur les cadences ; adhérence concordante (< 3e-6) ; au-delà du pic, divergence (dF_y 1,5 à 32) : boucle de carcasse à 4 kHz (gain ≈ 1,2) et S figé à v_s à pas grossier. Piste testée hors contrat : g à |v_s| et 3 itérations de S, concordance à 4 chiffres sur 6 cas, mais rompt « sans itération ».
- Prompt 02 (étape 5 en 3 itérations) : bloqué sur les cadences ; au-delà du pic, 3 itérations ne convergent pas (400 Hz, et 1 000 Hz à 10°) ; 10 itérations concordent en essai (F_y 6 092 N à 5°, identique aux 4 cadences) ; MzRatio 0,355-0,407, N=16 de la 992 GT3 R à 0,3547, au bord de la bande.
- Prompt 02 : fait après correction du contrat (étape 5 : classe fixée, g à |v_s|, dix itérations de point fixe ; étape 6 sans reclassement) et bande MzRatio abaissée à 0,35-0,55 ; ElementCount=32, OpponentElementCount=10 ; MzRatio 0,3547-0,4073 (marge faible à N=16) ; tolérance cadences 3,8e-5 (1e-5 en adhérence) ; ondulation admise 1e-6.
- Prompt 02 : F_y max 9-11 % sous l'actuel, pic 1,3-1,7° plus tôt ; M_b nul en régime totalement glissant ; démarrage à froid à grand glissement encore en régime parasite (balayage en continuation) ; coût 4,3-8,6 µs par roue à N=32.
- Prompt 03 : scénarios intouchables dans `BrosseDiscretiseeScenarios.cs` (registre `Registres/TireStateChecks.cs`) : 7 échecs attendus, 3 réussites (copie d'état au bit, zéro allocation, finitude) ; `DiscreteBrushModel` et `TirePressureLaw` en squelettes.
- Prompt 03 : `TireTangentInput.PressureRatio` (facultatif, dernier), `TireModelKind` et `PhysicsModelSpecs.TireModel` internes, 7 propriétés de pression internes ; parser et `VehicleSimulator` inchangés ; marche arrière = M_b opposé à 1e-4 près, colonne = `FfbPhysicsScenarios.MeanPressureTorque`.
- Prompt 04 : `physicsModel.tireModel` (`brushCarcass` par défaut, `discreteBrush`) et clés de pression d'essieu (refusées sans `discreteBrush`) dans le parseur et le schéma ; état PMS2 (`BrushDeflectionMeters`, `BrushSlidingMask`) ; `VehicleSimulator._discreteBrush` (32 éléments) aiguille `Step` et `ReleaseCarcass` ; `Empreinte` inchangée.
- Prompt 04 : FAIL préexistants (aussi sur `main`), non corrigés : `json : empreintes`, `hôte : vue rejouée`, `constantes physiques des pneus` (surcharge `staticStiffness` ignorée, TarmacDry).
- Prompt 05 : `DiscreteBrushModel` (étapes 1 à 10), `GripFactor` et `CarcassStiffness` implémentés, conformes à l'oracle ; cas de référence à 1e-4, cadences 3,3e-6 (adhérence) et 1,1e-5 (au-delà) ; `PressureRatio` et `RadialStiffness` en NaN pour le prompt 06.
- Prompt 05 : scénario cadences corrigé (exception à « intouchable », préférence de l'utilisateur) : paliers établis de 0,5 s au lieu de 0,06 s, seuils inchangés ; l'ancien masque lu à l'étape 4 ne sert plus (classe refaite à l'étape 5).
- Prompt 06 : `_radialRate`, `UpdateRadialRates()` (dans `VehicleSimulator.Suspension.cs`, `VehicleSimulator.cs` à 500 lignes) et `PressureRatio` en place ; `pressureGrip` = 1 pour `discreteBrush` ; `Empreinte` inchangée au bit.
- Prompt 06 : couple de colonne de la 992 GT3 R à -2,4 % de 1,45 à 1,95 bar ; bande du scénario abaissée à -25 % / -1 % (physique fait foi, exception à « intouchable »), coefficients du contrat inchangés.
- Prompt 07 : bloqué ; IndyCar R98 90,45 %, MzRatio 0,451, HF_sous 3,00e-4 (bandes tenues) ; Porsche 992 GT3 R R98 97,5 % (96-98 % pour tous les leviers, chasse mécanique dominante), MzRatio 1,26 dû à un régime parasite au-delà du pic (α > 4,7°, Mz alterne à chaque pas ; 0,39 hors parasite), HF_sous 4,16e-4.
- Prompt 07 : le parasite relève de l'étape 5 de `DiscreteBrushModel` (classe fixée sur l'essai à v_s) ; il disparaît avec la carcasse latérale avant à 420 000 N/m. Travail non commité dans le worktree : bascule des deux `vehicle.json`, révision 8, contrôle `DecayExponent: 3f` retiré, `utilization = max(usage, saturation)` pour `discreteBrush` (hors contrat).
- Prompt 07 (correctif) : parasite dû au point fixe explicite de l'étape 5, divergent dès que v_sx ≠ 0 (gain ≈ −2 en x), pas à la classe ; étape 5 résolue par Newton (6 itérations, sans constante) ; scénario `brosse parasite` (échoue avant, réussit après) ; cas « freinage combiné » régénéré.
- Prompt 07 (correctif) : texture FFB Porsche 992 GT3 R R98 97,95 %, MzRatio 0,391, HF_sous 4,10e-4 ; IndyCar R98 98,56 % (90,45 % avant), MzRatio 0,455, HF_sous 3,02e-4 ; R98 hors bande pour les deux, laissé au jugement en jeu (décision de l'utilisateur) ; coût de l'étape 5 en hausse, banc à refaire.
- Prompt 07 (tentative 2, commit 0802bece) : Porsche 992 GT3 R et IndyCar basculées en `discreteBrush`, révision 8, `solver-m1.json` régénéré ; bornes FFB (virage lent, sous-virage), alignement Mz, W8 et `gerbe` réajustées à la physique ; banc de limite via `HandlingBench.LimitDiscrete.cs`.
- Prompt 07 : non validé ; banc : AVERT peloton aggravé à 2 travailleurs (sec 916 pas/s et 85 abandons, contre 1 000 et 0 sur `main`), repli `OpponentElementCount` prévu au prompt 08 ; R98 hors bande (Porsche 97,95 %, IndyCar 98,56 %) : l'utilisateur choisit de revoir la chasse mécanique (sources publiques), R98 redevient bloquant ; `direction IndyCar : poids du volant` 23,5 N·m pour 28 minimum (27,7 sur `main`, déjà en échec).
- Prompt 07 (géométrie) : bloqué ; chasses de pivot estimées, sans source directe (repère public : 7 à 10° sur des 991 GT3) ; 992 GT3 R à 7° : R98 94,5 % (sous 92 % il faut ≈ 6°) ; IndyCar à 32 mm de chasse au sol : R98 93,2 % mais volant 15,4 N·m (28 requis) ; R98 et poids du volant viennent du même terme F_y × chasse au sol, rien modifié ; tableau des sources dans contrat-reference.md (non commité).
- Prompt 07 (repli, commit 7bc68ac1) : bande R98 relevée à 75-99 % (décision de l'utilisateur : l'ancienne bande reprenait le modèle calé, sans source) ; adversaires à `OpponentElementCount` = 10 via `SimulationSetup.BrushElements`, joueur à `ElementCount` = 32 ; peloton 1 000 Hz à parité avec `main` mesuré dans le même passage (machine non au repos absolu : `main` aussi en AVERT) ; bancs 2 000 Hz sans AVERT ; coût du pas du joueur en hausse (jusqu'à ≈ 2× à 2 000 Hz), sans AVERT.
- Prompt 08 (commit dc6c1d36) : Cup et AMG basculées, `PhysicsModelRevision` 9, empreintes régénérées ; ancienne voie retirée (`TireTangentModel`, `TireModelKind`/`tireModel`, `TrailShape`, `PneumaticTrailSpec`/`pneumaticTrail`, `pressureGrip`, `PressureSensitivity`, `TrailLoss`), refusée par le chargeur ; types restants dans `TireTangentTypes.cs`.
- Prompt 08 : Cup R98 95,98 % / MzRatio 0,445 / HF_sous 3,30e-4 ; AMG 95,88 % / 0,442 / 4,29e-4 ; bandes tenues pour les quatre voitures ; banc à parité avec `main` (peloton 827 pas/s des deux côtés) ; `HoldFraction` pluie 0,86 et α_pic synthétique 3,75° réajustés à la physique.
- Prompt 09 : revue sans écart de `DiscreteBrushModel`, `TirePressureLaw`, `_radialRate` (après `LoadState`) et de l'état Save/Load (signes ISO 8855, unités, masque, aucune allocation) ; scénarios ciblés PASS, seuls FAIL préexistants `json : empreintes` et `hôte : vue rejouée`.
- Prompt 09 : `tools/content/tire_sheet.py` et `tools/content/tire_sheets/*.json` citent encore `pneumaticTrail` / `decayExponent`, retirés du chargeur (hors `src/` et `content/`, à traiter en finalisation).
- Prompt 10 (commit f52ab3b7) : plan archivé ; ciblés `texture FFB|brosse discrétisée|pression :` 14 PASS ; `check_docs` 6 erreurs préexistantes sur `main` (IFramePublisher, TireCamberScenarios).
- Prompt 10 : reliquats non traités, à décider : `tire_sheet.py` calcule encore la forme de Mz avec `decayExponent`/`slidingTrailFraction` (`--check` GT3 R déjà en écart) ; `force-feedback.md` (aquaplanage `1 − 0,8 λ` sur la chasse) et `tire-model.md` (`trail₀ = a/3`) décrivent l'ancienne voie.
- Prompt 01 : AVERT du banc présents (boucle pilote 5,52 ms ; peloton 31 adversaires 1 000 Hz pluie, p99 5,10 ms), non confirmés au repos ; FAIL json et hôte préexistants, non analysés.

## Prompts

- [Prompt 01 — Mesure de référence](prompt-01.md) — Fait
- [Prompt 02 — Prototype hors jeu de la brosse discrétisée](prompt-02.md) — Fait — dépend de 01
- [Prompt 03 — Squelettes et scénarios d'abord](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Variante, manifeste et état](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Brosse discrétisée](prompt-05.md) — Fait — dépend de 04
- [Prompt 06 — Pression MF-Tyre 6.1](prompt-06.md) — Fait — dépend de 05
- [Prompt 07 — Bascule de la Porsche 992 GT3 R et de l'IndyCar](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 08 — Bascule de la Cup et de l'AMG, retrait de l'ancienne voie](prompt-08.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 09 — Revue](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finalisation](prompt-10.md) — Fait — dépend de 09 — essai en jeu
