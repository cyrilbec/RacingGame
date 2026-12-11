# Conception suspension–pneu : réponse au prompt de conception

Ce document est l’entrée du prompt 02 du plan 107. Il répond aux quatre parties de `docs/todo/evolution-modele-global.md` à partir des plans 107, 108 et 109 et du solveur actuel. Les coûts cités viennent des mesures existantes du dépôt ou sont marqués comme estimations. Les valeurs définitives sont fixées par les mesures du prompt 01 du plan 107.

## Synthèse

Recommandation : une **extension structurée** du solveur actuel, et non un nouveau couple écrit de zéro ni une référence multicorps en temps réel.

- **Conservé :** la coordonnée généralisée par roue avec tables cinématiques et travaux virtuels, le pneu à brosses analytique, la roue non suspendue, la filière FFB par travail virtuel et la compatibilité historique au bit près.
- **Remplacé :** le mélange statique/glissant de 0,25 à 0,75 m/s et la relaxation en distance cèdent la place à un état de déflexion de carcasse exprimé en vitesse de glissement, valide à vitesse nulle. Le paramétrage redondant du pneu (`peakSlipAngleDegrees`, `κ*`, longueur de relaxation, `staticGripMultiplier`) devient un jeu de grandeurs physiques dont ces valeurs dérivent.
- **Ajouté :** trains liés (tables à deux entrées), élément de pompage, compliance des silentblocs par état, thermique à couches avec nœud de gaz, et sous-cadence déterministe pour la thermique et l’usure.
- **Écarté :** Magic Formula 6.x calée sur banc (données interdites par le critère 2), FTire, CDTire et MF-Swift (coût et données), multicorps contraint en temps réel (coût et paramètres de silentblocs). Ils restent utiles comme références hors ligne au plan 107.

## Analyse des plans 107, 108 et 109

### Ce que les plans couvrent

- Compatibilité : bloc absent = historique au bit près, sélection à la composition, retour arrière par manifeste, grilles mixtes, rejeux et caches (contrats 108 et 109).
- Temps réel : 0 allocation, 1 000 et 2 000 Hz, 31 adversaires, série/parallèle, FFB à 360 et 1 000 Hz (contrat 107).
- Pureté : FFB mécanique, sorties de présentation sans rétroaction, un écrivain par état, chaque effort appliqué une fois (contrat 108).
- Séparation pneu/train : l’ordre de calibrage en quatre étapes du contrat 109 correspond à la partie 4 ci-dessous.
- L’ordre des prompts 108 (chargement, verticale, tangentiel, direction) suit l’ordre du pas.

### Écarts relevés

| # | Écart | Conséquence | Correction reportée dans les plans |
| --- | --- | --- | --- |
| 1 | Aucun prompt ne produit la réponse au prompt de conception ; le prompt 02 du plan 107 la suppose disponible | Blocage du prompt 02 | Ce document, cité par le contrat, le prompt 02 et le contexte du plan 107 |
| 2 | Les trois options du plan 107 sont trop grossières : la solution est hybride | Décision binaire mal posée | `decision.md` part du tableau de la partie 3 (contrat 107) |
| 3 | Budget peloton : aucun plan ne prévoit sous-cadence ni niveau de détail | Critère « 31 adversaires à 2 000 Hz » probablement intenable (voir « Budget CPU ») | Décision 107 ; appliquée aux prompts 06 du plan 108 et 04, 08 du plan 109 |
| 4 | Les bancs virtuels pneu seul et train seul (étapes 1 et 2 du contrat 109) ne sont confiés à aucun prompt, alors que le prompt 06 du plan 108 calibre déjà | Calibrage du pilote sans outil de séparation | Prompt 09 du plan 108, avant le calibrage |
| 5 | Le prompt 02 du plan 109 regroupe MacPherson, multibras, pushrod/pullrod, silentblocs, semi-rigide et pont rigide | Prompt trop large pour une session | Prompts 02, 11 et 12 du plan 109 |
| 6 | Sebring est quasiment plat ; la recette 108 demande un arrêt et un redémarrage en pente | Recette irréalisable telle quelle | Plan incliné headless et lieu fixé par la décision 107 (plan 108) |
| 7 | « Zéro sur-paramétrisation » n’est pas un critère d’acceptation | Paramètres compensatoires possibles | Contrat 107 (calibrage) et contrat du plan 108 |
| 8 | L’IndyCar est la seule voiture sans bloc `kinematics` | Le prompt 05 du plan 109 dépend de points durs pushrod à relever | Prompt 05 du plan 109, source fixée par la décision 107 |
| 9 | La thermique utilise une ambiante fixe de 20 °C | Couplage météo absent ; pression mal estimée | Contrat et prompt 04 du plan 109 |

