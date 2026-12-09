# Contrat — pilote à anticipation et apprentissage itératif

Lu par les prompts 07, 08, 09.

## Commande (`AiDriver`, mode trajectoire)

Au nœud fractionnaire `i` (lecture interpolée existante) :
- Braquage au volant : `δ = δff_i + kψ·(ξ_err) + ke·e_lat + kr·r_err`, avec les retours existants d'`AiDriver` (gains inchangés) et `δff_i = SR·L·κ_i + (steerFeedforwardRad_i − SR·L·κ_i)·(v / v_ref,i)²` (`SR` rapport de direction, `L` empattement) : la part dynamique suit l'accélération latérale si la vitesse diffère.
- Longitudinal : régulateur de vitesse existant vers `v_cible = targetSpeedMps_i · k`, plus anticipation `uff = longitudinalFeedforward_i · k²` (`k` = facteur de vitesse, 1 au tour optimal).
- Anticipation lue avec une avance de `0,1 s · v` (aperçu).

## ILC (`src/RacingGame.AI/IterativeLearning.cs`)

- Tours : `LapRunOptions.TireStart = TireStartConditions.Optimal(in specs, 20f)`, comme `OptimalLapSearch` (plan 98).

Tour `j`, erreurs par nœud `e_j(i)` (latérale, m, + à gauche) et `ev_j(i) = (v_ref − v)/v_ref`. Avance `p = round(0,1·v_ref,i / 5 m)`.
- `δff_{j+1}(i) = Q[ δff_j(i) + 0,01·e_j(i+p) + 0,05·(e_j(i+p+1) − e_j(i+p)) ]` (rad/m au volant ÷ `SR`).
- `uff_{j+1}(i) = Q[ uff_j(i) + 0,5·ev_j(i) ]`, borné [−1, 1].
- `Q` : moyenne glissante centrée de 5 nœuds (phase nulle), boucle refermée.
- Arrêt : RMS(e) < 0,15 m et RMS(ev) < 1 %, ou 15 tours ; on garde le tour le plus rapide **valide** (limites `Curbs`).
- Réconciliation : là où la voiture ne tient pas `v_ref` malgré `uff` saturé (pneus au pic, `e` > 1 m), `v_ref` de ±10 nœuds autour est réduit de 1 % par tour ; jamais augmenté au-delà du MLTP.

## Affinage local (`src/RacingGame.AI/LocalRefinement.cs`)

Paramètres par tronçon de 40 m : décalage de ligne (±0,25 m, transition sur le tronçon), facteur de vitesse (±1 %), point de freinage (±2 m, décale le début de la décélération du tronçon). Balayage par coordonnées dans un ordre fixe, un tour par essai (en parallèle, résultat indépendant du parallélisme), acceptation si gain > 0,01 s puis nouvel ILC court (3 tours). Fin : un balayage complet sans gain > 0,05 s (optimum local), ou 3 balayages, ou le budget.
