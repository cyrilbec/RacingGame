# Prompt 01 — Registre des clients et preuve de lecture sans relevé

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-registre-clients.md](contrat-registre-clients.md).

- Objectif : créer `ClientRegistry`, `ClientSource` et `IClientReader` (lecteurs `cs` et `cpp`), puis faire passer « champs consommés » par le registre, un scénario par client. Exclure `RacingViewReadout.cpp` de la preuve de lecture. Basculer « dégâts lus » et « vocabulaire » sur le registre (nouveaux libellés du contrat).
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereUnrealScenarios.cs` (`UnrealCode` ~53, `VerifyFields` ~104, `IsRead` ~128, `Chain` ~101, `UnrealNotRead` ~44) ; `FrontiereClientScenarios.cs` (`VerifyFields` ~213-242, `ReadElsewhere` ~256) ; `FrontiereDegatsClientsScenarios.cs` (~16-46) ; `VocabulaireScenarios.cs` (`VerifyBothClients` ~194-237) ; enregistrement dans `Program.cs` (~397-450).
- Les champs qui ne sont plus lus une fois le relevé exclu vont dans `NotRead["Unreal"]` avec leur prompt : `weather.look.*` → prompt 04 ; `camera.free_*` → prompt 05 ; tout autre champ d'affichage → prompt 04 (affichage dans le panneau de télémétrie). Les lister dans le compte rendu.
- Comportement conservé : aucun champ lu aujourd'hui par Godot ne devient non lu ; `ReadElsewhere` et `DecisionUtilisateur` restent vides.
- Scénarios d'itération : `RG_ONLY=frontière : champs consommés|frontière : dégâts|vocabulaire|frontière : client`.
- Critère de sortie : les scénarios passent ; aucun scénario ne nomme `Godot` ni `Unreal` hors de `ClientRegistry.cs` ; `src/RacingGame.Physics.Headless/README.md` cite le registre (une ligne).
