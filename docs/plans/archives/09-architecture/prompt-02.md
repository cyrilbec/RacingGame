# Prompt 02 — Valeurs par défaut uniques et documentation alignée

Modèle : Haiku, thinking low

Sans changement de comportement (empreinte identique) :

- Exposer dans `RacingGame.Physics` les valeurs par défaut des couples de freinage (une seule définition, par exemple propriétés calculées sur `VehicleSpecs`) et la répartition de freinage par défaut ; remplacer les quatre `?? 760f` / `?? 560f` (`RacingGameRoot.cs`, `VehicleSimulator.Cockpit.cs`, deux dans `VehicleSimulator.DriverAids.cs`).
- Dans `RacingGameRoot`, ne plus recopier `112f` / `145f` ni `60f` (limiteur de stand) : lire les défauts de `VehicleSystemSpecs` et de la spécification du limiteur, ou les exposer s'ils manquent.
- Déplacer `[assembly: InternalsVisibleTo("RacingGame.Physics.Headless")]` de `BrushTireDeformation.cs` vers `RacingGame.Physics.csproj` (`<InternalsVisibleTo Include=... />`).
- `docs/ARCHITECTURE.md` : ajouter `AI` au tableau des dépendances de `Physics.Headless` et au diagramme (`AI --> Session`, `Headless --> AI`).
