# Les IA dépassent une voiture lente — mesures (plan 145)

## Scénario D1 « VoitureLente »

Sebring, `porsche_992_gt3_cup`, graine 1, 1 000 Hz, 3 tours, joueur au pilote historique devant (tours 150,4 / 146,2 / 144,9 s). Contrat : `docs/plans/145-ia-depassement/contrat-scenario.md`.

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

## À vérifier par les prompts suivants

- Les abandons `Side` manquant de peu (26 sur 29 sous 0,5 m) sont de l'ordre de la demi-largeur retirée deux fois par `TacticalPlanner.SelfAt` (hypothèse, non mesurée ; ce correctif seul ne changeait pas C1).
- Les refus `Side` à place nulle viennent de la fenêtre de 3 s, où la ligne touche un bord quelque part.
