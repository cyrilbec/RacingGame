# Contrat — socle des publieurs et versions

Lu par les prompts 01 à 08.

- `internal interface IFramePublisher { void Reset(); void Publish(in FrameContext context, ref FrameView view); }` dans `src/RacingGame.Host/Presentation/`.
- `internal readonly ref struct FrameContext` : `PublishedStep Previous`, `PublishedStep Latest`, `float Blend`, `float DeltaSeconds` (temps réel d'image, borné à 1/30 s comme `WaterFilm` : `MaxDt`), `EngineCoordinates Coordinates`, `bool ReplayActive`, `float ReplayTimeScale`, `ref readonly FrameView Built` (vue déjà remplie par `FrameViewBuilder.Fill` et les publieurs existants).
- Ordre dans `GameHost.Tick` (src/RacingGame.Host/GameHost.Tick.cs) : après `_weatherPublisher.Fill` (~137) et avant `_windscreen?.Step` (~140) : `Surface`, `Hud`, `Dashboard`, `WeatherFx`, `Effects`, `Camera` (le `CameraDirector` complète `view.Camera` déjà remplie par `FillCamera`). `Reset()` est appelé avec les autres resets au changement d'essai (~100-108).
- Zéro allocation par `Tick` (vérifié : « frontière : client factice »). Pas de LINQ, pas de fermeture, tampons créés au constructeur.
- Versions : `FrameView.CurrentVersion` 10 → 11 ; `RG_API_VERSION` 13 → 14 (`src/RacingGame.Host.Native/include/rg_host.h` ~15) ; attentes mises à jour dans `NativeHostScenarios.Api2.cs` (~588) et `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests/RoadApiTest.cpp` (~12) ; en-tête régénéré par `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --write-native-header`. Les nouvelles sous-vues vont **après le dernier champ actuel** de `FrameView`, dans l'ordre de `contrat-vues.md`.
- « frontière : champs consommés » (`FrontiereClientScenarios.VerifyFields` ~276) : le prompt 01 inscrit les nouveaux champs dans une table `PendingPlan68` (même effet que `ZeroAllowed`), chaque prompt retire les siens ; le prompt 09 vérifie qu'elle est vide et la supprime.
