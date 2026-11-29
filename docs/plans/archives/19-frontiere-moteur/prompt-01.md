# Prompt 01 — Inventaire de la composition du client

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-gamehost.md](contrat-gamehost.md).

- Objectif et périmètre : remplir la section « Inventaire » de `contrat-gamehost.md`. Aucun code modifié. Ce prompt retire la difficulté de conception des prompts 10 à 12.
- Fichiers de départ : `src/RacingGame.Client/RacingGameRoot.cs` (`EnterWithPackages` ~78, `_Ready` ~107, `_ExitTree` ~236, `_Process` ~270, `LoadStage` ~435, `LoadVehicle` ~446) ; `src/RacingGame.Client/Controls/ControlsHost.cs` et `ControlsHost.Driving.cs` (`_Ready` ~93, `Attach` ~134, `Detach` ~154, `_Process` ~202, HWND ~115-122) ; `PhysicsRunner` (le trouver par grep dans `src/RacingGame.Client`) ; `src/RacingGame.Client/Assembly/*.cs`.
- Méthode : pour chaque membre, classer selon la règle suivante.
  - **Host** : composition (`SessionComposer`, `RealtimePhysicsLoop`, FFB, `AudioRuntime`, backends), lecture `TryReadLatest` et interpolation, cycle de vie.
  - **Frontend** : calcul pur sans moteur.
  - **Client** : appel API Godot, nœuds, entrée clavier Godot, chargement `.tscn`, shaders.
  - Pour chaque action déclenchée par une touche ou un menu (reset, vue, essuie-glace, rejeu, etc.), proposer une valeur `HostAction` explicite.
  - Lister les accesseurs que menus et HUD lisent aujourd'hui (`ControlsHost.Cockpit`, `Library`, `Samples`, `Devices`, `SimulationRate`, etc.) et dire s'ils deviennent des propriétés de `GameHost` ou restent dans un service Controls exposé par lui.
- Contraintes : ne pas modifier la section « Décisions figées » ni les signatures existantes ; seulement ajouter des membres. Si une décision figée est intenable (ex. un état partagé à deux écrivains), ne pas la changer : la signaler en tête de l'inventaire par `Écart :` avec le fait et une proposition.
- Ordre de composition : recopier dans l'inventaire la séquence exacte des créations et des démarrages de `_Ready`, puis des arrêts de `_ExitTree`, numérotée. Le prompt 10 la reproduira à l'identique.
- Scénarios d'itération : aucun (pas de code) ; fin de prompt : `python -I tools/check_plans.py` seulement.
- Critère de sortie : inventaire complet (chaque membre public ou `internal` des fichiers cités apparaît une fois), compléments de signatures typés, séquence de composition numérotée, contrat sous 10 Ko.
