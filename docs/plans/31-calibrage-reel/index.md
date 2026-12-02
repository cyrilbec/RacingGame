# Chantier « calibrage-reel » — index

Orchestrateur : Haiku, thinking low

Objectif : trois voitures réalistes (sec, pluie, volant), calées sur des données réelles sourcées, sans blocage sur les contrôles chiffrés.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 31-calibrage-reel

## Règles communes

- Chantier ouvert de 01 à 19 : `RunTuned` rapporte `ECART` sans échouer ; réussite = 0 `FAIL` ; contrôles `Run` intouchables.
- Manifeste, surface, circuit ou solveur modifié : empreintes régénérées (solveur : `SolverRevision` aussi).
- Une cible ne change qu'avec sa source ; aucun ajustement sur le chrono.
- Acquis : 01-06, 80 octets au plus ; 07-21, `- Prompt NN : journal.` (détail dans `contrat-journal.md`).
- Validation : `RG_ONLY` puis headless complet à chaque prompt, Godot au 21.

## Contrats figés

- [contrat-tests.md](contrat-tests.md) : classes de contrôles, marqueur.
- [contrat-cibles.md](contrat-cibles.md) : `targets/<id>.json`.
- [contrat-limite.md](contrat-limite.md) : mesures L1-L12.
- [contrat-procedure.md](contrat-procedure.md) : étapes, droits.
- [contrat-journal.md](contrat-journal.md) : journal des prompts.

## Acquis

- Prompt 01 : mode chantier, RunTuned en ECART ; seuil budget 2,5 ms.
- Prompt 02 : 36 réglages en RunTuned ; tri dans tri-controles.md.
- Prompt 03 : bandes en targets/*.json, schéma et invariants.
- Prompt 04 : E6 masse et P1 pole sourcés ; reste estimé.
- Prompt 05 : E6 AMG et Cup sourcées ; reste estimé.
- Prompt 06 : L1-L12, --limit, GT3 R L1 8° L10 140°.
- Prompt 07 : journal.
- Prompt 08 : GT3 R E1-E6 dans la bande ; SolverRevision 3.
- Prompt 09 : GT3 R L1-L7 dans la bande ; pneu aligné ; L9-L10 hors bande.
- Prompt 10 : L9 et L10 hors bande, renvoyés au 11 ; tour pilote 316 essais.
- Prompt 11 : essai consigné ; L1, L5, L6, L11 validés ; défauts → 18.
- Prompt 12 : AMG E6, L1-L9, D1-D2 tenus ; L10 et D4 renvoyés.
- Prompt 13 : AMG freinage ajusté (63 % AV) ; D4 tenu ; ABS à cycles → 19.
- Prompt 14 : Cup masse 1145 kg, pneu aligné ; L10 et pluie W1/W12/W13 → 17.
- Prompt 15 : Cup châssis tenu, sans retouche ; L10 contestée → 16.
- Prompt 16 : journal.
- Prompt 17 : journal.
- Prompt 18 : journal.
- Prompt 19 : marqueur supprimé ; 41 contrôles traités (26 atteints, 9 rattachés, 6 réexprimés).

## Prompts

- [Prompt 01 — Mode chantier](prompt-01.md) — Fait — échecs temps réel ignorés par décision (rendu Blender concurrent)
- [Prompt 02 — Tri des contrôles](prompt-02.md) — Fait — sortie -HeadlessOnly code 1 (filtre isolés, préexistant)
- [Prompt 03 — Cibles en données](prompt-03.md) — Fait — code 1 préexistant (filtre isolés)
- [Prompt 04 — Références GT3 R](prompt-04.md) — Fait
- [Prompt 05 — Références AMG et Cup](prompt-05.md) — Fait
- [Prompt 06 — Banc de limite](prompt-06.md) — Fait
- [Prompt 07 — Audit de départ](prompt-07.md) — Fait — FAIL eau (timing) ignoré par décision
- [Prompt 08 — GT3 R : ligne droite](prompt-08.md) — Fait
- [Prompt 09 — GT3 R : pneu sec](prompt-09.md) — Fait
- [Prompt 10 — GT3 R : châssis](prompt-10.md) — Fait
- [Prompt 11 — GT3 R : essai et retouches](prompt-11.md) — Fait — essai consigné, défauts renvoyés au 18
- [Prompt 12 — AMG : ligne droite, pneu](prompt-12.md) — Fait
- [Prompt 13 — AMG : châssis](prompt-13.md) — Fait
- [Prompt 14 — Cup : ligne droite, pneu](prompt-14.md) — Fait
- [Prompt 15 — Cup : châssis](prompt-15.md) — Fait
- [Prompt 16 — Circuit Imola](prompt-16.md) — Fait — 8 ECART attendus, 0 FAIL
- [Prompt 17 — Mouillé](prompt-17.md) — Fait — ECART Cup W1 lat 0,955 → 19
- [Prompt 18 — Retour de force](prompt-18.md) — Fait — F1 GT3 R et AMG hors bande (fa2e626) ; essais Moza à faire
- [Prompt 19 — Fermeture du chantier](prompt-19.md) — Fait — 8 FAIL d'environnement acceptés (accord utilisateur)
- [Prompt 20 — Revue](prompt-20.md) — À faire — dépend de 19
- [Prompt 21 — Finalisation](prompt-21.md) — À faire — dépend de 20
