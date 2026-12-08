# Prompt 03 — Outil Python et identification du modèle

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-export.md](contrat-export.md), [contrat-modele.md](contrat-modele.md).

- Objectif : créer `tools/ai/optimal_lap/` (`requirements.txt` épinglé, `cli.py`, `identify.py`, `model.py`, `README.md`) et la commande `identify` qui écrit `model.json` (pneus par essieu, aéro, enveloppe moteur et frein, géométrie).
- Installation : `python -m pip install -r tools/ai/optimal_lap/requirements.txt` ; versions épinglées (`casadi`, `numpy`, `scipy`) vérifiées installables sous Windows et Linux (roues binaires).
- `model.py` : fonctions pures du contrat (charges, efforts des pneus, ellipse, appui, enveloppe) écrites une fois en CasADi symbolique et évaluables en numérique (mêmes expressions pour `validate` et `solve`).
- Essais Python : `tools/ai/optimal_lap/test_model.py` (`python -m pytest tools/ai/optimal_lap`) : formule magique au pic (α* tel que dFy/dα = 0) ; ajustement sur des données synthétiques générées par le modèle lui-même : paramètres retrouvés à 1 % près ; charges : somme = m·g·cos(slope) + appui à vitesse et accélération nulles.
- Lancer `identify` sur les deux exports du prompt 02 ; rapporter les paramètres ajustés et le résidu relatif (RMS) par essieu.
- Scénarios d'itération : `pytest` ci-dessus ; aucun scénario headless.
- Critère de sortie : tests verts ; résidu RMS ≤ 5 % par essieu (sinon `Bloqué (échec : …)` avec le tableau).
