# Contrat — Calibrage séparateur de l’aéro

Lu par les prompts 01 et 07, et repris par le contrat de calibrage du plan 107. Chaque paramètre a un seul essai d’identification ; les autres essais le contrôlent.

## Ordre et préalables

1. La résistance au roulement du pneu (terme constant et terme en `V²`) est figée par les données du pneu (étiquette européenne, littérature) avant toute roue libre. Elle n’est jamais ajustée sur la roue libre.
2. La raideur de pompage et les hauteurs statiques sont figées par le calibrage de la suspension (essai E4 de la conception) avant l’essai A3.
3. La masse et les inerties de rotation sont figées par le manifeste.

## Essais

| Essai | Mesure | Identifie | Contrôle |
| --- | --- | --- | --- |
| A1 Roue libre sur plat, sans vent | `m_eff dV/dt = −F_roulement(V) − ½ ρ SCx V²` | `SCx` | — |
| A2 Vmax publiée | `P_roue = V (F_roulement + ½ ρ SCx V²)` | — (contrôle de A1 ; identifie `SCx` seulement si A1 est impossible, à noter) | `SCx` |
| A3 Hauteurs de caisse selon la vitesse | Écrasement des ressorts de pompage | `SCz` total | — |
| A4 Même accélération latérale à basse et haute vitesse | Écart de gradient de sous-virage | Balance aéro | Répartition mécanique, fixée à basse vitesse |
| A5 Suivre un meneur à 10 et 20 m | Perte d’appui totale, avant et arrière | `VirtualOriginFactor` (une fois, monoplaces), `wakeSensitivity*` | Gain de vitesse en aspiration |
| A6 Chute à plat | Vitesse limite | — (`C_dc` de la littérature) | `planformAreaM2` |

Une observable de voiture complète (temps au tour, vitesse de passage) ne sert qu’au contrôle.

## Sources publiques par catégorie

- **Monoplaces et prototypes** : chiffres publiés par la FIA sur la perte d’appui en suivant une voiture à 10 et 20 m (règlements 2021 et 2022) pour A5 ; appui total et finesse annoncés par la série ou la presse technique pour A3.
- **GT et sportives** : `S·Cx` publiés, Vmax et puissance du constructeur ou de la BoP pour A1 et A2 ; sensibilité au sillage par défaut de catégorie, marquée comme estimation.
- **Route et anciennes** : `S·Cx` et parfois `Cz` avant/arrière publiés ; sensibilité au sillage nulle.
- **Rallye** : `S·Cx`, surface vue de dessus relevée dans le GLB pour A6.
- Les méthodes GLB, Vmax, carte synthétique, télémétrie et OpenFOAM de `docs/aerodynamics.md` restent les sources de la carte.

Chaque valeur est enregistrée dans la fiche `SPECIFICATIONS.md` du véhicule avec sa source et son incertitude.