## Partie 1 — Architecture suspension

### Approches comparées

| Approche | Fidélité | Données publiques | Coût par pas | Verdict |
| --- | --- | --- | --- | --- |
| Roue coulissante et pentes (mode historique) | Pas de trajectoire de roue, braquage induit nul | Faciles (fiches de géométrie) | Très faible | Conservée comme mode historique et repli sans cotes |
| Tables précalculées depuis les points durs, coordonnée généralisée et travaux virtuels (bloc `kinematics` actuel) | Trajectoire 3D, carrossage, pincement, voie, soulèvement et anti émergents | Cotes relevables sur photos et modèles 3D | Faible (interpolation bilinéaire) | **Retenue et étendue** |
| Multicorps contraint (type Chrono::Vehicle) | Élevée, inertie des bras et silentblocs | Masses des bras et raideurs de silentblocs rarement publiques | Élevé (contraintes itératives) | Référence hors ligne seulement |
| Courbes K&C paramétriques (gains publiés) | Moyenne | Partiellement publiques | Faible | Source alternative pour remplir les mêmes tables |

### Solution retenue

Un train est décrit par n coordonnées généralisées `q` et des tables produites au chargement, jamais dans le pas.

- **Train indépendant** : `q` = débattement de la roue, plus la course de crémaillère `s` à l’avant. La table `T(q, s)` donne le centre de roue `r`, l’axe de roue, la jacobienne `D = ∂r/∂q`, la rotation du porte-moyeu `∂θ/∂q` et les rapports de levier du ressort, de la barre et de l’élément de pompage.
- **Essieu semi-rigide** : deux coordonnées `(q_G, q_D)` et des tables à deux entrées, car le carrossage et le pincement de chaque roue dépendent de la torsion de la poutre. La poutre apporte une raideur de roulis `k_t`.
- **Pont rigide** : deux coordonnées d’essieu, pompage `z_a` et roulis `φ_a`, avec masse et inertie de roulis de l’essieu. Panhard, Watt ou quatre barres fixent le centre de roulis, le braquage de roulis et l’anti-cabrage par les tables `T(z_a, φ_a)`.
- **Producteurs de tables** : double triangle (existant), MacPherson, multibras à cinq biellettes (fermeture de cinq longueurs), pushrod/pullrod (basculeur dont le rapport dépend de `q`), courbes K&C paramétriques. Tous produisent le même format ; le pas n’en connaît aucun.

### Équations

Équation par coordonnée, avec `J_i` la jacobienne du point d’application de l’effort `i` :

`M(q) q̈ = Σ J_iᵀ F_i + (∂θ/∂q)ᵀ T_porte-moyeu − F_ressort − F_amort − F_butée − F_barre − F_pompage`

L’effort transmis au châssis est l’opposé, inertie de la roue comprise, comme dans le solveur actuel.

- **Ressort** : `F = k (x_s − x_0)`, `x_s` intégré par le rapport de levier `MR_s(q)`.
- **Barre antiroulis** : `F = ±k_a (x_G − x_D)` aux biellettes.
- **Élément de pompage (troisième ressort)** : `F = k_h (x_G + x_D)/2 + butée de pompage`. Raideurs ramenées à la roue : pompage `K_h = MR_s² k_s + MR_h² k_h/2`, roulis `K_r = MR_s² k_s + 2 MR_a² k_a`. Le découplage pompage/roulis sous fort appui en découle directement.
- **Amortisseur à quatre pentes** : `F = c_bv v` pour `|v| < v_c`, puis `c_bv v_c + c_hv (v − v_c)`, avec des pentes distinctes en compression et en détente. Pré-charge de gaz facultative.
- **Butée progressive** : `F = k_1 δ + k_3 δ³ + c_b δ̇` pour `δ = x − jeu > 0`. Les limites de course restent des impulsions (existant).
- **Anti-plongée, anti-cabrage et soulèvement** : émergents de `D` et de `∂θ/∂q`. Il faut déclarer où réagit le couple : frein extérieur (sur le porte-moyeu) ou intérieur, et arbre de roue (sur le châssis). Le solveur actuel ne distingue pas ces deux cas ; c’est un ajout nécessaire.
- **Compliance des silentblocs** (trains routiers) : état `δ = (Δpincement, Δcarrossage, recul)` par roue, avec `τ_c δ̇ + δ = C · F_moyeu`. `C` est une matrice 3×3 creuse (pincement/Fy, pincement/Fx, carrossage/Fy, recul/Fx). L’état modifie la pose au pas suivant (voir partie 3 pour l’absence de boucle).
- **Masse non suspendue** : `m_u` = roue, porte-moyeu, frein et la moitié des bras ; inertie de rotation séparée (existant).

