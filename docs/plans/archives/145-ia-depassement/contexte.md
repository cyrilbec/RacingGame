# Contexte — les IA dépassent une voiture lente

## Symptôme

Derrière un joueur lent, les IA restent bloquées. Sur C1 (`CourseSeizeIa`, 16 IA à environ 125 s au tour, « joueur » au pilote historique à 145 s), le rapport `LapMedian` / `T_seul` vaut 1,144 pour un seuil de 1,05. Environ 80 % du temps perdu se passe en mode `Follow` plafonné. Avec un joueur au pilote à la limite, le rapport tombe à 1,021 : la cause est le dépassement, pas le rythme des IA.

## Réussi si

- C1 passe (rapport ≤ 1,05, seuils de contacts et de pertes inchangés).
- C2, C4 et R1 à R8 passent toujours.
- En jeu (Porsche Cup à Sebring) : en roulant nettement moins vite que les IA, elles passent en quelques virages, sans contact.

## Ce qui est déjà su

- `ShiftRateMps` et `PlanPeriodSeconds` aux extrêmes : sans effet sur C1.
- `TacticalPlanner.SelfAt` retire deux fois la demi-largeur de la voiture (le couloir de la ligne la retire déjà). Défaut réel, mais le corriger seul ne change pas C1 et dégrade R3, R5, R7 et `LesIaRoulent`.
- La cause du blocage n'est pas établie. Hypothèses, à départager par le prompt 01 : attaques abandonnées au point de freinage avant recouvrement (puis attente de 3 à 6 s) ; côté jugé jamais libre ; attaque jamais lancée.

## Décisions

- Choix de l'utilisateur : ouvrir ce chantier plutôt que changer le joueur de C1 ou assouplir un seuil.
- Le correctif vise le planificateur de course (`RacecraftPlanner`), pas les scénarios.
- La branche part de `feature/ia-finition` : le code visé n'est pas sur `main`.
