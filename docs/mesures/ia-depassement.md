# Les IA dépassent une voiture lente — mesures (plan 145)

## Scénario D1 « VoitureLente »

Sebring, `porsche_992_gt3_cup`, graine 1, 1 000 Hz, 3 tours, joueur au pilote historique devant (tours 150,4 / 146,2 / 144,9 s). Contrat : `docs/plans/archives/145-ia-depassement/contrat-scenario.md`.

`./tools/test.ps1 -Palier reference -Only VoitureLente` (environ 5 min 30).

À 3 IA, D1 passait avant tout changement (`Passed` = 3, 29 attaques, 28 abandons dont 20 `Side`) : la grille est donc à 8 IA, comme le prévoit le contrat.

| Mesure (8 IA, 25 décembre 2026) | Valeur |
|---|---|
| `Passed` (seuil 8) | **4** |
| `FollowSeconds` (total des 8 IA) | 318,9 s |
| `Attacks` | 45 |
| `Aborts` : `Braking` / `Side` / `Time` / `Lost` / `Other` | 13 / 29 / 0 / 0 / 2 |
| `Refused` : `Cooldown` / `Speed` / `Range` / `Braking` / `Gain` / `Side` | 3201 / 0 / 393 / 1464 / 7 / 606 |
| `ContactEpisodes`, `Losses` | 0, 0 |

`Refused` compte des décisions (une toutes les 0,05 s), et seulement quand la voiture directement devant est le joueur.

## Cause dominante

44 des 45 attaques sont abandonnées avant tout recouvrement, dont 29 parce que le côté choisi n'est « plus libre » : les 29 fois à cause du bord de piste (jamais d'une autre voiture), à environ 25 m du joueur et après 0,8 s en médiane, avec moins de 0,5 m manquant 26 fois. La place est le minimum, sur les 3 s à venir jusqu'au freinage, entre la ligne et le bord : le même jugement refuse 606 décisions (556 à cause du bord, dont 320 avec une place nulle), et chaque abandon impose 3 à 6 s d'attente (3 201 décisions en `Cooldown`). Les 13 abandons `Braking` sont secondaires, et l'attaquant, parti du suivi plafonné, est encore plus lent que le joueur dans 24 des 29 abandons `Side`.

La répartition bord / voiture, les marges et les vitesses à l'abandon viennent d'une sonde temporaire dans `SideIsFree`, non commitée.

## Prompt 02 — préparer l'attaque et juger la place de la manœuvre

La cause qui bloquait D1 est le suivi : plafonnée à 20 à 45 m du joueur, l'IA perd son avantage, qui est au freinage et en virage. Trois règles changent (`contrat-course.md` § 1 et § 2) :

1. Derrière une voiture plus lente sur 3 s (au moins 1,5 %), en suivi comme en attaque : 3 m + 0,1 s, avec 90 % de la décélération (revue : plus 0,2 s de la vitesse au-delà de 30 m/s et l'âge de l'état vu, voir ci-dessous).
2. En attaque, le décalage part de la ligne aussi loin que le dégagement le demande, et jamais vers la cible.
3. La place d'une attaque est jugée sur la manœuvre (0,5 s après le point de rattrapage prévu, prochain point de corde au plus), et non sur 3 s.

| D1 (8 IA, graine 1) | Avant | Après |
|---|---|---|
| `Passed` (seuil 8) | 4 | **8** |
| `FollowSeconds` | 318,9 s | 203,9 s |
| `Attacks` | 45 | 27 |
| `Aborts` : `Braking` / `Side` / `Time` / `Lost` / `Other` | 13 / 29 / 0 / 0 / 2 | 0 / 26 / 0 / 0 / 1 |
| `Refused` : `Cooldown` / `Speed` / `Range` / `Braking` / `Gain` / `Side` | 3201 / 0 / 393 / 1464 / 7 / 606 | 1955 / 0 / 0 / 1064 / 63 / 678 |
| `ContactEpisodes`, `Losses` | 0, 0 | 0, 0 |

Graines 2 et 3 (sonde temporaire, mêmes seuils) : `Passed` 4 puis 5 avant, 8 et 8 après, sans contact ni perte.