### Paramètres

| Paramètre | Unité | Sens |
| --- | --- | --- |
| Points durs ou courbes K&C | m, rad/m | Géométrie ; une seule des deux sources par essieu |
| `k_s`, `k_a`, `k_h`, `k_t` | N/m, N·m/rad | Raideurs au composant |
| Rapports de levier | — | Tables issues de la géométrie, pas des paramètres libres |
| `c_bv`, `c_hv`, `v_c` (compression et détente) | N·s/m, m/s | Amortissement |
| Jeu, `k_1`, `k_3`, `c_b` de butée | m, N/m, N/m³, N·s/m | Butées et cales de pompage |
| `m_u`, masse et inertie d’essieu rigide | kg, kg·m² | Inertie non suspendue |
| `C`, `τ_c` | rad/N, m/N, s | Compliance (trains routiers seulement) |
| Frein et arbre : intérieur ou extérieur | booléen | Réaction des couples |

## Partie 2 — Architecture pneumatique

### Approches comparées

| Approche | Fidélité | Données | Coût | Verdict |
| --- | --- | --- | --- | --- |
| Magic Formula 6.x (+ MF-Swift) | Très haute en régime établi | Environ 100 coefficients ajustés sur banc TIRF ou Calspan | Moyen | Écartée (critère 2) |
| TMeasy | Bonne, combiné normalisé, dynamique à l’arrêt | Une quinzaine de valeurs à deux charges, estimables | Faible | Référence de comparaison au plan 107 |
| Brosse analytique (actuel, Fiala étendu) | Bonne ; Mz et chasse émergentes | Dérivables de dimensions, pression et μ | Faible | **Retenue comme cœur** |
| Brosse discrétisée | Plats et thermique locale fines | Mêmes données | 10 à 50 fois plus | Référence hors ligne |
| Anneau rigide ou flexible (FTire, CDTire) | Très haute | Mesures modales propriétaires | Prohibitif | Écartée |

Solution : brosse analytique paramétrée physiquement, carcasse à états de déflexion, radial à plusieurs sondes (existant), thermique à couches avec gaz, eau dépendante des sculptures, sol meuble de Bekker (existant).

### Contact et carcasse

Convention du dépôt : glissement longitudinal `ωr − Vx`, vitesse de roulement `V_r = ωr`.

- **Radial** : `Fz = max(0, k_z ρ + c_z ρ̇)`, `k_z = k_z0 (1 + k_2 ρ)` et `k_z0` affine en pression. L’effort ne devient jamais tractif ; la perte de contact est unilatérale.
- **Empreinte** : demi-longueur `a ≈ √(2 r ρ)`, largeur `w`. La chasse nominale `t_0 = a/3` (pression parabolique) en dérive.
- **Carcasse** : états `e = (e_x, e_y)` et torsion `ψ`. Effort `F = c e + d ė`. Avec la raideur de glissement de la brosse `C_s` et `k_v = C_s / (|V_r| + v_n)`, l’égalité entre l’effort de carcasse et celui de la brosse donne `ė = (k_v v_s − c e) / (k_v + d)`.
  - À l’arrêt, `k_v` devient grand et `ė ≈ v_s` : le pneu est un ressort. La voiture tient en pente sans dérive tant que `|c e| < μ_s Fz`, puis glisse avec `e` borné.
  - En roulage, on retrouve la relaxation avec `σ = C_s / c` : la longueur de relaxation n’est plus un paramètre.
  - L’équation est linéaire en `e` : mise à jour implicite exacte, sans itération. Ce schéma remplace `staticGripMultiplier`, le mélange 0,25–0,75 m/s et la relaxation en distance.
