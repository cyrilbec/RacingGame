# Prompt 01 — Conversion de repère unique

Modèle : Haiku, thinking low

- Résultat attendu : dans `RacingGame.Client`, seul `CoordinateConverter` passe du repère ISO 8855 au repère Godot et inversement. Mêmes négations et permutations, donc calculs identiques au bit près et aucun effet visible.
- `src/RacingGame.Client/CoordinateConverter.cs` : ajouter `public static readonly Basis IsoAxesInGodot`, dont les colonnes sont les images des axes ISO X, Y, Z : `(0, 0, -1)`, `(-1, 0, 0)`, `(0, 1, 0)`. Commentaire d'une ligne.
- Remplacements :
  - `Gameplay/ChaseCamera.Free.cs`, `GroundHeightAt` : `CoordinateConverter.ToIsoPosition(ToGodot(position))` à la place de `new(-position.Z, -position.X, position.Y)`.
  - `Vehicle/VehicleWiper.cs` : la base locale `bodyToModel` devient `CoordinateConverter.IsoAxesInGodot` ; supprimer `ModelToBody` et appeler `CoordinateConverter.ToIsoPosition`.
  - `RacingGameRoot.cs` : supprimer `ToIsoNumerics` et appeler `CoordinateConverter.ToIsoPosition` directement.
- `src/RacingGame.Physics.Headless/ArchitectureScenarios.cs` : ajouter `VerifyCoordinateConversions(src)`, appelé par `Verify`. Dans les `.cs` de `RacingGame.Client` hors `CoordinateConverter.cs` et hors sorties de build (`IsBuildOutput`), aucune ligne ne doit correspondre aux formes `(-a.Z, -a.X, a.Y)` ou `(-a.Y, a.Z, -a.X)` (regex : même identifiant, espaces libres). Le message d'échec donne fichier et ligne. Ajouter « conversions de repère » au libellé du scénario dans `Program.cs`.
- Preuve du contrôle : il doit échouer sur l'ancien code (`git stash` des trois fichiers du client) puis réussir.
- Docs : `docs/ARCHITECTURE.md`, règle « Repère ISO 8855 » : ajouter « (vérifié : `ArchitectureScenarios`) ». README du headless si la liste des contrôles y figure.
- Validation : `$env:RG_ONLY="architecture"` pendant l'itération ; à la fin, `dotnet build src/RacingGame.Client -c Debug`, puis `./tools/verify-quick.ps1 -HeadlessOnly`. Le contrôle en jeu (essuie-glaces, caméra libre au sol) reste à faire et doit être signalé.
