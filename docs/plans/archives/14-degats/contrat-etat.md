# Contrat — état des dégâts publié

Lu par les prompts 02, 04, 05, 06 et 08. Un prompt peut ajouter un champ, pas en renommer.

## Types (`Physics/Contracts`)

```csharp
[InlineArray(10)] public struct DamageZoneValues { private float _element0; } // indexé par DamageZone

public struct DamageState
{
    public DamageZoneValues CrushMeters;        // cumulé, permanent (prompt 02)
    public DamageZoneValues LastEventEnergyJ;   // énergie du dernier événement par zone (02)
    public float TotalAbsorbedEnergyJ;          // (02)
    public int EventCount;                      // +1 par événement au-delà du seuil élastique (02)
    public Vector4 ToeOffsetRad, CamberOffsetRad; // FL, FR, RL, RR (04)
    public byte BrokenWheelMask;                // bit i = roue i (04)
    public float RackOffsetRad;                 // décalage commun des roues avant (04)
    public Vector4 TireLeakBarPerSecond;        // (04)
    public bool SplitterDetached, WingDetached; // (05)
    public float FrontDownforceScale, RearDownforceScale, DragScale; // 1 = intact (05)
    public float CoolingEfficiency01, CoolantFraction01; // 1 = intact (05)
    public float EngineDamage01; public bool EngineSeized; // (05)
}
```

## Publication et ordre

- `DamageModel` (`Physics/Simulation/DamageModel.cs`, `internal sealed`) possède l'état, expose `Reset()` (état intact, facteurs à 1) et une méthode de fin de pas à entrées explicites :
  - un tampon préalloué des contacts du pas (zone, impulsion normale, impulsion tangentielle, énergie dissipée), rempli par `ResolveChassisContacts` ;
  - charges normales des pneus, régime, températures eau et huile, `dt`.
- Calcul en fin de pas `n` ; les modèles lisent l'état figé du pas `n` pendant le pas `n + 1`.
- Énergie dissipée d'un collecteur : `−(s·linearWork + ½·s²·quadraticWork)`, bornée à ≥ 0. Elle est répartie sur les contacts au prorata de leur impulsion normale ; la part tangentielle reste hors écrasement.
- `VehicleRenderSnapshot.Damage` + `HasDamage` → `VehiclePresentation.Damage` (`DamageState?`). La valeur est `null` en `Off` ou sans section `damage`.
- Aucune allocation : le tampon de contacts est dimensionné au constructeur (sphères × (1 + 6) + sondes, comme le collecteur existant).
