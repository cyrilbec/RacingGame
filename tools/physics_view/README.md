# Visualisation 3D de la physique

Page web locale qui montre ce que fait chaque organe d'une voiture pendant une manœuvre, avec des explications pour quelqu'un qui ne connaît pas la mécanique. Rien n'est ajouté au jeu : le vrai solveur joue la manœuvre à 1 000 Hz, l'outil l'enregistre à 100 Hz et la page la rejoue.

```powershell
python -I tools/physics_view/view.py
```

Le premier lancement compile l'outil et enregistre les huit manœuvres des véhicules. Les suivants ne réenregistrent que si le solveur, l'outil ou le manifeste du véhicule a changé.

Options : `--vehicle <id>` (un seul véhicule), `--rebuild` (tout réenregistrer), `--port <n>` (8765 par défaut, un port libre s'il est pris), `--no-open` (sans ouvrir le navigateur). Le serveur n'écoute que sur `127.0.0.1`. Prérequis : SDK .NET, Python, un navigateur avec WebGL 2.

## Lire la page

- Huit rubriques : vue d'ensemble, poids, pneus, suspension, moteur et boîte, freins, air, direction. Un clic sur un organe ouvre sa fiche : son rôle, ce qu'il fait à cet instant, ses mesures et sa courbe.
- Ralenti jusqu'à 1/10, retour en arrière sur la frise, image par image aux flèches du clavier.
- « Mouvements × 2 » agrandit les déplacements de la caisse et des suspensions. Les chiffres restent ceux du solveur.
- Les flèches d'effort des pneus, des suspensions et de l'air ont la même échelle. Celles du poids et de l'inertie ont la leur.
- Adresse directe : `?vehicle=…&maneuver=…&view=…&part=…&t=…&camera=three|side|front|top` (lecture en pause si `t` est donné).

## Ce qui vient du solveur, ce qui est dessiné

| Élément | Source |
|---|---|
| Position de la caisse et des roues, bras de suspension, efforts, températures, régime, couples | état du solveur |
| Part du ressort, de l'amortisseur, de la barre et du troisième ressort | différences d'appels aux fonctions du solveur ; le frottement sec est compté avec l'amortisseur |
| Position du moteur et de la boîte | [`layout.json`](layout.json), indicative, sauf si le manifeste place une masse `engine`, `gearbox` ou `fuel` |
| Forme des organes, vitesse des arbres, torsion visible des barres | schéma |

## Fichiers

- [`view.py`](view.py) : enregistrement et serveur local ; tests dans [`test_view.py`](test_view.py).
- `web/` : `main.js` (page), `car.js` et `shapes.js` (voiture en 3D), `texts.js` (textes et fiches), `data.js` (lecture des enregistrements), `chart.js`, `colors.js`.
- `web/vendor/three/` : three.js 0.188.0, licence MIT jointe.
- Manœuvres, pilote et canaux : `src/RacingGame.Harness/PhysicsView/` ; commande `--physics-view` de `RacingGame.DevTools`. Un canal renommé ou retiré change `PhysicsViewClip.Version` et `VERSION` dans `web/data.js`.

Nouvelle voiture : elle apparaît seule dans la liste. Ajouter sa ligne dans `layout.json` si son moteur n'est pas à la place par défaut.
