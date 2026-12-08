# Tour optimal : outil Python hors ligne

Contrats : `docs/plans/97-tour-optimal/contrat-export.md` et `contrat-modele.md`. Jamais appelé par la suite headless ni par le jeu.

## Installation

`python -m pip install -r tools/ai/optimal_lap/requirements.txt` (versions épinglées, roues binaires Windows et Linux ; vérifié avec Python 3.15, Windows).

## Commandes

- `python tools/ai/optimal_lap/cli.py identify <dossier>` : lit `ident.json` et `vehicle.json` de `artifacts/optimal/<stage>/<vehicule>/`, écrit `model.json` (géométrie, pneus par essieu, aéro `F = c·v²`, enveloppes moteur et frein lissées). Code de retour 1 si un résidu RMS relatif dépasse 5 %.
- `validate`, `solve` : prompts 04 et 05.

## Fichiers

- `model.py` : fonctions pures CasADi (charges, formule magique, ellipse, appui, enveloppes), évaluables en numérique ou en symbolique.
- `identify.py` : ajustement moindres carrés multi-départs (essieu = deux roues de charge égale).
- `test_model.py` : `python -m pytest tools/ai/optimal_lap`.
