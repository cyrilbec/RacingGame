# Contrat — classes de contrôles et mode chantier

Lu par les prompts 01, 02, 19, 20. Un prompt peut ajouter, pas renommer.

## Trois classes

| Classe | Définition | Appel | Pendant le chantier |
|---|---|---|---|
| Invariant | Ne compare aucune mesure d'une voiture livrée ou d'Imola à un nombre littéral : déterminisme, 0 allocation, cadence, contrats, architecture, frontière, rejeu, schémas, formules sur cas synthétique, voitures `Legacy` ou synthétiques. | `Run` | Doit passer. Jamais modifié, jamais reclassé pour faire passer. |
| Réglage | Compare à un nombre littéral ou à une bande une mesure faite sur un manifeste livré (`src/RacingGame.Client/vehicles/*/vehicle.json`), sur `surfaces.json` ou sur `imola_2024`. | `RunTuned` | Rapporte `ECART`, ne compte pas en échec. |
| Empreinte | `src/RacingGame.Physics.Headless/fingerprints/solver.json` et autres références régénérables. | inchangé | Régénérée par le prompt qui change le comportement. |

Contrôle mixte (un invariant et un nombre de réglage dans la même méthode) : le scinder en deux contrôles si cela tient en moins de 20 lignes ; sinon `RunTuned`, noté « mixte » dans `tri-controles.md`.

## Mode chantier

- Marqueur : `src/RacingGame.Physics.Headless/fingerprints/chantier-calibrage.marker` (fichier texte d'une ligne, commité). Le dossier se résout comme pour `solver.json`.
- `void RunTuned(string name, Action test)` dans `Program.cs`, à côté de `Run` (l.733) : même filtre (`CheckFilter.Matches`), même répartition `RG_SHARD`, même compteur `executed`.
  - Marqueur absent : identique à `Run` (`PASS` ou `FAIL`).
  - Marqueur présent : réussite → `PASS  [x s] nom` ; exception → `ECART [x s] nom: message`, compteur `gaps++`, `failures` inchangé.
- Fin de processus : ligne `ECARTS : <gaps>` si le marqueur est présent. Le code de retour ne dépend que de `failures`.
- `tools/verify-quick.ps1` : après les échecs, une ligne `ECARTS : n` (total des lots) ; liste triée des libellés dans `artifacts/verification/ecarts.txt`.
- `tools/verify.ps1` sans `-HeadlessOnly` : échoue d'emblée si le marqueur existe (« mode chantier ouvert »).
- Contrôle invariant à ajouter : `Run("mode chantier : RunTuned rapporte sans échouer, Run échoue", …)`.

## Empreintes et références régénérables

- Après tout changement de manifeste, de surface, de circuit ou de solveur : relancer le headless avec `--update-fingerprints` (`Program.cs` l.61 ; `src/RacingGame.Physics.Headless/README.md`, l.187-190), puis commiter `solver.json`.
- Changement de code du solveur : incrémenter aussi `SolverRevision.Current`.
- Avant de régénérer : le contrôle de déterminisme et celui d'allocation doivent passer ; une empreinte ne se régénère pas pour masquer un non-déterminisme.

## Commandes de régénération

Trois références régénérables dans le projet Headless (commandes depuis la racine ; `H` = `dotnet run --project src/RacingGame.Physics.Headless -c Release --`).

| Référence | Commande exacte | Contrôle sans changement |
|---|---|---|
| `src/RacingGame.Physics.Headless/fingerprints/solver.json` (empreintes et allocations de chaque véhicule) | `$env:RG_ONLY="Empreinte"; H --vehicles src/RacingGame.Client/vehicles --update-fingerprints` | Diff vide (hors fins de ligne CRLF/LF). |
| `src/RacingGame.Client/stages/imola_2024/rubber.bin` et `rubber` de `stage.json` (carte de gomme, lue par `gomme Imola : carte de référence et distribution`) | `H --vehicles src/RacingGame.Client/vehicles --stages src/RacingGame.Client/stages --build-rubber-map --stage imola_2024` | **Diff non vide** : la carte commitée date d'avant le solveur actuel (`depositPerJoule` 2.0917398E-06 devient 2.0540626E-06, `marblesPerJoule` 2.4608707E-06 devient 2.6118687E-06, `rubber.bin` +4 Ko). Non régénérée au prompt 01 ; à régénérer seulement par un prompt qui change le comportement de la gomme ou du solveur. |
| `src/RacingGame.Client/stages/imola_2024/water.bin` et `water` de `stage.json` (carte de drainage) | `H --vehicles src/RacingGame.Client/vehicles --stages src/RacingGame.Client/stages --build-drainage-map --stage imola_2024` | Diff vide. |

Les hashes littéraux du projet Headless (`ReplayHash.Sha256Hex("")`, `"abc"`) sont des constantes SHA-256 standard, pas des références régénérables. Aucune empreinte JSON de véhicule hors `solver.json`.

## Fermeture (prompt 19)

Pour chaque `ECART` restant, une seule issue, notée dans `tri-controles.md` :

1. **Atteint** : la mesure est dans la cible, plus rien à faire.
2. **Rattaché** : le nombre littéral devient une cible du fichier de la voiture (contrat-cibles), avec sa confiance.
3. **Réexprimé** : le contrôle compare à une valeur dérivée du manifeste (relation physique), plus à un littéral ; il redevient `Run`.
4. **Supprimé** : le contrôle ne vérifiait qu'une valeur d'un ancien réglage ; raison écrite en une ligne.

Interdit : élargir une bande jusqu'à la valeur mesurée sans source.
