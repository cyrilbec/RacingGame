# C2 — États, Reset, ordre du pas et cadence

Décision : [decision.md](decision.md). Lu par 108-01 à 108-09, 109-01, 109-04, 109-08. Conventions : ISO 8855 (+X avant, +Y gauche, +Z haut), SI, compression positive en bosse, glissement longitudinal `ωr − Vx`, contact `side = normal × forward`.

## États du mode nouveau (un écrivain par état)

Tous préalloués par voiture à la composition (tableaux plats, 0 allocation par pas), remis à leur valeur initiale par `Reset`, sauvegardés par `LoadState`.

| État | Symbole, unité | Propriétaire (écrit à) | Initial |
| --- | --- | --- | --- |
| Débattement et vitesse de roue | `q` m, `q̇` m/s | intégration (étape 9) | équilibre statique (essai E4) |
| Déflexion de carcasse par roue | `e = (e_x, e_y)` m | tangent (étape 4) | 0 |
| Torsion de carcasse | `ψ` rad | tangent (étape 4) | 0 |
| Compliance de silentbloc par roue | `δ = (Δpincement, Δcarrossage, recul)` rad, rad, m | tangent (étape 4) | 0 |
| Vitesse de roue | `ω` rad/s | groupe motopropulseur (étape 5) | historique |
| Thermique : surface (24 cellules), masse (3 bandes), carcasse, gaz | `T_s, T_m, T_c, T_g` °C | sous-cadence (étape 11) | température ambiante météo, pression `coldPressureBar` |
| Énergie de glissement accumulée par cellule | J | tangent (cumul à chaque pas, remis à 0 par l'étape 11) | 0 |
| Usure par cellule, plat 64 secteurs, salissure | 0..1, m, 0..1 | sous-cadence (étape 11) | neuf |
| Compteur de sous-cadence et phase | entiers | sous-cadence | `phase = indice de grille` |
| Accumulateur de planification (adversaires) | entier 0..999 | planification (étape 0) | `(i × 618) mod 1000`, `i` indice d'adversaire |

Entrées lues : toutes les entrées d'une étape viennent des états du **début du pas** (`S_n`), sauf `ω` (résolu à l'étape 5, relu à l'étape 4 du pas suivant). Aucune boucle algébrique ; aucune étape ne relit un état qu'une étape postérieure écrit.

## Ordre du pas (par voiture)

```text
0  planification (adversaires du mode nouveau seulement) : acc += 550 ; si acc < 1000 : voiture non avancée à ce tick ;
   sinon acc -= 1000, dt_voiture = ticks écoulés depuis son dernier pas × pas de session
1  pose      : T(q, s) + δ → centre, axe de roue, D, ∂θ/∂q
2  contact   : sondes → ρ, ρ̇, normale, parts de surface (une projection d'eau par roue)
3  radial    : Fz = max(0, k_z ρ + c_z ρ̇)
4  tangent   : F_x, F_y, M_z depuis e, ψ, δ ; mise à jour exacte de e, ψ, δ (C4)
5  motopropulseur : résolution implicite de ω avec ∂F_x/∂ω (existant)
6  suspension : ressorts, barre, pompage, amortisseurs, butées depuis q, q̇
7  efforts généralisés Q = Σ Jᵀ F − F_susp ; réaction au châssis (une fois par effort)
8  aéro      : hauteurs et assiette depuis la pose de S_n
9  intégration : roue non suspendue en Euler linéairement implicite ; châssis en Euler semi-implicite ; limites par impulsions
10 direction : travail virtuel sur la crémaillère → couple colonne, assistance (C4)
11 sous-cadence : thermique, usure, plats, salissure (C5)
12 publication : déformation, thermique, émissions ; aucune lecture par 1 à 11
```

`Advance` conserve ses sous-pas : `substeps = ceil(dt / (1/400 s))`, donc 1 pour tout `dt ≤ 2,5 ms`.

## Planification des adversaires à 550 Hz

- Fréquence d'un adversaire du mode nouveau : `min(550, F_joueur)`, la voiture avance à un tick de session par accumulateur entier (pas de flottant) : `acc += F_adv ; si acc ≥ F_joueur : acc −= F_joueur ; avancer`.
- Le pas `dt_voiture` est le temps écoulé exact depuis son dernier pas, en nombre entier de ticks. Joueur à 1 000 Hz : `dt ∈ {1, 2} ms`, 1 100 pas pour 2 000 ticks (200 de 1 ms, 900 de 2 ms). Joueur à 2 000 Hz : `dt ∈ {0,5 ; 1 ; 1,5 ; 2} ms`, 550 pas par seconde. Joueur à 400 Hz : tous les ticks (2,5 ms).
- Phase `acc_0 = (i × 618) mod F_joueur`, `i` indice d'adversaire : 16 à 18 voitures avancent par tick à 1 000 Hz (moyenne 17,05).
- `dt_voiture ≤ 2,5 ms` toujours : le domaine déjà validé par les empreintes à 400 Hz.
- Un adversaire historique avance à chaque tick avec le pas de session (comportement actuel).
- État publié : dernier état calculé (maintien). Le sillage, les grilles de gomme et d'eau et les journaux d'eau lisent cet état et le `dt_voiture` de la voiture ; les grappes (`OpponentClusters`) utilisent `dt_max = 2,5 ms` pour leur portée.
- Série et parallèle donnent les mêmes bits : l'accumulateur et `dt_voiture` ne dépendent que de l'indice de voiture et du tick.

## Sous-cadence (décision 3)

Thermique, usure, plats et salissure : cible 250 Hz. Un accumulateur de temps par voiture reçoit `dt_voiture` à chaque pas ; quand il atteint 4 ms, l'étape 11 intègre avec le temps accumulé exact puis le remet à 0. Joueur à 1 000 Hz : tous les 4 pas, 4 ms exactement. Adversaire à 550 Hz : tous les 2 à 3 pas, 4 à 6 ms. Phase de départ = indice de grille modulo `N` (N = 4 pour 1 000 Hz). L'énergie de glissement se cumule à chaque pas et se consomme à l'étape 11 : rien n'est perdu entre deux intégrations. Les modèles thermiques sont linéaires implicites : tout `dt ≤ 6 ms` est stable.

## Critères de cadence

Machine de référence : AMD Ryzen 7 5700X (8 c, 16 lp), Windows 11 Pro 10.0.26300, .NET SDK 10.0.405, `-c Release`. Un banc = machine au repos ; un seuil non tenu donne `AVERT`, confirmé à nouveau au repos ; un `FAIL` échoue. Les critères reprennent ceux des bancs du dépôt (`RealtimeBench`, `FfbRateBench`, `CostBench`).

| Critère | Seuil | Nature |
| --- | --- | --- |
| Joueur 1 000 Hz, 31 adversaires nouveau mode, circuit sec puis gomme+eau | 1 000 pas/s à ±1 %, p99 du retard ≤ 1,0 ms, 0 lot abandonné, 0 octet alloué par fenêtre | acceptation (`AVERT` au banc) |
| Joueur 2 000 Hz, solo | 1 990 à 2 010 pas/s, 0 lot abandonné, 0 octet | acceptation |
| FFB | 360 envois/s à 1 000 Hz, 1 000 envois/s à 2 000 Hz (cible effective, ±5 %) | acceptation |
| Coût du lot de 31 adversaires (série, par tick) | ≤ 0,75 ms ; avec 2 travailleurs ≤ 0,40 ms | informatif (cible de coût), jamais assertion CI |
| Coût d'un pas de voiture, mode nouveau | ≤ 1,3 × le mode historique mesuré dans les mêmes conditions | informatif |
| Planification | 550 pas par seconde et par adversaire, série = parallèle au bit | acceptation (déterministe, CI) |
| 0 allocation par pas échauffé, joueur et adversaires | 0 octet | acceptation (CI) |

JIT : à chaque prompt de plan concerné, par `RG_ONLY` + `--bench`. AOT (`tools/native/run-bench.ps1`) : au prompt 06 du plan 108 (qualification), au prompt 08 du plan 109 (grille mixte) et aux finalisations ; mêmes critères, empreinte JIT = empreinte AOT. p50/p95, charge CPU et allocations GC hors « 0 octet » : à instrumenter par 108-06 dans `RealtimeBench`.

## Cas de preuve

| Id | Entrées | Résultat attendu | Tolérance |
| --- | --- | --- | --- |
| S1 | 31 adversaires, 4 000 ticks à 1 000 Hz | 2 200 pas par adversaire ; 16 à 18 voitures par tick ; `dt` ∈ {1, 2} ms uniquement | exact |
| S2 | Même grille, série puis 2 travailleurs, circuit mouillé | états égaux au bit | égalité au bit |
| S3 | `Reset` après 5 000 ticks puis rejeu | état et accumulateurs égaux à ceux d'un premier lancement | égalité au bit |
| S4 | Joueur 400, 1 000, 2 000 Hz | fréquences effectives 400, 550, 550 ; `dt` maximal 2,5 ; 2,0 ; 2,0 ms | exact |
