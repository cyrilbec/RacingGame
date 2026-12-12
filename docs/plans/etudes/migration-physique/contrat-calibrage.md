# C6 — Calibrage séparateur, bancs virtuels et sources

Décision : [decision.md](decision.md). Lu par 108-01, 108-06, 108-07, 108-09, 109-01, 109-05 à 109-07. Complète `docs/plans/archives/109-migration-parc-physique/contrat-parc.md` (ordre de calibrage par véhicule) et `docs/plans/110-aero-sillage/contrat-calibrage-aero.md` (essais A1 à A6).

## Règle d'admission

- Chaque paramètre du bloc `physicsModel` figure dans la table ci-dessous avec une unité, une source publique et **un seul** essai d'identification. Le schéma et le chargeur ([C1](contrat-chargement.md)) refusent tout autre paramètre.
- Un paramètre identifié par une observable de voiture complète (temps au tour, accélération latérale maximale, distance de freinage, vitesse de passage) est refusé : ces observables ne servent qu'au contrôle, sur des configurations réservées.
- Les valeurs dérivées (`C_α`, `C_κ`, `α*`, `κ*`, `σ`, `t_0`, `a`, `p(T_g)`) ne se saisissent jamais.
- Chaque valeur est consignée avec source, incertitude, essai et confiance (`published`, `derived`, `estimate`) dans la fiche `SPECIFICATIONS.md` du véhicule et dans `targets/<véhicule>.json` (confiance `estimate` non bloquante) ; une cible n'est jamais alignée sur la mesure courante.

## Essais d'identification

E0 : lecture directe d'une donnée publiée (contrôle de cohérence, aucun ajustement). E1 à E10 : [conception.md](conception.md), partie 4. E1 est complété par un échelon de dérive à 10 et 30 m/s (retard `σ/V`). Ajoutés par la décision : E11 usure et plat (énergie de glissement imposée), E12 banc d'amortisseur et de butée (vitesse et course imposées).

| Banc | Entrées imposées | Sorties | Essais |
| --- | --- | --- | --- |
| Pneu seul (`RG_ONLY="physique : banc pneu"`) | `Fz`, glissement longitudinal et de dérive, carrossage, pression, température, `V_r`, sol ; aucune suspension | `F_x`, `F_y`, `M_z`, `e`, `ψ`, `ρ`, rayon | E1, E7, E9, E10, E11 |
| Train seul (`RG_ONLY="physique : banc train"`) | pose et efforts au moyeu, loi d'adhérence coupée, crémaillère imposée | carrossage, pincement, voie, centre de roulis, anti, rapports de levier, couple colonne | E2, E3, E4, E5, E12 |

Chaque banc couvre le mode historique et le mode nouveau et compare ses courbes aux valeurs analytiques de [C3](contrat-vertical-aero.md) à [C5](contrat-phenomenes.md).

## Table paramètre → unité → source publique → essai

