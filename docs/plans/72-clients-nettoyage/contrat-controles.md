# Contrat — contrôles de frontière étendus à Unreal

Lu par les prompts 01 et 02. Scénarios dans `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (ou un fichier voisin `FrontiereUnrealScenarios.cs`), enregistrés dans `Program.cs` près de « frontière : client image seule ».

## « frontière : client Unreal sans règle »

- Parcourt `src/clients/RacingGame.Client.Unreal/Source/**/*.{h,cpp}` (hors `Tests/`) et `tools/unreal/*.py`, commentaires compris, comme « accès directs » pour Godot.
- Jetons interdits partout : `RacingTscn`, `RacingWeather::Step`, `FormatSplit`, `TireTemperatureColor`, `StyleOf`, `DebrisKgOf`, `Budgets[`, `StepChase`, `ChasePose`, `model.tscn`.
- `FJsonSerializer` et `LoadFileToString` admis seulement dans `RacingReplayRenderer.cpp` et `RacingCapture.cpp` (tâches d'outil), liste écrite dans le scénario.
- Python : `json.load` sur `vegetation.json`, `species.json`, `materials.json`, `materials_look.json`, `road_materials.json`, `ribbons.json`, `trackside.json` interdit ; ces données viennent de `rg_scene.py`.
- Message d'échec : fichier, ligne, jeton.
- Preuve qu'il mord : le compte rendu du prompt donne le nombre d'occurrences trouvées sur `main` avant le plan 70 (`git stash` inutile : lancer la recherche sur `git show <commit>:<chemin>` d'un commit antérieur, ou le dire faute de commit).

## « frontière : champs consommés (Unreal) »

- Pour chaque champ feuille de `FrameView` (même parcours par réflexion que `VerifyFields` ~276), nom C en snake_case tel que l'écrit `NativeHeaderWriter` : il doit apparaître dans `Source/**/*.cpp` hors `Tests/`, ou figurer dans la table `UnrealNotRead` (champ, raison en une ligne).
- Échec : liste des champs non lus et absents de la table. Une entrée de table pour un champ lu est aussi un échec (table périmée).
