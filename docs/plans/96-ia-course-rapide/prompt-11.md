# Prompt 11 — Vue de course au contrat client

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vue-course.md](contrat-vue-course.md), [contrat-course.md](contrat-course.md).

- Objectif : `RaceView` en fin de `FrameView` (version 19), `RaceInfo` dans `SessionInfo`, miroirs natifs et en-têtes, remplis par l'hôte. Les clients ne l'affichent pas encore.
- Fichiers de départ : `src/RacingGame.Host.Contract/FrameView.cs` (`CurrentVersion` ~188, dernier champ `Lamps` ~258), `src/RacingGame.Host/README.md` (section « Ajouter un champ à FrameView », la suivre), `src/RacingGame.Host/FrameViewBuilder.cs` (`FillStage` ~95), `src/RacingGame.Host.Contract/SessionInfo.cs`, `src/RacingGame.Host/SessionInfoBuilder.cs`, `src/RacingGame.Host.Native/SessionInfoBlock.cs` (~28-47, ~136-149), `rg_host.h` (structs ~118-135, static_assert). En-tête de vue : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`.
- Champs pas encore lus par les clients : les déclarer dans les attentes non lues de « frontière : champs consommés » (`ClientRegistry.NotRead`) avec la mention `plan 96, prompt 14` (Godot) et `plan 96, prompt 15` (Unreal) ; les prompts 14 et 15 les retirent.
- Scénarios : « course : vue publiée » (course scriptée du prompt 06 : la vue suit `RaceStatus`, à zéro hors course), plus « natif : informations de session », « natif : en-tête à jour », « frontière : » existants.
- Scénarios d'itération : `RG_ONLY=course :|natif|frontière`.
- Critère de sortie : scénarios verts, build natif OK.
