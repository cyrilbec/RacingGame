# Chantier « gomme sur la piste et traces de glisse » — index

Orchestrateur : aucun (une session par prompt)

Objectif : carte de gomme (gomme fine et billes) en coordonnées route, déposée par le solveur et qui module l'adhérence ; carte de référence par circuit, état de piste par session, rendu de la gomme et des traces de glisse, rejeu déterministe. Sans bloc `rubber` ou avec la piste « neuve », adhérence identique à aujourd'hui (détail dans [contexte.md](contexte.md)).

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/02-gomme-piste/index.md`, sur la branche `feature/gomme-piste`. Lis seulement cet index, le fichier du prompt et les contrats qu'il cite ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/gomme-piste`.
- Godot seulement aux prompts 05 et 06 (script ciblé) et 09.
- Nouveaux scénarios dans un nouveau `*Scenarios.cs` propre au prompt, inscrits au catalogue de `src/RacingGame.Physics.Headless/README.md` (procédure : `docs/CONTRIBUTING.md`, « Ajouter un scénario headless »).
- Repères : ISO 8855 dans la physique (+X avant, +Y gauche, +Z haut) ; `CoordinateConverter` pour Godot `(x, y, z) → (-y, z, -x)`.
- Compte rendu : lister les scénarios ajoutés.

## Contrats figés

Signatures figées ; chaque prompt lit ceux qu'il cite.

- [contrat-physique.md](contrat-physique.md) : `RubberGrid`, `RubberSettings`, `TrackRubberState`, formule d'adhérence.
- [contrat-session.md](contrat-session.md) : `SkidMarkSample`, `SkidMarkQueue`, `SkidMarkSettings`, puissance de glissement.

## Acquis

- Prompt 01 · Grille RRB1 et adhérence validées (piste neuve identique, sec +3,20 %, billes −29,53 %, pluie −10,04 % sur un rayon de 100 m).
- Prompt 04 · Espacement de 5 cm, file SPSC et freinage ABS de 45 à 22 km/h validés (8 rubans pour 8 cycles).
- Prompt 02 · Dépôt et balayage, tour d'ovale rejoué au bit près, refus d'une annexe altérée et compatibilité des anciens rejeux.
- Prompt 05 · Godot a rendu 75 quads répartis en rubans continus et hachés.
- Prompt 06 · Godot a rendu la surcouche de 122 585 triangles et produit les deux captures d'Imola.
- Prompt 03 · Carte Imola RRB1 de 9 881 × 192 cellules. Gomme moyenne de 0,662 sous les roues et 0,000 à 4 m, rapport de billes extérieur/intérieur de 3,86.
- Prompt 08 · Neuve, Essais et Course sont persistants par circuit. Le test Godot vérifie la transmission de Course à la scène de conduite.
- Prompt 09 · Validation complète réussie avec la physique, Godot et le rejeu. La projection accélérée conserve l'empreinte de la carte. Le ressenti d'adhérence, le scintillement en roulage et le retour de force matériel restent à vérifier en jeu sur Imola.

## Prompts

- [Prompt 01 — Modèle de données et adhérence](prompt-01.md) — Fait
- [Prompt 04 — Émission des traces de glisse](prompt-04.md) — Fait
- [Prompt 02 — Dépôt dans le solveur et rejeu](prompt-02.md) — Fait
- [Prompt 05 — Rendu des traces de glisse](prompt-05.md) — Fait
- [Prompt 06 — Rendu de la gomme sur la piste](prompt-06.md) — Fait
- [Prompt 03 — Outil de carte de référence et carte d'Imola](prompt-03.md) — Fait
- [Prompt 08 — État de piste dans le menu](prompt-08.md) — Fait
- [Prompt 09 — Validation complète et cohérence](prompt-09.md) — Fait
