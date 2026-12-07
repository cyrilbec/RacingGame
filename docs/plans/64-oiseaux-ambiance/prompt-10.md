# Prompt 10 — Intégration de la vague 1

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-comportement.md](contrat-comportement.md), [contrat-rendu.md](contrat-rendu.md).

- Fusionner (`--no-ff`) `feature/oiseaux-comportement`, `-session`, `-godot`, `-option`, puis retirer les quatre sous-worktrees (arbres propres).
- Brancher : `Host/Wildlife/BirdPublisher.cs` (section « Publication » : `IFramePublisher` après `CameraDirector`, choix du `Lod`, pluie et vent au temps de l'échantillon) ; composition (`GameHost.Compose.cs` : `WildlifeData.TryLoad`, `ConfigureWildlifeTraffic`, capacité des tampons ; inscription dans `BuildFramePublishers` seulement si actif). Retirer toutes les exceptions transitoires `[plan 64-oiseaux-ambiance]` (`ReadElsewhere`, `UnrealNotRead`, constantes de présentation).
- Désactivation totale (section du contrat) : à appliquer à la lettre.
- Fichiers de départ : `Host/GameHost.Compose.cs`, `GameHost.Tick.cs` (`BuildFramePublishers` ~21-26, `WeatherSourcesOfFrame` ~33, boucle des publieurs ~167-170), `Host/Presentation/FrameContext.cs`, `OpponentPublisher.cs` (`Publish` ~55-59), `Presentation/CameraDirector.cs` (~82), `WeatherPublisher.cs` (`WindModel` ~109-125), `Physics.Headless/GameHostScenarios.cs`. `GameHost.cs` a 485 lignes : n'y rien ajouter.
- Scénarios « oiseaux : hôte » (Sebring : oiseaux publiés, `Lod` selon la distance, 0 allocation par `Tick`), « oiseaux : désactivés » (`None` et circuit sans fichier : pas de file, pas de publieur, tampon de capacité 0, liste vide, empreinte identique au bit), « oiseaux : rejeu » (deux rejeux, cadences d'image différentes : mêmes envols aux mêmes ticks), « oiseaux : vent » (vent de la météo transmis à `Step`).
- Contrôles : `RG_ONLY=oiseaux|trafic|frontière|options|host :|natif|contrat d'hôte|garde-fous|client de référence|architecture` ; banc de ces fragments ; `tools/reference_client/run.ps1` ; `verify_wildlife.gd`.
- Critère de sortie : verts, aucune exception `[plan 64-oiseaux-ambiance]` restante.
