# Contrat — scénario D1 « VoitureLente »

Version courte de C1, pour itérer en quelques minutes et dire pourquoi une IA ne passe pas.

## Mise en place

- Circuit, véhicule, graine et « joueur » (pilote historique, rythme 1) : ceux de C1.
- Grille : le joueur devant, 3 IA de `AiRoster` avec perception derrière lui.
- Durée : 3 tours.

## Mesures

| Mesure | Définition |
|---|---|
| `Passed` | IA classées devant le joueur à la fin du 2e tour du joueur |
| `FollowSeconds` | par IA, temps en mode `Follow` avec le joueur pour cible, avant de le passer |
| `Attacks` | attaques lancées sur le joueur |
| `Aborts` | attaques abandonnées, par cause : `Braking` (point de freinage), `Side` (côté plus libre), `Time` (`AttackMaxSeconds`), `Lost` (cible trop loin ou disparue), `Other` (autre mode prioritaire) |
| `Refused` | pas de décision où une attaque est refusée, par cause : `Cooldown`, `Speed`, `Range`, `Braking`, `Gain`, `Side` |
| `ContactEpisodes`, `Losses` | comme C1 |

## Seuils

`Passed` = 3, `ContactEpisodes` = 0, `Losses` = 0. Les autres mesures sont affichées, sans seuil.

Si D1 passe avant tout changement : porter la grille à 8 IA (`Passed` = 8). S'il passe encore : `Bloqué (échec : …)` avec les chiffres.

## Compteurs

`Aborts` et `Refused` viennent de compteurs `internal` de `RacecraftPlanner` (tableaux alloués au constructeur, remis à zéro par `Reset`, aucune allocation dans `Decide`, aucune décision qui en dépende).
