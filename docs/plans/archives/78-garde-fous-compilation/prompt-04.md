# Prompt 04 — Architecture et frontière

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-echecs.md](contrat-echecs.md).

- Objectif : lignes 9 à 12 du contrat.
- Fichiers de départ : `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` (VerifyDeterminism l.362), `ContratHoteScenarios.cs` (l.24, l.116-118, l.198), `src/RacingGame.Host.Contract/RacingGame.Host.Contract.csproj` (l.8-9), `HostEvent.cs` (`Utf8Text`, l.43), `FrontiereMateriauxScenarios.cs`, `FrontiereClientScenarios.cs` (VerifyFields l.291-316), `src/RacingGame.Host/OpponentPublisher.cs`, `src/RacingGame.Host/Presentation/KeychainPendulumDynamics.cs` (l.133).
- `Keychain.Squash` et les dégâts des adversaires : publiés par l'hôte dans `FrameView` (publieur sous `IFramePublisher`, 0 octet par `Tick`). `Scatter.DebrisCount` : corriger l'appariement de chemin du scanneur (un champ d'une classe Godot n'est pas un chemin de `FrameView`), sans table.
- Aucune entrée de table ajoutée ; aucune attente changée.
- Scénarios d'itération : `RG_ONLY=architecture|contrat d'hôte|frontière rôles|frontière champs consommés`.
- Critère de sortie : contrôles verts sauf « exception sans plan » (`ZeroAllowed`, prompts 06-07) ; plus aucun `InternalsVisibleTo` dans le contrat.
