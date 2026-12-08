# Tour optimal : outil Python hors ligne

Contrats : `docs/plans/97-tour-optimal/contrat-export.md` et `contrat-modele.md`. Jamais appelé par la suite headless ni par le jeu.

## Installation

`python -m pip install -r tools/ai/optimal_lap/requirements.txt` (versions épinglées, roues binaires Windows et Linux ; vérifié avec Python 3.15, Windows).

## Commandes

- `python tools/ai/optimal_lap/cli.py identify <dossier>` : lit `ident.json` et `vehicle.json` de `artifacts/optimal/<stage>/<vehicule>/`, écrit `model.json` (géométrie, pneus par essieu, aéro `F = c·v²`, enveloppes moteur et frein lissées). Code de retour 1 si un résidu RMS relatif dépasse 5 %.
- `validate <dossier>` : g-g-v du modèle (`ayMax`, `axMax`, `axMin` à 20, 35, 50, 65 m/s) contre `ggvWarm` de `ident.json`, tableau des écarts, code 1 au-delà de 3 % (lance `identify` si `model.json` manque).
- `solve` : prompt 05.

## Fichiers

- `model.py` : fonctions pures CasADi (charges, formule magique, ellipse, appui, enveloppes), évaluables en numérique ou en symbolique.
- `identify.py` : ajustement moindres carrés multi-départs (longitudinal : deux roues de charge égale ; latéral : roues intérieure et extérieure, part de roulis effective), charges en manœuvre (`loads`), équilibre de lacet.
- `validate.py` : enveloppe g-g-v du modèle (états stationnaires).
- `reduce_example.py` : réduit un export en exemple (`examples/`, ~28 Ko par voiture, essais de `test_validate.py`).
- `test_validate.py`, `test_model.py` : `python -m pytest tools/ai/optimal_lap`.
