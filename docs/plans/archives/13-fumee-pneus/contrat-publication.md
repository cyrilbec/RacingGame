# Contrat — publication et conversion en particules

Lu par les prompts 02 et 03. Un prompt peut ajouter, pas renommer.

## Types publiés (prompt 02, `Contracts/TireEmission.cs`, à côté de `TireEmissionRates`)

| Type | Champs | Sens |
|---|---|---|
| `TireEmission` | `RubberSmokeKg`, `SteamKg`, `WaterSprayKg`, `SoilDustKg`, `SoilDebrisKg` (`double`) | masses cumulées depuis le dernier `Reset` |
| | `EjectionVelocityMps` (`Vector3`, monde ISO) | vitesse d'éjection du dernier pas |
| | `Surface` (`SurfaceType`), `HasContact` (`bool`) | surface dominante de l'empreinte, contact au dernier pas |
| `TireEmissionSet` | `FrontLeft`, `FrontRight`, `RearLeft`, `RearRight` | une valeur par roue |

Chemin : `VehicleRenderSnapshot.TireEmissions` + `HasTireEmissions` → `VehicleFrame.FromSnapshot` → `VehiclePresentation.TireEmissions` (`TireEmissionSet?`, null si non publié) → `VehiclePresentationInterpolator` : dernier échantillon, sans interpolation (comme `TireFlatSpotDepthMm`). Remplissage dans `VehicleSimulator.Readout.cs`, sans allocation.

## Règles de lecture

- Les compteurs ne décroissent jamais pendant un essai. Ils repartent à zéro au `Reset` (nouvel essai).
- Le client mémorise les compteurs de l'image précédente. Masse à émettre = différence. Si un compteur décroît ou si l'essai change, il reprend les valeurs comme référence sans rien émettre.
- La masse émise ne dépend donc ni de la cadence d'affichage, ni des publications sautées, ni de la fréquence du solveur.

## Conversion côté client (prompt 03)

- Par roue et par famille : `reste += Δm` ; `n = floor(reste / m_p)` ; `reste −= n · m_p`. Au plus `N_max = 48` particules par émetteur et par image : l'excédent est abandonné (`reste` ramené sous `m_p`), pas reporté.
- Émission manuelle `GpuParticles3D.EmitParticle` avec position (moyeu, au sol), vitesse `CoordinateConverter` de `EjectionVelocityMps` et couleur. Le matériau de particules ne fait que la dispersion, la traînée, la flottabilité, la taille et la durée de vie.
- Masse par particule initiale `m_p` : fumée 0,15 g ; vapeur 2 g ; gerbe 0,2 kg ; poussière 2 g ; projections 30 g. Fumée et vapeur peuvent partager un émetteur (couleurs différentes).
- Couleur : table visuelle du client par `SurfaceType` (poussière de terre `0.69, 0.58, 0.45` comme aujourd'hui ; gravier gris beige ; neige blanche ; gomme gris clair ; vapeur blanche ; eau blanche translucide). C'est la seule donnée par surface côté client.
- Aucune requête `ITrackQuery` ni seuil de glissement dans le client.
