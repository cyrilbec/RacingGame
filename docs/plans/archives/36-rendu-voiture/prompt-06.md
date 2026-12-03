# Prompt 06 — Jantes, pneus, vitrages et feux

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-materiaux.md](contrat-materiaux.md), [contrat-carsurface.md](contrat-carsurface.md).

- Objectif : les détails qui trahissent un jeu « pas AAA ». Joueur et adversaires, sauf mention contraire.
- **Jantes** (rôle `rim`, `role_rim = 1`) :
  - métal brossé : `ANISOTROPY = 0.6` si le maillage a des tangentes, sinon 0 ;
  - **flou de rotation** : un disque (`CylinderMesh` de hauteur 0,005) par roue, enfant du groupe de roue (`VehicleView.Wheels.cs`, `AttachWheel` ligne ~116), sur la face extérieure de la jante. Rayon et position viennent de l'AABB des surfaces `rim` de cette roue ;
  - shader éclairé `RimBlur.gdshader` : métal 0,8, rugosité 0,35, couleur moyenne de l'albédo de la jante, stries radiales (`valeur_bruit` de l'angle) ;
  - les deux apparences se mêlent sur `b = smoothstep(25, 45, |ω| rad/s)` : `ALPHA` du disque vaut `b` en `alpha_hash`, et les rayons de la jante passent à `alpha_hash` avec `1 - b*0.85` ;
  - ω : `WheelView.AngularSpeedRadPerSec` pour le joueur ; pour les adversaires, la différence de `OpponentWheel.SpinRad` divisée par dt.
- **Pneus** (`TireDeformation.gdshader`, `VehicleTireDeformation.cs` ; ne pas toucher à la déformation) :
  - uniformes `tyre_wear01` et `tyre_temp_c`, posés depuis `TyresView.Wear01` et `TemperatureC` (joueur) ;
  - `ROUGHNESS = mix(r, r*0.8, smoothstep(60, 100, T))` ;
  - albédo × (1 − 0,15 × usure).
- **Vitrages** (rôles `glass` et `lampLens`) : `src/RacingGame.Client/Vehicle/CarGlass.gdshader`, `blend_mix`, `depth_draw_opaque`, `cull_back`.
  - teinte = albédo source ; `ALPHA = mix(a_src, 0.95, pow(1 - NdotV, 5))` ;
  - `ROUGHNESS 0.02`, `SPECULAR 0.5` ;
  - salissure (`e_spray`, `dirt_spray`) et gouttes de pluie : mêmes fonctions de l'include (à extraire en fonctions si besoin) ;
  - `lampLens` : alpha source × 0,6, aucune salissure ;
  - exclure le nœud `visual.nodes.windshield` et `BrakeLamps`.
- Fin : `./tools/capture-car-render.ps1 -Tag 06-details -Compare 05-propre`. Ajouter au script de capture `--wheel-spin <rad/s>`, qui force ω pour la capture (méthode `SetWheelSpinForVerification` sur `Vehicle`), puis `-Tag 06-roues-rapides` à 60 rad/s, comparé à `06-details`. Lire les planches (Read).
- Validation : exception du plan (index).
- Critère de sortie : captures sans erreur ; jantes floues à 60 rad/s, nettes à 0 ; vitres teintées avec reflets.
- Acquis à proposer : chemins des planches, seuils ω retenus.
