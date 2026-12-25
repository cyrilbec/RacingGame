# Visualisation de l'apprentissage des IA

Vue de l'apprentissage d'un circuit : les 15 voitures de chaque génération, ce que l'IA en retient, où elle gagne du temps et où elle se perd.

Le serveur web qui la montrait est retiré. La fenêtre Windows qui le remplace est en préparation : les pages de `web/` attendent son lecteur et ne s'ouvrent pas seules. Les relevés, eux, sont écrits par tout calcul `--ai-limit`.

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

Un apprentissage fait avant ces relevés n'a que son journal et ses réglages : courbe, trajectoire, vitesse et freinage, sans les voitures. Son tracé se calcule par `--ai-limit --courses`, dans `artifacts/ia-apprentissage/_traces/`.

Ne jamais ouvrir `<couple>/state.json` pendant un calcul : sous Windows, un lecteur en refuse le remplacement. La page attend quinze minutes sans écriture, et le générateur réessaie pendant deux secondes.

## Fichiers

- `web/` : `main.js` (page), `map.js` (circuit et voitures), `chart.js` (courbe), `data.js` (lecture des relevés).
- Relevé : `LimitRefineOptions.Observer` (`RacingGame.AI`) et `AiLimitTrace` (`RacingGame.Harness`). Un champ renommé ou retiré change `AiLimitTrace.SchemaVersion`.
