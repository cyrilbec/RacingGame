# Contrat — types de surface et télémétrie

Lu par les prompts 01 à 06 et 08.

## Énumérations (`src/RacingGame.Physics/Track/ITrackQuery.cs`)

- `SurfaceMaterialId` est **inchangé** : c'est le format binaire des terrains importés, donc aucun réimport n'est nécessaire.
- `SurfaceType` devient `{ TarmacDry = 0, TarmacWet = 1, Grass = 2, Gravel = 3, Sand = 4, Dirt = 5, Curb = 6 }`. `Mud` disparaît (la boue devient l'état mouillé de `Dirt`). `Snow` et `Ice` sont supprimés, car le rallye est abandonné.
- Correspondance des matériaux : `Asphalt → TarmacDry` ; `Curb → Curb` ; `Grass → Grass` ; `Gravel → Gravel` ; `Sand → Sand` ; `Dirt, Snow, Ice → Dirt`. L'importeur AC (`tools/assetto_corsa/import_ac_track.py`) n'émet plus `SNOW`/`ICE`, les remplace par `DIRT` et affiche un avertissement.
- **Mouillé** : un échantillon est mouillé si `WaterDepthMeters > 0` ou si sa surface est `TarmacWet`. C'est la règle de `gomme-piste`. Un vibreur mouillé reste `Curb` et non `TarmacWet` : prompt 01 vérifie que l'appel `GripFactor(material, wetness, …)` de gomme-piste reçoit toujours le bon `wetness` sur les vibreurs. La règle est calculée en un seul endroit : le plan 15-pluie la remplace par une humidité continue (0..1).
- Télémétrie (`PhysicsTelemetry`, `AudioWheelState`) : les noms ne changent pas. `SurfaceWeights0To3` (`Vector4`) contient sec, mouillé, herbe, gravier ; `SurfaceWeights4To6` (`Vector3`) contient sable, terre, vibreur. Seul l'ordre documenté change.