Avec ces règles, R1 à R8, C2 et C4 passent. C1 passe aussi dans la sonde temporaire (0 épisode de contact, 0 perte, 17 voitures arrivées sur 17, rapport au tour 1,006), pas encore par le lanceur officiel.

Essayé et non retenu : ne plus retirer deux fois la demi-largeur des bords (D1 reste à 4 seul, tombe à 7 ajouté aux trois règles, graine 1) ; tenir l'attaque dans le freinage tant que le recouvrement est atteignable (aucun gain, l'abandon à 15 m du freinage est inchangé).

## Revue : freinage surprise et façon de passer

Sonde temporaire (non commitée) : une IA derrière un « joueur » à 0,85 à 0,96 du rythme, qui freine à 60 % sans préavis quand l'IA est dans sa trace à moins de 16 m, à 40 à 50 m/s. À 3 m + 0,1 s, l'écart pare-chocs descend à 0,5 m ; avec 0,2 s de la vitesse au-delà de 30 m/s en plus, le plus court est 7,1 m, sans contact. Un écart de 0,3 s à toute vitesse fait tomber D1 à 5/8 ; avec le seuil de 30 m/s, D1 reste à 8/8, 0 contact, 0 perte. Non couvert : un freinage pendant que les deux trajectoires se rejoignent (l'IA ne voit pas encore le joueur dans la sienne ; un choc observé à ce moment sur un relevé), un arrêt complet vers 30 m/s, et le physique au-delà de 50 m/s. Le cas est tenu par `Hard_braking_of_the_car_being_closed_on_is_survived` (−2 m et −9 m avant, à 0 et 0,1 s d'âge de vue).

Sur D1, les IA ne passent pas par une attaque : elles restent sur leur propre trajectoire (décalage nul, écart à leur ligne sous 0,5 m), qui passe à 7 à 13 m de celle du joueur (pilote historique) dans les freinages des nœuds 4 000 à 4 300 et 5 430 à 5 600. Elles croisent sa trajectoire derrière lui (une dizaine de mètres ou plus), puis bien devant après l'avoir passé, sans coup de volant.

## Pertes au freinage après une attaque : le déplacement se paie en vitesse

C1 (16 IA, graine 1) finissait à 2 pertes et 1 contact. Deux causes :

- **Pertes** : le décalage rendu (2,5 m/s) au début du freinage laisse la voiture en mouvement vers l'extérieur là où la ligne prend toute l'adhérence, à la vitesse visée : elle élargit de 2 m à l'entrée du S de Sebring et sort à 5 350 m. Reproduit par une voiture seule qui rend 2,7 m entre 1 780 et 1 860 m ou à 5 160 m.
- **Contacts** : en `Defend`, le décalage dégageait la voiture de celle de devant ; sans plafond, elle réaccélérait pendant que l'autre freinait, puis le bord la ramenait dans sa trajectoire à 50 km/h de trop.

Règles : `PaceShare` (vitesse calculée sur 92 % de l'adhérence tant que la voiture se déplace au freinage ou en virage) et suivi de la voiture de devant maintenu en `Defend` (`contrat-course.md` § 2).

Banc temporaire (une IA derrière un fantôme enregistré, 256 tours, non commité), `PaceShare` seule : pertes 3 puis 0, écarts de plus de 1,5 m 135 puis 95, contacts 26 puis 20 (le fantôme n'évite personne), dépassements 240 et 242.

| | Avant | `PaceShare` seule | Les deux règles |
|---|---|---|---|
| C1 graine 1 : pertes / contacts / rapport au tour | 2 / 1 / 1,010 | 0 / 2 / 1,008 | 0 / 0 / 1,009 |
| D1 : `Passed` / contacts / pertes | 8 / 0 / 0 | 8 / 3 / 2 | 8 / 0 / 0 |

C1 graine 2, les deux règles : 0 perte, 0 contact (tour médian 127,8 s). Seul sur la piste, le pilote reste identique au bit.

## À vérifier par les prompts suivants

- 26 attaques sur 27 finissent encore en `Side` avant le recouvrement : les dépassements se font sans passage d'attaque à côte à côte, ce qui n'a pas été tracé.
- La demi-largeur retirée deux fois par `TacticalPlanner.SelfAt` reste en l'état.
