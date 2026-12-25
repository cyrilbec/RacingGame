# Atelier des IA

Fenêtre Windows qui lance le calcul des IA du jeu et montre où il en est : ce qui est fait, en cours et à refaire, le temps restant, les voitures en train d'apprendre, et ce que l'IA a retenu.

```powershell
tools/atelier-ia.cmd
```

Prérequis : SDK .NET 10 et WebView2, livré avec Windows 11.

Le calcul est un programme à part, sans fenêtre. Fermer l'atelier ne l'arrête pas ; le rouvrir s'y rebranche, y compris sur un calcul lancé à la main :

```powershell
dotnet run --project src/RacingGame.DevTools -c Release -- --ai-recompute            # met à jour ce qui est périmé
dotnet run --project src/RacingGame.DevTools -c Release -- --ai-recompute --status   # dit seulement ce qui l'est
```

Options : `--couples <circuit>/<véhicule>,…`, `--force` (refait aussi ce qui est à jour), `--threads <n>`. Relancer reprend à la dernière génération.

## Le tableau

- Un couple par circuit et par voiture. Cocher, choisir le calcul, puis Lancer.
- **Mettre à jour les IA du jeu** enchaîne les lignes apprises, les limites de chaque voiture, puis le pilote à la limite, et remplace les fichiers de `content/`. Rien n'est commité.
- **Essai, sans toucher au jeu** apprend de zéro, en version courte, dans `artifacts/ia-apprentissage/`.
- **Arrêter** laisse finir la génération en cours, ou la ligne apprise en cours pendant l'étape 1. Un second appui arrête tout de suite et perd cette partie.
- Le temps restant vient de la vitesse mesurée depuis le début de l'étape 3 : il manque avant et reste approximatif.
- **Dossier** montre aussi les calculs des autres copies de travail du dépôt, sans pouvoir les commander.

Le calcul tourne sur une copie de l'outil, dans `artifacts/atelier-ia/` : le dépôt peut être recompilé pendant ce temps. Son journal est `artifacts/atelier-ia/calcul.log`.

## Les vues d'un circuit

| Vue | Contenu |
|---|---|
| En direct | Les voitures que le calcul fait rouler à l'instant |
| Les essais | Les voitures d'une génération, rejouées ensemble. Bleue : ce que l'IA sait faire. Orange : meilleur essai. ✕ : voiture perdue. L'échelle du haut donne l'écart à l'IA au même endroit du tour. |
| Temps gagné | Temps médian des essais par zone, comparé au début de l'étape |
| Trajectoire | Ligne du début de l'étape et ligne apprise |
| Vitesse en virage, Freinage | Réglages appris par rapport à la théorie, là où ils agissent |
| Voitures perdues | Endroits où des voitures ont été perdues depuis le début de l'étape |

- Un clic sur un essai du tableau le suit de près ; en jaune, les zones où il a le plus pesé dans ce que l'IA retient.
- **Temps jugé** : temps au tour moyen plus les pénalités (mur, sortie, écart à la ligne). C'est la note de la recherche, pas un chrono.
- Affinage large (pneus chauds) et affinage fin (pneus dans l'état du jeu) n'ont pas les mêmes conditions : leurs temps ne se comparent pas.

## D'où viennent les données

Tout calcul `--ai-limit`, seul ou dans `--ai-recompute`, écrit dans son dossier de travail (`artifacts/ia-limite/`, ou `artifacts/ia-apprentissage/` pour un essai) :

| Fichier | Contenu |
|---|---|
| `<travail>/campagne.json` | étape, état de chaque couple, programme qui calcule ; un fichier `arret` posé à côté demande l'arrêt |
| `<couple>/direct.json` | activité et voitures à l'instant, au plus quatre fois par seconde |
| `<couple>/course.json` | tracé et limites du couloir |
| `<couple>/e<étape>-a<graine>-g<génération>.json` | essais : note, perte, coût par zone, trajectoire réelle toutes les 0,2 s ; réglages du centre et du meilleur ; environ 0,1 Mo |
| `<couple>/journal.txt` | journal du calcul, terminé par `fin : …` |

Un apprentissage fait avant ces relevés n'a que son journal et ses réglages : courbe, trajectoire, vitesse et freinage, sans les voitures. Son tracé s'écrit par `--ai-limit --courses artifacts/ia-apprentissage/_traces --work <dossier des états>`.

Ne jamais ouvrir `<couple>/state.json` pendant un calcul : sous Windows, un lecteur en refuse le remplacement. L'atelier attend quinze minutes sans écriture, et le générateur réessaie pendant deux secondes.

## Fichiers

- `Workshop.cs` (fenêtre, sert la page sans ouvrir de port), `Library.cs` (lecture des calculs), `Launcher.cs` (compilation, lancement, arrêt).
- `web/` : `main.js` (page), `board.js` (tableau et commandes), `live.js` (voitures en direct), `map.js` (circuit), `chart.js` (courbe), `data.js` (lecture).
- Côté jeu : `AiRecomputeTool` et `AiCampaign` (`RacingGame.DevTools`), `AiLimitLive` et `AiLimitTrace` (`RacingGame.Harness`), `LimitRefineOptions.Observer` et `Live` (`RacingGame.AI`). Un champ renommé ou retiré d'un relevé change `AiLimitTrace.SchemaVersion`.
- Contrôle de la page sans l'afficher : `ai_learning.exe --check <dossier> [--query "?session=…&gen=…&mode=…"] [--script "<js>"] [--seconds n]` écrit une image et les erreurs.