- **Torsion à l’arrêt** : `M_z = c_ψ ψ + d_ψ ψ̇`, bornée par le couple de pivotement `(2/3) μ Fz r_e` (`r_e` rayon équivalent de l’empreinte). C’est le couple de parking.

### Efforts en glissement

- **Combiné** : brosse existante, `λ = √(u_x² + u_y²)`, effort `μFz (3λ − 3λ² + λ³)` sous saturation. `tan α* = 3 μ Fz / C_α` et `κ* = 3 μ Fz / C_κ` sont **dérivés**, plus fixés.
- **Raideurs** : `C_α = 2 c_py a²` et `C_κ = 2 c_px a²`, avec `c_p` raideur de brosse par unité de longueur. Elles suivent la charge par `a` : la sensibilité de la raideur à la charge n’a plus besoin d’exposant (`peakSlipAngleLoadExponent` supprimé).
- **Sensibilité de μ** : `μ = μ_0 (Fz/Fz0)^(−n)`, un seul exposant (existant).
- **Post-pic** : `μ = μ_g + (μ_p − μ_g) exp(−v_exc / v_0)` (existant), jusqu’au blocage et au patinage.
- **Carrossage** : poussée `F_γ = C_γ γ`, optimum `μ_y(γ) = μ (1 − k_γ (γ − γ_opt)²)`, report de charge entre les trois bandes (existant).
- **Auto-alignement** : `M_z = −t(λ) F_y + M_zr`, forme de chasse existante. `decayExponent` n’est gardé qu’avec son essai d’identification (rapport des angles de pic de `M_z` et de `F_y`, valeur de catégorie tirée de la littérature) ; sinon il vaut 1.
- **Résistance au roulement** : `F_r = Fz (a_r + b_r V²)`, calée sur la classe d’étiquette européenne et la littérature, jamais sur une roue libre : le terme en `V²` se confondrait avec la traînée (contrat de calibrage aéro du plan 110).

### États évolutifs

- **Thermique** (24 cellules par roue conservées) :
  - surface (bande × secteur) : `C_s Ṫ_s = q_glisse + h_route (T_route − T_s) + h_air(V) (T_air − T_s) − G_sm (T_s − T_m)` ;
  - masse (par bande) : `C_m Ṫ_m = q_hyst + G_sm Σ(T_s − T_m) − G_mc (T_m − T_c)`, avec `q_hyst ∝ V Fz ρ tan δ` ;
  - carcasse : `C_c Ṫ_c = G_mc Σ(T_m − T_c) − G_cg (T_c − T_g) + G_j (T_jante − T_c)` ;
  - gaz : `C_g Ṫ_g = G_cg (T_c − T_g)`, pression `p = p_0 (T_g + 273,15)/(T_0 + 273,15)`.
  - `μ` lit la surface (fenêtre et pente à froid existantes). `c_p` et `k_z0` lisent la pression et la température de masse. `T_air` et `T_route` viennent de la météo et non plus de 20 °C fixes.
- **Usure** : par cellule (existant). Elle réduit `μ`, le rayon et la profondeur de sculpture `d_t`, qui alimente l’eau.
- **Plats et salissure** : existants (64 secteurs ; contamination par roue).
- **Eau** : `h_eff = max(0, h − k_d φ_v d_t)`, avec `φ_v` le taux d’entaille. Démarrage de l’aquaplanage de Horne `v_on = 1,76 √p[kPa]` (existant), modulé par `h_eff`. Portance `λ_h`, adhérence × `(1 − 0,85 λ_h)`, chasse × `(1 − 0,8 λ_h)` (existant). Un slick a `d_t = 0` ; un pneu pluie usé perd son drainage.
- **Sol meuble** : enfoncement de Bekker et poussée existants. Ajouter le cisaillement de Janosi–Hanamoto, `τ = (c + σ tan φ)(1 − e^(−j/K))`, pour la motricité sur terre, sable et neige. Glace et neige : `μ` de catalogue dépendant de la température.

### Paramètres

