# Contrat — coalescence

Lu par les prompts 02 et 08. Repère, types et ordre du pas : [contrat-api.md](contrat-api.md).

## Règle physique

Deux gouttes dont les disques de contact se recouvrent (`|p_i − p_j| < a_i + a_j`) fusionnent :
- `V = V_i + V_j` (équivaut à `R = (R_i³ + R_j³)^(1/3)`) ;
- position et vitesse pondérées par le volume : `p = (V_i p_i + V_j p_j)/V`, `v = (V_i v_i + V_j v_j)/V` ;
- `a = ContactRadiusMeters(V, ContactAngleRad)` ; `Pinned = Pinned_i && Pinned_j` (une grosse goutte réévalue son seuil au sous-pas suivant et peut glisser) ;
- plafond : si `a > MaxContactRadiusMeters`, `V` est ramené à `CapFactor·a_max³`, l'excédent va au film de la cellule de `p` (filet d'eau).

## Algorithme (après le balai, à chaque sous-pas)

- Grille de hachage uniforme, cellule `c = 2·MaxContactRadiusMeters` (16 mm), `nx = ceil(W/c)`, `ny = ceil(H/c)` ; tableaux `head[nx·ny]` et `next[Capacity]` alloués au constructeur.
- Passe : `head = −1` ; insertion de chaque goutte vivante (`next[i] = head[cell] ; head[cell] = i`) ; pour i croissant, si i vivante : pour les 3 × 3 cellules voisines, pour chaque j > i vivante avec recouvrement → fusion de j dans i (j marquée morte), recalcul de `a_i`.
- Répéter la passe tant qu'une fusion a eu lieu, au plus 4 passes ; puis compactage (échange avec la dernière vivante). Ordre déterministe ; aucune allocation.

## Cas de référence (scénario `pare-brise simulé : coalescence`)

Air nul, f = (0, 0, g), `TrailThicknessMeters = 0`, appels `Step(1/240, 0, 0, f, [], 0)`.
- Deux gouttes D = 2 mm (V = 4,188790e-9 chacune) en (0,700 ; 0,4) et (0,702 ; 0,4) : 1 appel → `Count` = 1, V = 8,377580e-9, a = 2,025819e-3 m, X = 0,701 (± 1e-6), Y = 0,4.
- Deux gouttes a = 3,0 mm (V = 2,720699e-8, immobiles seules) à 4 mm d'écart horizontal : 1 appel → `Count` = 1, a = 3,779763e-3 (> 3,59 mm, seuil de gravité) ; 120 appels de plus → `VelocityY` < 0 (la grosse goutte glisse).
- Trois gouttes D = 2 mm en (0,698 ; 0,4), (0,700 ; 0,4), (0,702 ; 0,4) (les extrêmes ne se touchent pas : 4 mm > 3,216 mm) : 1 appel → `Count` = 1, V = 1,256637e-8 (la deuxième passe fusionne la troisième).
- Trois gouttes D = 2 mm en (0,697 ; 0,4), (0,700 ; 0,4), (0,703 ; 0,4) : `Count` = 2 (la fusion des deux premières, a = 2,026 mm à 4,5 mm de la troisième, ne la touche pas).
- Gouttes éloignées (a = 1,6 mm à 10 mm d'écart) : `Count` inchangé.
- Plafond : deux gouttes a = 7 mm (V = 3,456296e-7) à 5 mm d'écart → a = 8e-3 (± 1e-7), `Film.Volume()` > 0, `VolumeOnGlass()` conservé à 1e-6 près (relatif).
