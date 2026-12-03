# Prompt 08 — Options en jeu (Échap)

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-options.md](contrat-options.md).

- Objectif et périmètre : en course, Échap ouvre un panneau `OptionsView` sur `GameHost.Options` : groupes `car`, `view`, puis `session`, `weather`, `render`, `simulation` (mentions « au prochain départ », « au prochain lancement »). Boutons : « Commandes et retour de force » (ouvre `ControlsScreen` comme Échap aujourd'hui), « Reprendre », « Retour au menu » (« Quitter » sous `--session`).
  - Résultat attendu : ABS, TC, répartition, cartographie, mouvement de vue, champ de vision changent tout de suite ; un changement par touche cockpit se voit dans le panneau ouvert (0,25 s).
  - Comportements touchés : `RacingGameRoot._UnhandledKeyInput` (~227 : Échap ferme d'abord les panneaux FFB ouverts, comme avant), `OpenControls` (~237). `ControlsScreen` et `ForceFeedbackPanel` ne changent pas.
  - La simulation continue pendant que le panneau est ouvert.
- Fichiers de départ : `src/RacingGame.Client/RacingGameRoot.cs` (~227-240), `src/RacingGame.Client/Options/OptionsView.cs`.
- Scénarios d'itération : `RG_ONLY=options|frontière` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : build vert ; essai en jeu : Échap, ABS +1 appliqué en roulant, touche TC reflétée dans le panneau, bouton Commandes, retour au menu.
