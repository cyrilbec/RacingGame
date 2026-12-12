# Contrat — Hybride

Lu par les prompts 01, 03, 06 et 12. Bloc `physics.engine.hybrid` absent = aucun moteur électrique, comportement historique au bit près.

## Architecture

Moteur électrique (MGU) solidaire du vilebrequin, côté moteur de l’embrayage. Son couple `T_mgu` s’ajoute au couple net du moteur thermique avant l’embrayage : il traverse l’embrayage, la boîte et le différentiel, comme le couple moteur. La récupération freine donc les roues motrices, l’arrière pour le parc actuel, sans toucher au frein à friction : l’IndyCar n’a pas de freinage piloté électroniquement.

## Manifeste

| Champ | Unité | Rôle |
| --- | --- | --- |
| `motorMaxTorqueNm` | N·m | Couple maximal (T_max) |
| `motorMaxPowerKw` | kW | Puissance mécanique maximale en déploiement (P_d) |
| `regenMaxPowerKw` | kW | Puissance mécanique maximale en récupération (P_r) |
| `storageCapacityKj` | kJ | Énergie utilisable (E_max) |
| `initialChargeFraction` | 0–1 | Charge au Reset (défaut 1) |
| `deployEfficiency`, `regenEfficiency` | 0–1 | η_d, η_r (mécanique ↔ stockage) |
| `brakeRegenFraction` | 0–1 | Demande de récupération par la pédale de frein (0 = palette seule) |
| `restartEnabled` | booléen | Redémarrage par le moteur électrique |

## Commandes

`DriverInputs.HybridDeploy` (booléen, maintenu) et `DriverInputs.HybridRegen` (0–1, palette). Le branchement des commandes est fait au prompt 08 ; le prompt 06 les lit seulement.

## Équations (par pas, après `UpdateEngineCombustion`)

```
ω       = N·2π/60
T_lim_d = min(T_max, 1000·P_d / max(ω, 1))
T_lim_r = min(T_max, 1000·P_r / max(ω, 1))
déploiement si HybridDeploy et moteur tournant et E > 0 :
    T_mgu = T_lim_d·load ;  ΔE = −T_mgu·ω·dt/η_d
sinon :
    r = max(HybridRegen, Brake·brakeRegenFraction)
    T_mgu = −T_lim_r·r ;    ΔE = η_r·|T_mgu|·ω·dt
borne : si E + ΔE < 0 ou > E_max, réduire |T_mgu| au prorata pour atteindre exactement la borne
redémarrage : moteur arrêté, RestartEngine, restartEnabled, E > 0 → couple du démarreur fourni par le MGU, énergie débitée par la même loi de déploiement
```

`E` est en joules (`double`), sauvegardé avec la session, remis à `initialChargeFraction·E_max` au Reset. Télémétrie : `E` en kJ, `T_mgu·ω` en kW (signé).

## Cas

| Cas | Entrées | Attendu |
| --- | --- | --- |
| H1 | T_max 100 N·m, P_d 45 kW, N 11000, load 1, η_d 0,9, dt 0,0005 s | ω 1151,917 rad/s ; T_mgu 39,0653 N·m ; ΔE −25,000 J |
| H2 | P_r 45 kW, N 6000, r 1, η_r 0,85 | T_mgu −71,6197 N·m ; ΔE +19,125 J |
| H3 | H1 avec E = 10 J | T_mgu 15,6261 N·m ; E = 0 exactement |
| H4 | E = E_max, récupération demandée | T_mgu = 0 |
| H5 | Cycle déploiement puis récupération, 20 s | Σ énergies mécaniques et pertes = variation de E (± 1e-6 relatif) |
| H6 | Bloc absent | Empreintes identiques au bit près |
