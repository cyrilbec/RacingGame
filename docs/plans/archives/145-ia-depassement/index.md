# Chantier « ia-depassement » — index

Orchestrateur : Haiku, thinking low

Objectif : les IA dépassent une voiture lente sans rester bloquées derrière elle (C1 du plan 142 passe).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 145-ia-depassement

## Règles communes

- Branche `feature/ia-depassement`, partie de `feature/ia-finition` (pas de `main`) ; fusion dans `feature/ia-finition` après essai en jeu.
- Validation : `-Palier unit,architecture` et les scénarios nommés avec `-Only` ; pas de palier `reference` entier.

## Contrats figés

- [contrat-scenario.md](contrat-scenario.md) : scénario D1 « VoitureLente », mesures, seuils et compteurs.

## Acquis

- Prompt 01 : D1 (grille portée à 8 IA) : `Passed` = 4/8, 0 contact ; 44 attaques sur 45 abandonnées avant recouvrement, 29 `Side` (toutes par le bord de piste, 26 à moins de 0,5 m près) et 13 `Braking`, puis 3 à 6 s d'attente.
- Prompt 01, hypothèse : la marge manquante est de l'ordre de la demi-largeur retirée deux fois par `SelfAt` ; les refus à place nulle viennent de la fenêtre de 3 s.
- Prompt 02 : la cause était le plafond de suivi ; approche à 3 m + 0,1 s et place jugée sur la manœuvre : D1 8/8, 0 contact, 0 perte ; C2, C4, R1 à R8 passent.
- Prompt 02 : la demi-largeur retirée deux fois reste en l'état (la corriger en plus donne D1 7/8) ; C1 à confirmer au prompt 03.
- Prompt 03 : C1 passe sans toucher à la marge ; `SelfAt` laissé en l'état.
- Prompt 04 : derrière une voiture plus lente, 3 m + 0,1 s ne tient pas un freinage surprise ; +0,2 s au-delà de 30 m/s et âge de la vue (D1 8/8, C1 verts).
- Prompt 04 : sur D1 les passes viennent de l'écart entre la ligne des IA et celle du joueur, pas des attaques (27/27 abandonnées en Side) : point ouvert.
- Correctif final (`a0afd81a`) : vitesse à 92 % de l'adhérence tant que la voiture change de trajectoire au freinage ou en virage ; la défense garde le plafond de suivi. IaCourse 13/13 (C1, D1, R1).
- Prompt 05 : contrôles passés ; essai en jeu non fait (fusion demandée par l'utilisateur avant essai).

## Prompts

- [Prompt 01 — Scénario D1 et diagnostic](prompt-01.md) — Fait
- [Prompt 02 — Les attaques aboutissent](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Marge latérale retirée une seule fois, puis C1](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Revue](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Finalisation](prompt-05.md) — Fait — dépend de 04
