# Prompt 06 — Lecteur d'options Godot et menu de départ

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-options.md](contrat-options.md).

- Objectif et périmètre : `src/RacingGame.Client/Options/OptionsView.cs` (lecteur générique, table « Lecteurs » du contrat, navigation clavier et manette par le focus Godot) et `StartMenu.tscn`/`StartMenu.cs`, nouvelle scène principale (`project.godot`, `run/main_scene`) à la place de `VehicleSelectionMenu`. Le menu ouvre `OptionCatalog.Open(content, owner: true)` et affiche les groupes `session`, `weather`, `render`, `simulation` ; boutons « Départ » (`BuildRequest` → hôte), « Commandes » (écran actuel), « Quitter ».
  - API de vérification pour le prompt 07 : `SetOption(string id, Variant value)` (nombre, booléen ou id de choix), `GetOptionValue(string id)`, `StartSession()`.
  - `VehicleSelectionMenu` reste en place tant que des scripts `tools/*.gd` le citent (supprimé au prompt 17) ; une ligne de `frontiere-acces.txt` qui le concerne suit le fichier.
  - Résultat attendu : mêmes choix que l'ancien menu (qualité de rendu comprise), plus le nombre et le véhicule des adversaires ; véhicule, spéciale, carburant, masse, adversaires et qualité mémorisés d'un lancement à l'autre.
- Fichiers de départ : `src/RacingGame.Client/Vehicle/VehicleSelectionMenu.cs` (`_Ready` ~37, `SetUpWeather` ~112, qualité ~132-135, `StartStage` ~308), `src/RacingGame.Client/VehicleSelectionMenu.tscn`, `src/RacingGame.Client/project.godot` (`run/main_scene` ~14).
- Aucune règle dans la vue : visibilité, bornes et unités viennent de `GetState` et des descripteurs.
- Scénarios d'itération : `RG_ONLY=options|frontière` ; fin de prompt : mêmes scénarios, build du client.
- Critère de sortie : build vert ; essai en jeu : véhicule, spéciale (Imola puis Sebring), pluie, carburant, 2 adversaires, qualité Bas, Départ ; relancer : choix conservés.
