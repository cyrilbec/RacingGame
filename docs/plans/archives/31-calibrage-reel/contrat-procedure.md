# Contrat — procédure de calibrage et droits

Lu par les prompts 08 à 18. Détail de chaque étape : `docs/vehicle-calibration.md`, section « Procédure » (l.33-85), à lire par plage.

## Étapes, leviers, mesures

Clés sous `physics` de `src/RacingGame.Client/vehicles/<id>/vehicle.json`. Commandes : tableau « Outils » de `docs/vehicle-calibration.md` (l.12).

| Étape | Leviers | Mesure | Cibles |
|---|---|---|---|
| 1 Masses | `massComponents` | `--calibrate <id>` | E6, fiche `SPECIFICATIONS.md` |
| 2 Ligne droite | `engine`, `gearbox`, `differentials`, `aerodynamics` (traînée), raideur et pic longitudinaux du pneu | `--calibrate <id>` | E1-E5 |
| 3 Pneu, forme | `tires.frontModel`, `tires.rearModel`, `tires.compounds`, par `tools/tire_sheet.py` et `tools/tire_sheets/*.json` (`tools/README.md`) | banc de limite | L1-L7 |
| 4 Grip puis appui | `tires.lateralGrip`, sensibilité à la charge, `nominalLoadNewtons` ; puis `aerodynamics` (appui, balance) | cercles 40 m et 160 m | D1, D2 |
| 5 Équilibre et transitoire | `suspension`, `differentials`, inerties de `massComponents`, `steering` | `HandlingBench`, banc de limite | D6-D10, L8-L12 |
| 6 Freinage | `frontBrakeTorqueNm`, `rearBrakeTorqueNm` | `--calibrate <id>`, `CAL_TRAIL=1` | D3-D5 |
| 7 Aides | `driverAids` | `VerifyDriverAids` | A1-A4 |
| 8 Recoupement | aucun | `--stage imola_2024 --lap <id>` avec `LAP_QSS_ONLY=1` | groupes `qss`, `track` |

Scénarios d'itération d'une voiture : `RG_ONLY="calibrage réel : <id>|banc réel : <id>|banc de limite : <id>"`.

## Règles

1. **Un levier à la fois.** Mesurer avant et après. Chaque retouche = une ligne dans `contrat-journal.md`.
2. **Plages réelles.** Toute valeur modifiée a une source ou un calcul écrit dans le `SPECIFICATIONS.md` de la voiture (tableau « réel contre mod »). Une valeur hors plage réelle pour atteindre une cible est interdite.
3. **Ordre.** Une étape ne retouche pas un levier d'une étape antérieure ; si elle le doit, elle remesure les cibles de cette étape.
4. **Jamais sur le chrono.** Les groupes `qss` et `track` ne servent pas à ajuster la voiture. QSS hors bande : revenir à l'essai isolé responsable (pointe → 2, virages lents → 4, rapides → appui, freinages → 6). Essais isolés tous dans leur bande et QSS hors bande : le noter au journal pour le prompt 16, ne pas toucher la voiture.
5. **Cibles.** Seules les cibles `sourced`, `derived`, `validated` s'ajustent. Cible jugée fausse : ne pas la modifier ; ligne « cible contestée » au journal (mesure, fait qui la contredit), puis continuer.
6. **Budget.** 12 mesures au plus par étape. Au-delà : s'arrêter, écarts restants au journal, statut `Fait` si les invariants passent.

## Droit de modifier le solveur

Autorisé seulement si une cible bloquante reste hors bande aux deux bornes de la plage réelle de chaque levier de l'étape (les deux mesures figurent au journal). Alors :

- physique pure : une loi qui existe dans la littérature (source citée), aucun effet synthétique, aucun terme ajouté pour le ressenti, aucun cas particulier par voiture dans le code ;
- nouveau paramètre = bloc ou clé facultatifs du manifeste (`vehicle.schema.json`, `VehicleConfigLoader`) ; absent, le comportement est identique au bit à l'ancien ;
- règles de `docs/ARCHITECTURE.md` (l.26) : 0 allocation dans `Step`, ni interface, ni virtuel, ni LINQ, SI et ISO 8855, sous-systèmes `internal sealed` ;
- `SolverRevision.Current` incrémenté ; un contrôle invariant (`Run`) vérifie la loi sur un cas synthétique à valeur connue ;
- `docs/PHYSICS.md` ou `docs/tire-model.md` mis à jour dans le même prompt.

## Fin de chaque prompt de calibrage

- Empreintes régénérées (`--update-fingerprints`) et commitées avec le manifeste.
- Validation headless : 0 `FAIL`. Nombre d'`ECARTS` relevé ; tout écart nouveau sur un contrôle étranger au sous-système retouché reçoit une ligne de diagnostic au journal.
- `tools/validate_vehicle_schema.py` et `tools/tire_sheet.py --check` passent.
- Journal complété (retouches, nombre d'`ECARTS`) ; ligne « Acquis » proposée : `- Prompt NN : journal.`
