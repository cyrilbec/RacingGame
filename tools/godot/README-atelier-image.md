# Atelier image

Règle l'apparence d'un circuit dans le vrai rendu du jeu (Godot), en direct, et l'enregistre dans `content/stages/<circuit>/materials_look.json`. Double-clic sur `tools/atelier-image.cmd`, ou :

```powershell
./tools/godot/look-workshop.ps1 [-Stage <id>] [-Quality Bas|Moyen|Haut|Ultra] [-State sec|mouille] [-NoBuild]
```

Sans `-Stage`, le dernier circuit réglé est rouvert. Les réglages du joueur ne sont pas touchés (dossier isolé dans `captures/atelier-image/`) et le son est coupé.

## Utilisation

- **Se déplacer** : clic droit maintenu et souris pour regarder, ZQSD pour voler, A et E pour descendre et monter, Maj pour accélérer, molette pour la vitesse. « Vue » et « Tour » placent la caméra. Tab masque l'interface.
- **Choisir une surface** : clic dans l'image ; un second clic au même endroit prend la surface derrière. La surface clignote en rose. Un calque règle souvent plusieurs matières : « Seulement celle-ci » lui en donne un propre.
- **Onglets** : Image (lumière, tons, ombres), Surface (matière choisie), Calques (toutes les entrées du fichier), Nature (herbe, arbres, jets d'eau), Lumières (lampes, passages couverts), Photo.
- **Comparer** : « Avant (maintenir) » montre l'aspect à l'ouverture. Onglet Photo : photos de `../RacingGame-ressources/references/<circuit>/rendu/` ou une autre image, posée sur la vue, avec les écarts mesurés. Une mesure n'a de sens qu'avec un cadrage et une heure voisins.
- **Heure, nuages, pluie** : aperçu seulement, rien n'en est enregistré.
- **Enregistrer** (Ctrl+S) : seules les valeurs changées sont réécrites, la mise en forme du fichier reste. Sans enregistrement, les réglages sont gardés en brouillon et repris à la prochaine ouverture. Un fichier modifié ailleurs entre-temps n'est jamais écrasé.

Un nom de réglage grisé : la clé n'est pas dans le fichier, la valeur du jeu ou du modèle s'applique. ↺ revient à la valeur de l'ouverture. Un réglage marqué ↻ est lu au chargement : « Enregistrer et recharger » le montre. Changer de circuit, de piste ou de qualité recharge aussi.

## Limites

Le rendu est celui de Godot. Unreal lit le même fichier à l'import du contenu, sauf les réglages d'image : chaque moteur a son bloc dans `look.render`, l'atelier n'écrit que celui de Godot. Les bandes de route, pieds de murs et drapeaux sont dessinés par le jeu et n'ont pas de couleur dans le fichier. Les voitures ne sont pas réglées ici.

## Fonctionnement et contrôle

`look_workshop.gd` (interface) demande chaque aperçu à l'hôte par `RacingGameRoot.LookPreview.cs` : mêmes lecteurs, mêmes bornes et mêmes formules que le jeu. `look_settings.gd` liste les réglages, `look_document.gd` modifie le texte JSON sans le reformater.

- `./tools/godot/look-workshop.ps1 -Check [-Stage <id>]` : applique chaque réglage, vérifie qu'il change le rendu et que son retour remet toutes les valeurs, puis enregistre des captures dans `captures/atelier-image/controle/`. Rien n'est écrit dans `content/`. Avec `-ContentRoot <copie de content>`, vérifie aussi l'enregistrement, le brouillon et l'annulation dans cette copie. Environ deux minutes par circuit, avec affichage.
- `godot --headless --path src/clients/RacingGame.Client.Godot --script <chemin absolu>/tools/godot/look_document_test.gd -- <materials_look.json>…` : lecture et écriture du document.
- `--values <fichier>` après `--` : écrit les valeurs du rendu après un chargement normal. Avec `--content-root <copie de content>` et l'aspect d'essai `<circuit>-essai.json` du contrôle, elles doivent égaler `<circuit>-chaud.json`.
