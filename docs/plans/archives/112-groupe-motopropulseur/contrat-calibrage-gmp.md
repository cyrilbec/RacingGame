# Contrat — Sources et calibrage du groupe motopropulseur

Lu par les prompts 02, 09, 10 et 11. Même règle que les plans 107 à 110 : chaque paramètre a une source publique et un seul essai d’identification sur banc virtuel. Une observable de voiture complète (accélération, Vmax, distance de freinage, temps au tour) ne sert qu’au contrôle. Dossier des sources : `docs/plans/etudes/groupe-motopropulseur/sources.md`. Chaque valeur est aussi reportée dans le `SPECIFICATIONS.md` du véhicule, avec sa source, son incertitude et la mention « estimation » s’il y a lieu.

## Préalables

Résistance au roulement, `SCx` (essais A1 et A2 du plan 110), suspension et pneus (plan 109) sont figés. Masse et inerties de roue viennent du manifeste. Aucun de ces paramètres n’est retouché ici.

## Table

| Paramètre | Source publique | Essai d’identification | Contrôle |
| --- | --- | --- | --- |
| `torqueCurve` | Constructeur, BoP, règlement | G1 banc moteur, pleine charge stabilisée | Accélération par rapport |
| Cylindrée, course | Fiche technique, règlement | Géométrie | — |
| A, C, D, PMEP | Heywood, *Internal Combustion Engine Fundamentals*, chap. 13 ; Chen et Flynn (SAE 650733), selon l’architecture et la course | G2 banc moteur, combustion coupée, trois régimes | Décélération gaz levé en prise |
| Inertie moteur | Littérature par architecture (estimation) | G3 montée en régime au point mort | — |
| `p_ref`, Δp, quota, délai | Règlement IndyCar de l’année | G4 banc turbo, cibles T1 | Gain de vitesse publié en push-to-pass |
| `availableBoostCurve`, temps de montée | Littérature et presse technique (estimation) | G4 réponse à un échelon de gaz | Reprise en sortie de virage |
| Paramètres hybrides | Règlement et communiqués IndyCar | H banc d’énergie (cas H1 à H5 aux valeurs du parc) | Gain publié en déploiement |
| Rapports, pont | Règlement, fiche d’homologation, BoP | G5 vitesse au rupteur par rapport | Vmax (contrôle de A2) |
| Rendement de transmission | Littérature, 0,88 à 0,95 selon la boîte | G6 banc de transmission, couple d’entrée imposé | Accélération |
| Couple de frein maximal | `2·μ_nom·p_ligne·A_pistons·r_eff` : catalogue d’étrier et de disque, pression maximale | B1 banc de frein froid | Distance de freinage publiée |
| μ(T), μ_nom | Fabricant de plaquettes et de disques ; littérature carbone-carbone | B2 banc de frein en température | — |
| m, c, A, h0, k, ε, f | Catalogue (dimensions, masse), propriétés du matériau, corrélation de convection | B3 refroidissement à vitesse constante | Température sur un relais (estimation) |
| Assistance `A(T_bt)` | Estimation par catégorie : GT3 assistée, IndyCar sans assistance | D1 couple au volant à l’arrêt (après E7 de la conception 107) | Effort au volant en virage lent |

## Ordre par véhicule

1. G1 à G3, puis G4 (turbo), puis H (hybride), puis G5 et G6.
2. B1 à B3, puis D1.
3. Contrôles de voiture complète en configuration réservée. Localiser chaque écart dans son sous-système par l’essai qui l’isole, avant tout nouvel ajustement.
