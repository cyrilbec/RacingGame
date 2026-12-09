# Tour optimal : outil Python hors ligne

Contrats : `docs/plans/97-tour-optimal/contrat-export.md` et `docs/plans/97-tour-optimal/contrat-modele.md`. Jamais appelé par la suite headless ni par le jeu.

## Installation

`python -m pip install -r tools/ai/optimal_lap/requirements.txt` (versions épinglées, roues binaires Windows et Linux ; vérifié avec Python 3.15, Windows).

## Commandes

- `python tools/ai/optimal_lap/cli.py identify <dossier>` : lit `ident.json` et `vehicle.json` de `artifacts/optimal/<stage>/<vehicule>/`, écrit `<dossier>/model.json` (géométrie, pneus par essieu, aéro `F = c·v²`, enveloppes moteur et frein lissées). Code de retour 1 si un résidu RMS relatif dépasse 5 %. Les efforts sont ramenés à la gomme de référence (division par `gripFactor` de `ident.json`) : sans cela le résidu mesure la dérive thermique des essais, pas la forme de la courbe.
- `validate <dossier>` : g-g-v du modèle (`ayMax`, `axMax`, `axMin` à 20, 35, 50, 65 m/s) contre `ggvWarm` de `ident.json`, tableau des écarts, code 1 au-delà de 3 % (lance `identify` si `<dossier>/model.json` manque).
- `solve <dossier> [--verbose]` : lit `<dossier>/track.json`, `<dossier>/model.json`, `vehicle.json` (lance `identify` si `<dossier>/model.json` manque), résout le temps minimal (collocation de Legendre degré 3, boucle périodique, IPOPT), écrit `<dossier>/trajectory.json` (sans durée ni journal : identique au bit près d'une résolution à l'autre), affiche statut, itérations, `theoreticalLapSeconds` et durée. Code de retour 1 si IPOPT ne converge pas (même après la continuation plat sans transfert → sans 3D → complet). Mesuré (16 cœurs, `MLTP_THREADS` = 8 par défaut) : GT3 R / Imola 97,08 s en 220 s (550 itérations) ; Mercedes / Sebring 110,66 s en 131 s (312 itérations).

## Fichiers

- `model.py` : fonctions pures CasADi (charges, formule magique, ellipse, appui, enveloppes), évaluables en numérique ou en symbolique.
- `identify.py` : ajustement moindres carrés multi-départs (longitudinal : deux roues de charge égale ; latéral : roues intérieure et extérieure, part de roulis effective), charges en manœuvre (`loads`), équilibre de lacet.
- `mltp.py` : problème de temps minimal (`Dynamics` : équations d'un point, `Problem` : collocation, départ quasi-statique, résolution), `solve(dossier)`.
- `validate.py` : enveloppe g-g-v du modèle (états stationnaires).
- `reduce_example.py` : réduit un export en exemple (`examples/`, ~38 Ko par voiture, essais de `test_validate.py`).
- `test_mltp.py` (cercle, stade contre point-masse, déterminisme, continuation), `test_validate.py`, `test_model.py` : `python -m pytest tools/ai/optimal_lap`.
