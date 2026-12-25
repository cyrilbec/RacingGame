# Visualisation de l'apprentissage des IA

Page web locale qui montre comment l'IA apprend un circuit : les 15 voitures de chaque génération, ce que l'IA en retient, où elle gagne du temps et où elle se perd. En direct pendant un calcul, ou après coup.

```powershell
python -I tools/ai_learning/learning.py                                              # apprentissages déjà faits
python -I tools/ai_learning/learning.py --learn long_beach porsche_992_gt3_cup       # en lance un et le montre en direct
```

`--learn` part de zéro, travaille dans `artifacts/ia-apprentissage/` et ne livre rien au jeu. Ctrl+C l'arrête ; la même commande le reprend. Une fois fini, elle en recommence un.

Options : `--generations <n>` (16 par défaut ; une ligne livrée en fait 40, puis 20 fines), `--threads <n>` (tous les fils sauf un par défaut ; en laisser pour jouer ou travailler à côté), `--port <n>` (8766, un port libre s'il est pris), `--no-open`. Le serveur n'écoute que sur `127.0.0.1`. Prérequis : SDK .NET, Python, un navigateur.

## Ce que la page montre

| Vue | Contenu |
|---|---|
| Les essais | Les voitures d'une génération, rejouées ensemble. Bleue : ce que l'IA sait faire. Orange : meilleur essai. ✕ : voiture perdue. L'échelle du haut donne l'écart à l'IA au même endroit du tour. |
| Temps gagné | Temps médian des essais par zone, comparé au début de l'étape |
| Trajectoire | Ligne du début de l'étape et ligne apprise |
| Vitesse en virage, Freinage | Réglages appris par rapport à la théorie, là où ils agissent |
| Voitures perdues | Endroits où des voitures ont été perdues depuis le début de l'étape |

- Un clic sur un essai du tableau le suit de près ; en jaune, les zones où il a le plus pesé dans ce que l'IA retient.
- **Temps jugé** : temps au tour moyen plus les pénalités (mur, sortie, écart à la ligne). C'est la note de la recherche, pas un chrono.
- Affinage large (pneus chauds) et affinage fin (pneus dans l'état du jeu) n'ont pas les mêmes conditions : leurs temps ne se comparent pas.
- Adresse directe : `?session=…&gen=…&mode=cars|gain|line|speed|brake|losses&t=…&view=follow&pick=…`.

## D'où viennent les données

`--ai-limit` relève chaque génération à côté de l'état du couple, dans toutes ses utilisations. La page cherche `artifacts/ia-limite/` (lignes destinées au jeu) et `artifacts/ia-apprentissage/` dans toutes les copies de travail du dépôt.

| Fichier | Contenu |
|---|---|
| `<couple>/course.json` | tracé et limites du couloir |
| `<couple>/e<étape>-a<graine>-g<génération>.json` | essais : note, perte, coût par zone, trajectoire réelle toutes les 0,2 s ; réglages du centre et du meilleur ; environ 0,1 Mo |
| `<couple>/journal.txt` | journal du calcul, terminé par `fin : …` |

Un apprentissage fait avant ces relevés n'a que son journal et ses réglages : courbe, trajectoire, vitesse et freinage, sans les voitures. Son tracé est calculé au lancement (`--ai-limit --courses`) et gardé dans `artifacts/ia-apprentissage/_traces/`.

Ne jamais ouvrir `<couple>/state.json` pendant un calcul : sous Windows, un lecteur en refuse le remplacement. La page attend quinze minutes sans écriture, et le générateur réessaie pendant deux secondes.

## Fichiers

- [`learning.py`](learning.py) : serveur local et lancement ; tests dans [`test_learning.py`](test_learning.py).
- `web/` : `main.js` (page), `map.js` (circuit et voitures), `chart.js` (courbe), `data.js` (lecture des relevés).
- Relevé : `LimitRefineOptions.Observer` (`RacingGame.AI`) et `AiLimitTrace` (`RacingGame.Harness`). Un champ renommé ou retiré change `AiLimitTrace.SchemaVersion`.
