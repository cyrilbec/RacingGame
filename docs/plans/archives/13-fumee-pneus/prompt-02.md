# Prompt 02 — Publication des émissions

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-publication.md](contrat-publication.md).

- **Résultat attendu** : chaque pas publie, par roue, les masses cumulées, la vitesse d'éjection, la surface dominante et le contact. Elles arrivent jusqu'à `VehiclePresentation.TireEmissions` sans interpolation.
- **Fichiers** : `Physics/Contracts/TireEmission.cs` (`TireEmission`, `TireEmissionSet`), `Contracts/VehicleRenderSnapshot.cs`, `Contracts/IVehicleSimulation.cs` (`VehiclePresentation`, `FromSnapshot`), `VehicleSimulator.Readout.cs`, `Session/VehiclePresentationInterpolator.cs`.
- **Scénarios** (dans `TireEmissionScenarios.cs` et `PresentationScenarios.cs`) :
  - compteurs publiés monotones pendant un blocage et égaux à Σ débit · dt de la télémétrie (1e-6 en relatif) ;
  - après `Reset`, compteurs publiés à zéro et premier essai écarté par l'interpolateur ;
  - l'interpolateur rend les compteurs du plus récent des deux échantillons, jamais une moyenne ;
  - vitesse d'éjection en roulage pur : composante verticale `λ · |ω R|` à 1 % près, composante horizontale < 0,1 m/s.
- **Contrôles** : empreinte du solveur inchangée ; 0 octet par pas ; coût à 4 000 Hz toujours < 3 %.
- **Sortie** : scénarios de publication verts (`RG_ONLY`) ; pas de validation complète (réservée au prompt 03). Docs : `docs/ARCHITECTURE.md`, section « Chemins de présentation », nouvelle puce « Émissions des pneus » (chemin et règle de différence) ; section « Émissions » de `docs/tire-model.md` (« Publication »).
