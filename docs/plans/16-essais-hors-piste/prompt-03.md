# Prompt 03 — Rapport hors piste depuis un replay

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-essais.md](contrat-essais.md).

- **But** : transformer un essai enregistré en quelques chiffres comparables aux références headless (arrêt dans le gravier et le sable, enfoncement, poussée du sol, couple volant, salissure, débris).
- **Départ** : `src/RacingGame.Physics.Headless/Program.cs` (options `--record`, `--stage`), `ReplayScenarios`, télémétrie de roue (`SinkageMeters`, `SoilResistanceNewtons`, `TireContamination`) et couple au volant publiés par la session.
- **Option** `--offtrack-report` selon le contrat : re-simulation avec la même `PhysicsSession` que le client, détection des sorties et des passages sur vibreur, une ligne par événement, `--csv` facultatif. Les débris déposés se lisent sur la grille de `TrackRubberState` (différence avant/après), sans nouveau champ de télémétrie si possible.
- **Scénario headless** (nouveau `*Scenarios.cs`) : replay synthétique enregistré dans le test (piste plate, entrée dans le gravier à 150 km/h en roue libre) ; le rapport donne une sortie, `Gravel`, distance et décélération dans les bornes de `SoilScenarios`, arrêt `oui` ; un replay sans sortie donne zéro ligne ; un replay altéré est refusé avec un code non nul.
- **Docs** : `docs/replay.md` (ligne de commande du headless) et `tools/README.md` si un script d'appoint est ajouté.
- **Compte rendu** : sortie du rapport sur le replay du scénario.