| Groupe | Paramètres | Dérivés, donc non paramètres |
| --- | --- | --- |
| Monte | `r_0`, `w`, série, `p_0`, masse, `d_t`, `φ_v`, construction radiale ou diagonale | `a`, `t_0`, `C_α`, `C_κ`, `σ`, `α*`, `κ*` |
| Carcasse | `k_z0`, `k_2`, `c_z`, `c_px`, `c_py`, `c`, `d`, `c_ψ` | — |
| Composé | `μ_p(T)` (optimum, largeur, pente), `μ_g/μ_p`, `v_0`, `n`, `C_γ`, `γ_opt`, `k_γ`, taux d’usure et de plat | — |
| Thermique | `C_s`, `C_m`, `C_c`, `C_g`, `G_*`, `h_air(V)` | `p(T_g)` |

## Partie 3 — Couplage et intégration solveur

### Ordre du pas

```text
entrée : états S_n (châssis, q, q̇, ω, e, ψ, δ_compliance, thermique)
1. pose     : T(q, s) + δ_compliance(S_n) → centre et axe de roue, D, ∂θ/∂q
2. contact  : sondes → ρ, ρ̇, normale, parts de surface ; une projection d’eau par roue
3. radial   : Fz = max(0, k_z ρ + c_z ρ̇)
4. tangent  : F_x, F_y, M_z depuis e, ψ de S_n et les vitesses de glissement ;
              mise à jour implicite exacte de e, ψ (aucune itération)
5. groupe motopropulseur : résolution implicite existante de ω avec ∂F_x/∂ω
6. suspension : ressorts, barre, pompage, amortisseurs, butées depuis q, q̇
7. efforts généralisés : Q = Σ Jᵀ F − F_susp ; réaction au châssis
8. aéro     : hauteurs et assiette depuis la pose de S_n → efforts
9. intégration : roue non suspendue en Euler linéairement implicite,
                 châssis en Euler semi-implicite (existant), limites par impulsions
10. direction : travail virtuel sur la crémaillère → couple colonne, assistance
11. sous-cadence : si (n + phase_voiture) mod N = 0 : thermique, usure, plats, salissure
12. publication : déformation, thermique, émissions ; rien n’est relu par 1 à 11
```

### Dynamique verticale

Ordres de grandeur : `m_u` de 15 à 60 kg, `k_z` de 200 à 450 kN/m, tangente de butée jusqu’à 2 MN/m. Au pire, `ω = √(2,4e6 / 15) ≈ 400 rad/s`, soit `ω·dt = 0,4` à 1 000 Hz. L’Euler semi-implicite reste stable (limite 2) mais déphase au talonnage.

Mise à jour de la roue non suspendue en Euler linéairement implicite, scalaire par coordonnée : `(m + dt c_eff + dt² k_eff) Δq̇ = dt Q_n`, avec `k_eff` et `c_eff` les tangentes du pneu, du ressort et de la butée actives. Le coût est négligeable et la stabilité est inconditionnelle, y compris pour les trains liés (système 2×2). La perte de contact annule `k_z` et `c_z` dans la tangente ; la reprise est amortie sans rebond numérique.

### Souplesse et dérive transitoire

- La carcasse est le seul porteur de la souplesse latérale du pneu (`c`). Les silentblocs ne portent que l’orientation et le recul (`δ`). Aucun état n’est partagé.
- Pas de boucle algébrique : `δ` lit l’effort calculé depuis les états de début de pas, puis il est intégré exactement.
- En linéaire, avec `C_t` la compliance de pincement : `σ_eff = σ / (1 + C_t C_α)` et gain établi `C_α / (1 + C_t C_α)`. Pour `C_t = 3,5e-6 rad/N` (0,2 °/kN) et `C_α = 100 kN/rad`, le produit vaut 0,35 : la réponse s’accélère un peu et le gain baisse de 26 %. Avec la mise à jour exacte de `e`, la stabilité ne dépend pas de `V dt / σ_eff`.

### Aérodynamique

Hauteurs et assiette lues sur la pose de début de pas, aux points de référence de la carte d’appui. La raideur de pompage effective est `k_h,tot − ∂F_aéro/∂h`. Un marsouinage physique peut donc apparaître, mais le schéma n’en crée pas tant que `(∂F/∂h) dt² / M ≪ 1`, ce qui tient largement (`2e5 × 1e-6 / 1 000`). Aucun filtre n’est appliqué.

### Couple FFB

