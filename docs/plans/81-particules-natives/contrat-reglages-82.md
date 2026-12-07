# Contrat — réglages de particules à exposer par le plan 82

Lu par le prompt 11 (qui le recopie dans la documentation et vérifie qu'il reste exact). Le plan 81 n'ajoute aucune interface au launcher ; le plan 82 (« réglages graphiques par moteur ») expose ces réglages.

| Réglage | Portée | Valeurs proposées | Point d'application après le plan 81 |
|---|---|---|---|
| Densité des particules | commun (hôte) | 0,25 / 0,5 / 1 / 1,5 (Bas → Ultra) | masse par particule ÷ densité dans `EffectsPublisher` (nombres publiés, donc les deux moteurs) ; plafonds par image inchangés |
| Portée d'émission des gerbes | commun (hôte) | 40 / 80 / 120 m | `ParticlePublisher` (80 m en dur, contrat-placement) |
| Capacité des émetteurs | moteur | × 0,5 / 1 / 1 / 2 de `CapacityPerEmitter` | Godot `GpuParticles3D.Amount` ; Unreal plafond des émetteurs `E_<Kind>` |
| Collision des grains, nappes, mottes | moteur | aucune / simple / complète | Godot : champ de hauteur `SoilLanding` (aucun / 256 / 512) ; Niagara : collision profondeur de scène (non / oui) |
| Éclairage de la poussière et des débris | moteur | non éclairé / éclairé | Godot `_litPuffMesh` ; Niagara : matériau éclairé ou non |
| Fondu de proximité (particules douces) | moteur | non / oui | Godot `ProximityFadeEnabled` ; Unreal `DepthFade` du matériau |
| Simulation | Unreal seul | CPU / GPU | `NS_RgParticles` (si la voie d'alimentation retenue autorise les deux) |
| Plafonds Unreal hérités | Unreal seul | à retirer | `RacingRenderQuality.cpp` `MaxTireEmissions`, `MaxSpray` : plus lus par les pneus ni les gerbes après le plan 81 ; remplacés par « Densité » et « Capacité » |

Hors plan 81, à unifier aussi par le 82 : gouttes de pluie (Unreal `MaxRainDrops` par préréglage, Godot `RainParticles.DefaultMaxParticles` fixe) et bouffées de brume (`MaxSprayPuffs`).