| Paramètre (clé) | Unité | Source publique | Essai |
| --- | --- | --- | --- |
| Rayon libre `r_0`, largeur `w`, série, construction, masse du pneu | m, m, —, —, kg | Marquage normalisé, catalogue du manufacturier | E0 |
| Pression nominale `p_0` | bar | Règlement, BoP, manuel d'atelier | E0 |
| Profondeur de sculpture `d_t0`, taux d'entaille `φ_v` | mm, — | Catalogue, photo de la bande | E0 |
| Raideur radiale `k_z0`, non-linéarité `k_2` | N/m, m⁻¹ | Rayon sous charge à charge et pression nominales (ETRTO, TRA) | E1 |
| Amortissement radial `c_z` | N·s/m | Pacejka, *Tire and Vehicle Dynamics* | E1 |
| Raideurs de brosse `c_px`, `c_py` | N/m² | Dérivées de `C_κ`, `C_α` publiés (Pacejka ; NBS Monograph 122) | E1 |
| Raideur de carcasse `c_x`, `c_y`, `c_ψ` | N/m, N·m/rad | Ordres de grandeur Pacejka ; couple de parking publié | E1 (`c_x`, `c_y`), E7 (`c_ψ`) |
| Amortissement de carcasse `d_x`, `d_y`, `d_ψ` | N·s/m | aucune donnée publique | non saisissable : 0 |
| Poussée de carrossage `C_γ`, optimum `γ_opt`, courbure `k_γ` | rad⁻¹, rad, rad⁻² | Pacejka ; communication du manufacturier | E1 |
| Frottement `μ_p` (long., lat.), sensibilité `n`, `μ_g/μ_p`, `v_0` | —, —, —, m/s | Temps et vitesses publics (contrôle) ; catégorie (estimation) | E1 |
| Fenêtre de température, pentes à froid et à chaud | °C, — | Communication du manufacturier sur les plages d'utilisation | E1 (balayage en température) |
| Résistance au roulement `a_r`, `b_r` | —, s²/m² | Classe d'étiquette européenne, littérature | E0 (figée avant A1) |
| Chasse `t(λ)` : `decayExponent` | — | Littérature (rapport des angles de pic de `M_z` et de `F_y`) | E1 ; vaut 1 sans essai |
| Thermique : `C_s`, `C_m`, `C_c`, `C_g`, `G_sm`, `G_mc`, `G_cg`, `G_j`, `h_0`, `h_1` | J/°C, W/°C, W/(°C·m/s) | Littérature thermique des pneus ; montées en pression publiées (estimation) | E9 |
| Hystérésis `tan δ` | — | Littérature | E9 |
| Usure `wearRate`, `wearGripLoss`, plat `flatSpotDepthMmPerMJ`, `flatSpotMaxDepthMm` | 1/J, —, mm/MJ, mm | Durées de relais publiées (estimation) | E11 |
| Drainage `k_d` ; rapport `μ` mouillé/sec | —, — | Étiquette européenne (pneus routiers) ; Horne (NASA) | E10 |
| Sol : `c`, `φ`, `K`, `n`, `k_c`, `k_φ` | Pa, rad, m, —, SI | Wong, *Theory of Ground Vehicles* | E0 |
| Points durs (6 à 12 points par essieu) | m | Photos, modèles 3D, plans de règlement | E2 |
| Courses de crémaillère, bras, `∂s/∂θ_col`, courbe d'assistance `A(T)` | m/rad, m, N·m | Documentation constructeur, photos | E2 (pose imposée, crémaillère imposée) |
| Ressort `k_s`, pré-charge, hauteur statique | N/m, N, m | Catalogue de ressorts | E4 |
| Pompage `k_h` | N/m | Presse technique, règlement de série | E4 (charges imposées) |
| Barre antiroulis `k_a` | N/m | `k = π G d⁴ / (32 L)` ramenée par son bras | E5 |
| Torsion de poutre `k_t` ; masse et inertie d'essieu rigide | N·m/rad ; kg, kg·m² | Section relevée ; pesées | E5 ; E0 |
| Amortisseur `c_bv`, `c_hv`, `v_c`, pré-charge de gaz | N·s/m, m/s, N | Plages de fabricants | E12 |
| Butée `jeu`, `k_1`, `k_3`, `c_b` | m, N/m, N/m³, N·s/m | Catalogue | E12 |
| Masse non suspendue `m_u`, masses, répartition, hauteur de centre de gravité | kg, m | Règlement, BoP, pesées publiées | E0 ; E4 pour les poids par roue |
| Compliance `C` (3×3), `τ_c` | rad/N, m/N, s | Plages de la littérature (estimation) | E3 |
| `brakeMount`, `driveshaft` | énumération | Photos, documentation | E0 |
| Aéro : `SCx` | m² | Constructeur, BoP | A1 (A2 contrôle) |
| Aéro : `SCz` total | m² | Appui annoncé par la série | A3 (après E4) |
| Aéro : balance | — | Constructeur, presse technique | A4 |
| Aéro : `VirtualOriginFactor`, `wakeSensitivity*` | —, — | Chiffres FIA sur la perte d'appui à 10 et 20 m (2021, 2022) | A5 |
| Aéro : `planformAreaM2`, `C_dc` | m², — | Surface relevée dans le GLB ; littérature | contrôle A6 (`C_dc` de la littérature) |

IndyCar (décision 5) : points durs du pushrod et du basculeur relevés sur photos et modèles 3D, dimensions de règlement, masse minimale ; ressorts, pompage, amortisseurs : plages publiées par la série et la presse technique ; `μ` et fenêtre du composé : estimations contrôlées sur temps au tour et vitesses de passage publics ; incertitude de départ ±10 mm par coordonnée, propagée aux gains de carrossage, de pincement et au centre de roulis ; pas de compliance (trains rigides).

## Ordre et règle d'attribution d'un écart

1. Masse, répartition, rayon chargé (E0, E4) ; banc pneu seul E1 ; résistance au roulement figée (E0). 2. Banc train seul (E2, E3, E4, E5, E12). 3. Assemblage et contrôle réservé ; aéro A1 à A6 (A3 après E4, sans retoucher les valeurs aéro). 4. Monte par monte, avec les scénarios du dépôt.

Si E5 et E8 concordent mais que le gradient de sous-virage diverge, l'écart est attribué au pneu ; si E1 concorde et que E5 diverge, au train. Une modification d'un sous-système est suivie de l'essai qui isole l'autre.

## Expériences et valeurs figées

Les valeurs numériques des contrats C1 à C5 sont analytiques (calculées par script indépendant du solveur, formules incluses dans chaque contrat) ; aucune ne dépend d'une expérience restante. Les paramètres de voiture se figent par voiture aux prompts 06 du plan 108 puis 05 à 07 du plan 109 ; un paramètre non identifié à leur terme reste `estimate` et bloque la bascule de la voiture.
