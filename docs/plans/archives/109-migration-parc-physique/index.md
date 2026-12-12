# Chantier « Migration du parc physique » — index

Orchestrateur : Haiku, thinking low

Objectif : Étendre la couverture et qualifier voiture par voiture l’IndyCar, l’AMG GT3, la Porsche Cup et la Porsche GT3 R.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 109-migration-parc-physique

## Règles communes

- Prérequis : pilote 108 qualifié, plan 110 (aéro) terminé, références et contrats techniques approuvés.
- Chaque véhicule est livré indépendamment, avec retour arrière par manifeste.
- Contrôles ciblés par RG_ONLY aux prompts intermédiaires, validation complète à la finalisation.
- Mode chantier (`docs/regles-agents.md`, « Scénarios et seuils ») : ouvert par le premier prompt de calibrage, refermé par la finalisation ; chaque prompt de calibrage tient les cibles `targets/<véhicule>.json` de ses voitures.

## Contrats figés

- [contrat-parc.md](contrat-parc.md) — Matrice de couverture, calibrage et bascule par véhicule.

## Acquis

- Prompt 01 : 24 scénarios « parc : » dans `ParcCouvertureScenarios.cs` et `ParcAnalytique.cs` ; références et tolérances figées, le prompt qui branche remplace seulement `ParcOptIn.Require`.
- Prompt 01 : à créer par les prompts suivants : `snow` et `ice` au catalogue (03), `fingerprints/solver-m1.json` et `targets/indycar_2026_road.json` (05) ; la cartographie existant/adapter/implémenter est dans la doc de `ParcCouverture`.
- Prompt 02 : producteurs MacPherson (`type: macPherson`, `strutTop`), multibras (`multiLink`) et basculeur (`rocker`) dans `SuspensionKinematics` ; le double triangle reste identique au bit près.
- Prompt 09 : C_α/Fz GT3 dérivé de 3 μ_lat / tan 8° (GT3 R 47,0 ; AMG 42,7 ; Cup 38,4) ; brosse latérale recalée ; traces de gomme (`SkidMarkSettings.For`) ; MO1 branchée (`ParcMontes`). Révision du modèle physique passée à 2 (`solver-m1.json`, 88 empreintes inchangées, chaînes `m1|…` devenues `m2|…`).
- Prompt 09 : écarts documentés : FFB GT3 R Mz(α) pic à 5,32° pour 6° ; IndyCar D2/D5 rattachés aux cibles `estimate` ; slalom AMG D9 (dérive 9,2° contre 5,3°) ; Cup à −19 % de raideur (levier) ; AMG wet sec 1,20 g contre 1,11 g. Préexistants à reprendre au prompt 10 : adversaires en mode nouveau (gerbe, instantané, collisions, session), frontière/keychain/DashScreen, thermique Sebring, continuité du braquage IA Sebring, `json : configuration` (GT3 R).
- Prompt 08 : `ParcGrilleMixte` (7 scénarios) valide montes, coexistence, retour arrière, Reset/LoadState, rejeu et trajectoires ; bancs `RealtimeBench.Peloton` enregistrés ; JIT = AOT. AVERT de cadence confirmé au repos : 31 en nouveau mode, p99 du retard 1,2 à 2,3 ms ; grille mixte 16 d'origine à 1000 Hz dépasse 1 ms par lot. Adaptation du pas ou de la sous-cadence à étudier au prompt 09 ou 10.
- Prompt 08 : constats à relayer : un rejeu avec adversaires en mode nouveau est refusé en rejeu solo (signature de grille) ; `SaveState` copie des octets de remplissage de `DriverInputs` qui varient avec le JIT (3 octets, préexistant) ; aucun `.optimal.json` livré.
- Prompt 13 : GT3 R basculée (copie `variants/2024_porsche_992_gt3_r.historique.json`, `solver-m1.json`), raideurs déjà au combiné. GT3 R = voiture de référence de la suite : les contrôles du solveur historique lisent `porscheLegacyPath`. À reprendre au prompt 09 : tour IA de Sebring qui décroche au nœud 1113 en mode nouveau, traces de gomme muettes, W9 à 0,961 pour la bande [0,7 ; 0,96].
- Prompt 07 : Cup basculée (`physicsModel` tables, copie d'origine `variants/porsche_992_gt3_cup.historique.json`). Sans antipatinage, une voiture du mode nouveau part en tête-à-queue à gaz pleins : pilotes de test à patinage limité (`HandlingBench.PrepareStraight`, contrat des véhicules à 60 % de gaz) ; à reprendre pour la GT3 R si elle n'a pas d'antipatinage. Raideur à la roue 19 % sous la fiche (levier 0,603 contre 0,67), rattachée au prompt 09. Essai en jeu Sebring et comparaison Daytona à faire.
- Prompt 06 : AMG basculée (`physicsModel` tables, copie d'origine `variants/mercedes_amg_gt3.historique.json`). Saturation de pneu du mode nouveau plafonnée à `min(u, 1)` ; traces de gomme (départ 1,2) muettes pour les voitures du mode nouveau, à traiter aux prompts 07 à 09.
- Prompt 06 : écarts rattachés à D9 pour le prompt 09 : slalom à 197 km/h (dérive arrière 9,2° contre 5,3°, perte de contrôle au 3e cycle) ; creux statique historique 16 mm trop bas, corrigé en mode nouveau.
- Prompt 05 : IndyCar basculée (`physicsModel` + `kinematics` pushrod). Manifeste d'origine en `variants/indycar_2026_road.historique.json` ; `solver-m1.json` porte le mode nouveau. Marqueur de chantier créé : `verify.ps1` complet refusé jusqu'à la finalisation.
- Prompt 05 : `kinematics` au combiné : raideur, amortissement et barre = valeur à la roue ÷ rapport de levier² (IndyCar 0,585 AV, 0,578 AR). Pour AMG et Cup, convertir de la même façon ; retirer les clés de pivot de `steering.front` pour les trains à tables.
- Prompt 05 : écarts documentés — D2 (1,83 g) et D5 (101 m) hors bande, rattachés à leur cible (prompt 09) ; MO1 (monte à bloc de pneu propre) non branché ; essai en jeu Road Atlanta à faire en fin de plan.
- Prompt 04 : sous-cadence thermique 4 ms avec phase `indice de grille mod N` (`SetTireSubRatePhase`) ; jante `T_jante` (G_j) dans `TireThermalLayers.Step`, état `PhysicsModelState.TireRimTemperatureC`. Clés `rim*` du bloc `thermal` ; défauts estimés (`TireThermalLayers.DefaultRim*`), à caler aux prompts 05 à 07.
- Prompt 03 : `Aquaplaning.EffectiveDepth` (`Lift` passe par elle, identique au bit), `SoilMechanics` (Bekker, compactage, Janosi), `SurfaceCatalog.Snow`/`Ice` en lois sans état. À faire : `Snow`/`Ice` dans `SurfaceType` et Janosi câblé dans `StepSoil` (`_surfaces` est indexé par l'enum).
- Prompt 12 : compliance par roue `δ = (pincement, carrossage, recul)` pilotée par l'effort du pas précédent (`MountComplianceDynamics`) ; clés facultatives `mount*` dans `physicsModel.front|rear`, défaut 0 = rigide, sans changement de bits. `VehicleSimulator.cs` est à 500 lignes : toute logique de pas va dans un fichier partiel.
- Prompt 11 : `LinkedAxle` porte torsion, butée `LimitTwist`, Panhard/Watt/quatre barres et `Mass()` 2×2 ; le pont rigide s'intègre au pas par cette matrice sur les vitesses absolues des moyeux. Producteur `linkage` exige `kinematics.linked` ; `tables` le refuse. Bilan d'énergie du pont vérifié en mode historique seulement.
- Prompt 02 : `KinematicPose.AntiSquat`/`AntiDive`/`JackingForce` et amortisseur à quatre pentes ; tout nouveau champ public de config ou de specs change les empreintes `json :`, donc l'ajouter en `internal` + `[JsonInclude]`. L'échec `json : empreintes` est préexistant.

## Prompts

- [Prompt 01 — Écrire les scénarios de couverture](prompt-01.md) — Fait
- [Prompt 02 — Étendre les trains indépendants](prompt-02.md) — Fait — dépend de 01
- [Prompt 11 — Ajouter les trains liés](prompt-11.md) — Fait — dépend de 02
- [Prompt 12 — Ajouter la compliance des silentblocs](prompt-12.md) — Fait — dépend de 11
- [Prompt 03 — Étendre le contact humide et meuble](prompt-03.md) — Fait — dépend de 12
- [Prompt 04 — Intégrer les états du pneu et leurs sorties](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Migrer l’IndyCar](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Migrer l’AMG GT3](prompt-06.md) — Fait — dépend de 05 — essai en jeu
- [Prompt 07 — Migrer la Porsche Cup](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 13 — Migrer la Porsche GT3 R](prompt-13.md) — Fait — dépend de 07 — essai en jeu
- [Prompt 08 — Vérifier le déploiement en grille mixte](prompt-08.md) — Fait — dépend de 05, 06, 07, 13
- [Prompt 09 — Revoir la physique du parc](prompt-09.md) — Fait — dépend de 08
- [Prompt 10 — Finaliser la migration du parc](prompt-10.md) — Fait (validation complète sautée sur décision de l'utilisateur) — dépend de 09

## Finalisation (prompt 10)

- Marqueur `fingerprints/chantier-calibrage.marker` retiré ; mode chantier fermé.
- `verify-quick.ps1` complet et suite headless complète non relancés : décision de l'utilisateur. Le premier lancement a été refusé par le marqueur, comme attendu ; aucune validation complète n'est donc acquise.
- `check_plans.py` : 0 erreur.
- Écarts documentés à reprendre : FFB GT3 R Mz(α) pic à 5,32° pour 6° ; IndyCar D2/D5 rattachés aux cibles `estimate` ; slalom AMG D9 (dérive 9,2° contre 5,3°) ; Cup à −19 % de raideur ; AMG wet sec 1,20 g contre 1,11 g.
- Échecs préexistants : adversaires en mode nouveau (gerbe, instantané, collisions, session), frontière/keychain/DashScreen, thermique et continuité du braquage IA Sebring, `json : configuration` (GT3 R), `json : empreintes`.
- Essais en jeu à faire avant fusion : Sebring, Road Atlanta, Daytona.
- Régénération des références (`--update-fingerprints`) non faite.
