# Atelier voiture

Régler le retour de force, la direction, les pneus, les freins et le châssis d'une voiture en roulant dans le jeu, et mesurer ce que chaque réglage change. C#/.NET 10 WinForms, sans paquet externe.

Double-cliquer sur [`tools/atelier-voiture.cmd`](../atelier-voiture.cmd) compile puis ouvre l'atelier.

## En roulant

1. Choisir la voiture et le circuit, puis « Lancer le jeu ». Une partie ouverte depuis le launcher se relie aussi, si l'atelier était déjà ouvert et si le joueur est seul en piste.
2. Bouger un curseur : la valeur change dans la voiture qui roule. **A** est la référence, **B** le réglage qu'on travaille.
3. Retenir un point avant un virage, y revenir autant de fois que voulu, basculer entre A et B.
4. « B devient A » garde le réglage comme référence ; « Écrire B dans vehicle.json » le garde dans le fichier (deux clics, seuls les nombres réglés changent).

| Touche | Action |
| --- | --- |
| `F1` | passer de A à B |
| `F2` / `F3` | retenir ce point / y revenir |
| `F4` | reculer de 8 s |
| `F5` / `F6` | baisser / monter le réglage choisi |
| `F11` | réglage suivant |
| `F12` | prendre une note |

Les touches agissent dans le jeu comme dans l'atelier. « Raccourcis » les remplace par un bouton du volant.

- **`vehicle.json` se recharge seul** quand il est enregistré dans un éditeur ; un fichier illisible laisse rouler l'ancienne version.
- **Retour à un point** : la voiture reprend son état exact (vitesse, pneus, freins, essence, rapport), reste figée 1,5 s, puis le couple revient en 0,3 s. L'eau et la gomme de la piste et le chrono ne reviennent pas en arrière.
- **À l'aveugle** : les réglages s'appellent 1 et 2, dans un ordre tiré au sort ; le choix est dévoilé et noté.
- **Notes** : la remarque, les deux réglages et les 30 dernières secondes, pas par pas, dans `artifacts/car_workshop/notes/`.

Les curseurs de la page « Joueur » essaient les réglages personnels de retour de force sans les enregistrer : les reporter dans les options du jeu.

## Limites

- La butée et le rapport volant-roues du pilote, l'écran de bord et le son restent ceux de la voiture chargée : relancer la partie pour les changer.
- Un changement de structure (ajouter un bloc à la voiture) demande aussi de relancer ; l'atelier le dit.
- Une partie reliée n'enregistre ni tour ni fantôme.

## Les mesures

Le tableau compare A et B sur huit essais où un script tient le volant, dans le solveur et le traitement du retour de force du jeu, hors circuit : montée à la limite, centre, volant lâché, vibreur, route bosselée, freinage en virage, décrochage arrière, manœuvre à l'arrêt. Il dit ce qu'un réglage change, pas ce qui est agréable : le volant tranche.

Sans fenêtre :

```powershell
$atelier = 'run', '--project', 'tools/car_workshop', '-c', 'Release', '--'
dotnet @atelier mesurer gt3_r                                      # la voiture du fichier
dotnet @atelier mesurer gt3_r lowSlope=0.2 frictionNm=0.2          # fichier contre essai
dotnet @atelier balayer gt3_r frictionNm 0 0.1 0.2 --essais centre,lache
dotnet @atelier reglages gt3_r                                     # réglages, valeurs, plages et clés
dotnet @atelier ecrire gt3_r frictionNm=0.2                        # dans vehicle.json
dotnet @atelier notes                                              # remarques prises en roulant
dotnet @atelier fenetre gt3_r frictionNm=0.2                       # fenêtre ouverte sur un essai
dotnet @atelier verifier                                           # mesures reproductibles, chaque curseur suivi d'effet
dotnet @atelier verifier jeu gt3_r sebring                         # lien avec le vrai jeu, sans image ni volant
```

Un réglage se nomme par la fin de sa clé ou par n'importe quel chemin de `vehicle.json`, même sans curseur. `--neutre` mesure sans les réglages de retour de force du joueur.

## Fonctionnement

L'atelier ouvre un tube nommé ; le jeu s'y relie en composant une partie en solo ([côté jeu](../../src/RacingGame.Host/README.md#atelier-voiture-hostworkshop)). Il envoie le texte complet de `vehicle.json`, essai compris, que le jeu lit avec son propre chargeur. Ajouter un curseur : une ligne dans `Core/Knob.cs`, puis `verifier`.
