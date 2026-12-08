# Contrat — aspect des bandes

Lu par les prompts 04, 05. u = UV.x ; p = position monde au sol (m) ; q = (abscisse monde dominante, altitude) sur le mur ; `noise` = bruit de valeur du shader de rubans existant. Aucun fondu aux extrémités.

## Sol (`wallfoot`)

- grain = 0,6 noise(p×90) + 0,4 noise(p×240) ; patch = 0,6 noise(p×1,3) + 0,4 noise(p×4,5).
- bord = 0,35 + 0,65 patch ; tapis = 1 - smoothstep(0,35 bord ; bord ; u).
- liseré = 1 - smoothstep(0 ; 0,04 / W ; u) (W = `widthMeters`).
- couleur = mélange((0,045 ; 0,043 ; 0,040), (0,170 ; 0,125 ; 0,075), tone) × (0,7 + 0,6 grain) ; liseré : couleur × 0,35.
- alpha = max(0,85 liseré ; 0,75 tapis × (0,55 + 0,45 grain)) × opacité. Rugosité 0,92, spéculaire 0,25.

## Mur (`wallbase`)

- haut = 0,25 + 0,75 (0,7 noise(q×(1,7 ; 0)) + 0,3 noise(q×(9 ; 0))).
- voile = 1 - smoothstep(0,15 haut ; haut ; u).
- éclaboussures = step(0,78 ; noise(q×(38 ; 45))) × (1 - u).
- couleur = mélange((0,050 ; 0,047 ; 0,043), (0,150 ; 0,112 ; 0,070), tone) ; pied (u < 0,12) × 0,5.
- alpha = saturate(0,70 voile + 0,35 éclaboussures) × opacité. Rugosité 0,9.

Pluie : Godot applique `paved_wet_film(rg_offroad_wetness, …)` ; Unreal comme les rubans existants. Fondu par la distance : celui des rubans existants.
