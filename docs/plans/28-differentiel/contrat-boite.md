# Contrat — comportement de boîte

Lu par le prompt 04.

```csharp
// src/RacingGame.Physics/Simulation/GearboxBehavior.cs
internal readonly record struct GearboxBehavior(/* drapeaux et valeurs tirés des sites actuels */)
{
    public static GearboxBehavior From(GearboxKind kind);   // seul endroit qui teste GearboxKind
}
```

- **Sites actuels à remplacer** : `GearboxModel.cs` l.58, 87, 92, 145-147, 152 et 174 ; `PowertrainModel.Drivetrain.cs` l.131.
  - Chaque test `Kind == …` devient la lecture d'un champ nommé d'après son effet (par exemple `CutsTorqueDuringShift`, `NeedsSynchronization`).
  - Les noms exacts sont choisis par le prompt et inscrits dans « Acquis ».
- `GearboxModel` calcule `GearboxBehavior` dans son constructeur et à chaque `Reset`, jamais dans le pas.
- **Comportement identique au bit** : même ordre des opérations flottantes, mêmes types.
- **Règle vérifiée** : `ArchitectureScenarios` reçoit le contrôle `boîte : GearboxKind seulement dans GearboxBehavior`. Aucun `GearboxKind.` dans `src/RacingGame.Physics/Simulation/` ni dans `VehicleSimulator*.cs`, hormis `GearboxBehavior.cs`.
- **Ajouter une boîte**, à décrire dans le README de Physics : une valeur d'enum et une ligne de `From`.