Le couple colonne reste `Σ_i (∂s/∂θ_col) J_crémaillère,iᵀ [F_i ; M_z,i]` (existant). L’assistance devient une courbe `A(T_bt)` du couple de barre de torsion, avec `T_bt = T_col − A(T_bt)` résolu par deux itérations de Newton bornées ; `A = 0` pour une direction non assistée. Elle remplace le scalaire `roadTorqueRetention`. L’allègement à la limite et en aquaplanage vient de `t(λ)` et de `λ_h`, sans terme synthétique.

### Sous-cadence et déterminisme

Thermique, usure, plats et salissure à 250 Hz : `N = 4` à 1 000 Hz, `N = 8` à 2 000 Hz. Leur pas de temps reste identique quelle que soit la fréquence physique. La phase est l’indice de la voiture modulo `N`, ce qui répartit la charge du peloton. L’indice de pas vient de la session et repart de 0 au `Reset`, donc le rejeu reste au bit près. États préalloués par voiture, tables construites au chargement : 0 allocation par pas.

### Budget CPU

Base mesurée : 26 à 41 µs par pas et par voiture selon la machine et la charge (`docs/force-feedback.md`). Thermique actuelle : 6,9 µs par pas pour quatre pneus.

| Poste | Variation estimée par voiture et par pas |
| --- | --- |
| Thermique à couches (× 1,5) en sous-cadence 1/4 | environ −4 µs |
| Carcasse à états (remplace le mélange statique) | ±0,5 µs |
| Tables à deux entrées, pompage, compliance | +1 µs |
| Assistance de direction | +0,2 µs |
| **Total** | **environ −3 µs**, soit 25 à 40 µs |

Pour 32 voitures, on obtient environ 1,2 ms de calcul par pas. À 1 000 Hz, il faut au moins deux fils ; à 2 000 Hz (0,5 ms), au moins trois fils et une marge. Or `OpponentWorkers` attribue `clamp(P/2 − 2, 0, 6)` travailleurs : 2 sur 8 cœurs logiques, soit trois fils au total pour environ 400 µs de calcul. La marge est insuffisante. **Décision à prendre au plan 107** : adversaires à 1 000 Hz quand le joueur est à 2 000 Hz, plafond de travailleurs relevé, ou 2 000 Hz réservé aux machines d’au moins 12 cœurs logiques.

### Repris, adapté, remplacé

| Phénomène | Sort | Famille de scénarios |
| --- | --- | --- |
| Tables de cinématique, travaux virtuels | Repris, nouveaux producteurs | cinématique intégrée |
| Roue coulissante | Reprise (mode historique) | empreinte |
| Trains liés, pompage, compliance | Ajoutés | à créer (plan 109, prompt 01) |
| Intégration de la roue non suspendue | Adaptée (linéairement implicite) | vibreur, énergie passive |
| Brosse combinée, post-pic, sensibilité | Reprise, `α*` et `κ*` dérivés | glissement combiné |
| Adhérence statique, relaxation | Remplacées (états de carcasse) | arrêt, carcasse |
| Thermique, pression | Adaptée (couches, gaz, météo, sous-cadence) | thermique |
| Usure, plats, salissure, émissions | Reprises | usure, plats, émissions |
| Eau, aquaplanage | Adaptés (sculptures) | aquaplanage, pluie |
| Sol meuble | Adapté (cisaillement) | sol |
| FFB par travail virtuel | Repris, assistance par courbe | FfbPhysics, FfbPurity |

## Partie 4 — Données publiques et calibrage séparateur

### Sources communes

| Paramètre | Source publique |
| --- | --- |
| `r_0`, `w`, série, construction | Marquage normalisé du pneu, catalogue du manufacturier |
| `k_z0` | Rayon sous charge à charge et pression nominales (normes ETRTO et TRA) |
| `p_0` | Règlement, fiche de BoP ou manuel d’atelier |
| `d_t`, `φ_v` | Catalogue (profondeur neuve), photo de la bande |
| `μ` mouillé relatif, résistance au roulement | Classes de l’étiquette européenne des pneus (pneus routiers) |
| Fenêtre de température | Communication du manufacturier sur les plages d’utilisation |
| Ordres de grandeur de carcasse, poussée de carrossage, diagonaux | Pacejka, *Tire and Vehicle Dynamics* ; NBS Monograph 122 (domaine public) |
| Points durs | Photos, modèles 3D, plans de règlement |
| `k_s`, `k_a` | Catalogues de ressorts ; barre : `k = π G d⁴ / (32 L)` ramenée par son bras |
| Amortisseurs | Plages des catalogues de fabricants |
| Masses, répartition, hauteurs | Règlement, BoP, pesées publiées |
| Sol | Tables de Wong, *Theory of Ground Vehicles* |
| Aquaplanage | Formule de Horne (NASA, domaine public) |

