# Contrat — contrôles de frontière étendus à Unreal

Lu par les prompts 01 et 02. Scénarios dans `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (ou un fichier voisin `FrontiereUnrealScenarios.cs`), enregistrés dans `Program.cs` près de « frontière : client image seule ».

## « frontière : client Unreal sans règle »

- Parcourt `src/clients/RacingGame.Client.Unreal/Source/**/*.{h,cpp}` (hors `Tests/`) et `tools/unreal/*.py`, commentaires compris, comme « accès directs » pour Godot.
- Jetons interdits partout : `RacingTscn`, `RacingWeather::Step`, `FormatSplit`, `TireTemperatureColor`, `StyleOf`, `DebrisKgOf`, `Budgets[`, `StepChase`, `ChasePose`, `model.tscn`.
- `FJsonSerializer` et `LoadFileToString` admis seulement dans `RacingReplayRenderer.cpp` et `RacingCapture.cpp` (tâches d'outil), liste écrite dans le scénario.
- Python : `json.load` sur `vegetation.json`, `species.json`, `materials.json`, `materials_look.json`, `road_materials.json`, `ribbons.json`, `trackside.json` interdit ; ces données viennent de `rg_scene.py`.
- Précisions de l'état réel (campagne 68-77) : les scripts parcourus comprennent aussi `tools/reference_client/*.py` (même jetons) ; sont aussi interdits les trois multiplicateurs du hachage de l'herbe et trois libellés du retour de force (dettes résorbées par la description de scène et `rg_session_info.ffb_status_labels`) ; tout nom de fichier de contenu de la liste ci-dessus est interdit dans un script, commentaires compris (`rg_scene.py` fournit les données : `multilayerMaterials`, `roadMaterials`, `speciesFoliage`, `grass.hash`). Fichiers C++ admis pour `FJsonSerializer` et `LoadFileToString` : `RacingReplayRenderer.cpp` et `RacingCapture.cpp` (outils), `RacingCarModel.cpp` et `RacingCarSoftParts.cpp` (manifestes écrits par l'import d'Unreal), `RacingVehicleScene.cpp` (texte de la description publiée par l'hôte), `RacingHostSubsystem.cpp` (journal de la requête de session), liste écrite dans le scénario avec la raison de chacun. Contrat de la frontière : [contrat-client.md](../../contrat-client.md).
- Message d'échec : fichier, ligne, jeton.
- Preuve qu'il mord : le compte rendu du prompt donne le nombre d'occurrences trouvées sur `main` avant le plan 70 (`git stash` inutile : lancer la recherche sur `git show <commit>:<chemin>` d'un commit antérieur, ou le dire faute de commit).

## « frontière : champs consommés (Unreal) »

- Pour chaque champ feuille de `FrameView` (même parcours par réflexion que `VerifyFields` ~276), nom C en snake_case tel que l'écrit `NativeHeaderWriter` : il doit apparaître dans `Source/**/*.{h,cpp}` hors `Tests/` (commentaires retirés) par son chemin entier depuis le bloc (`View->wheels.items[i].hub`) ou par une variable du type C du niveau (déclarée avec ce type ou initialisée par le chemin du niveau) : jamais par son seul nom (un champ homonyme d'une autre structure ne compte pas), ou figurer dans la table `UnrealNotRead` (champ, raison en une ligne). Campagne 68-77 : aucune exception nouvelle, la table reste vide ; la table est aussi lue par « contrat d'hôte : aucune exception sans plan ». Un champ que le rendu d'Unreal n'utilise pas est lu par la commande `rg.ViewReadout` (relevé de la vue).
- Échec : liste des champs non lus et absents de la table. Une entrée de table pour un champ lu est aussi un échec (table périmée).
