# Prompt 02 — Forme du plat publiée

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-forme.md](contrat-forme.md).

- **Résultat attendu** : chaque pas publie au plus deux lobes de plat par roue (angle matière, demi-largeur, profondeur), calculés une seule fois à chaque renormalisation du profil.
- **Fichiers** : `TireFlatSpotState.cs`, `Contracts/` (nouveaux types), `Contracts/VehicleRenderSnapshot.cs`, `Contracts/IVehicleSimulation.cs`, `VehicleSimulator.Readout.cs`, `Session/VehiclePresentationInterpolator.cs` (copie du dernier échantillon).
- **Scénarios** (dans `TireFlatSpotScenarios.cs`) :
  - blocage de 1,5 s à 180 km/h : profondeur du `Primary` = `DepthMeters` à 1 % près ; `CenterRad` à une case près (0,1 rad) de `φc = −θ` pendant le blocage ; `Secondary` vide.
  - deux blocages séparés par un roulement d'environ un demi-tour : deux lobes distants d'au moins 1 rad.
  - lobe à cheval sur 0/2π : centre correct.
  - glissement uniforme sur un tour : lobes vides.
  - tour ABS de l'IA : `Primary` ≤ 0,012 mm.
- **Contrôles** : scénario de coût à 4 000 Hz toujours sous 7 % ; 0 octet par pas ; empreinte inchangée.
- **Sortie** : scénarios ciblés verts (`RG_ONLY`). Mettre à jour `src/RacingGame.Physics/README.md` (« Plat publié pour l'affichage ») et `docs/tire-model.md` (§ Plats, « Affichage »).