### Par catégorie

- **Monoplaces et prototypes (IndyCar)** : points durs du pushrod et du basculeur relevés sur photos et modèles, dimensions de règlement, masse minimale. Ressorts, pompage et amortisseurs : plages publiées par la série et la presse technique. Le `μ` et la fenêtre du composé restent des estimations, contrôlées sur des temps au tour et des vitesses de passage publics. Pas de compliance : trains rigides.
- **GT modernes (GT3 R, AMG GT3, Cup)** : BoP (masse, hauteur minimale), pressions minimales publiées par l’organisateur, documentation technique publique du constructeur, photos d’homologation. Double triangle ou multibras équivalent. Compliance négligée ou faible.
- **Route et sportives** : manuels d’atelier (carrossage, pincement, chasse, inclinaison de pivot), données ETRTO, étiquette européenne, essais presse (freinage, accélération latérale). Compliance des silentblocs : plages de la littérature, marquées comme estimation.
- **Trains liés** : géométrie de la poutre ou du pont et de son guidage sur photos ; raideur de torsion depuis la section relevée ; lames de ressort depuis les catalogues.
- **Historiques diagonaux** : dimensions et pressions des manuels d’époque ; carcasse plus souple (`c_py` plus faible, `σ` plus long), poussée de carrossage plus forte, d’après NBS Monograph 122 et Pacejka.
- **Rallye et tout-terrain** : dimensions et sculptures des catalogues ; paramètres de sol de Wong.

### Essais séparateurs

Chaque paramètre a un seul essai d’identification. Les observables de voiture complète (temps au tour, accélération latérale maximale, distance de freinage) sont réservées au contrôle et ne servent jamais à l’ajustement.

| Essai | Isole | Identifie |
| --- | --- | --- |
| E1 Banc pneu virtuel, sans suspension | Pneu | `k_z0` (rayon sous charge), `a`, `C_α`, `C_κ`, `C_γ`, post-pic |
| E2 Banc K&C virtuel, pose imposée, loi d’adhérence coupée | Train | Gains de carrossage et de pincement, centre de roulis, anti, rapports de levier |
| E3 Effort imposé au moyeu, sans pneu | Silentblocs | Matrice `C`, `τ_c` |
| E4 Équilibre statique | Ressorts (`k_z` déjà connu) | Pré-charges, hauteurs, poids par roue |
| E5 Gradient de roulis à faible accélération latérale | Raideurs de roulis (indépendant de `μ`) | `k_a`, `k_s` contrôlés |
| E6 Braquage en échelon à deux vitesses | `σ` (retard proportionnel à `σ/V`) contre compliance (instantanée) | Contrôle croisé de `c_py` et de `C` |
| E7 Couple de parking à l’arrêt | Torsion du pneu (géométrie déjà fixée par E2) | `c_ψ` |
| E8 Freinage en ligne droite | Anti-plongée (E2) contre ressorts (E4) | Contrôle du tangage |
| E9 Montée en pression à chaud | Bilan thermique (loi des gaz sans réglage) | `G_cg`, `C_g`, `h_air` |
| E10 Mouillé | Sculptures et eau | `k_d`, rapport `μ` mouillé/sec |

Règle d’attribution d’un écart : si E5 et E8 concordent mais que le gradient de sous-virage diverge, l’écart est attribué au pneu ; si E1 concorde et que E5 diverge, il est attribué au train. Une modification d’un sous-système est suivie de l’essai qui isole l’autre, ce qui correspond à l’étape 4 du contrat 109.

## Décisions à soumettre à l’utilisateur

1. Budget du peloton à 2 000 Hz : adversaires à 1 000 Hz, plafond de travailleurs relevé, ou machines d’au moins 12 cœurs logiques.
2. Remplacement de l’adhérence statique par les états de carcasse : il change le ressenti à l’arrêt et au démarrage, donc toute voiture basculée.
3. Sous-cadence de 250 Hz pour la thermique et l’usure.
4. Lieu de la recette en pente du pilote, Sebring étant plat.
5. Source des points durs de l’IndyCar et incertitude acceptée.
