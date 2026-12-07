# Prompt 12 — Mesure des coûts de nuit

Modèle : Sonnet, thinking low

- Objectif : mesurer au banc le budget de nuit (cas courant ≤ +1,0 ms GPU, pire cas ≤ +2,5 ms, par rapport au même circuit de jour) dans les deux moteurs, et la cadence physique et FFB (banc headless `--bench`).
- Conditions : préréglage Haut, 3440×1440 si possible (annoncer la résolution), banc seul sur la machine ; cas courant : Road Atlanta, 23:00, joueur et 5 adversaires, sec ; pire cas : Long Beach, 23:00, 31 adversaires dans le champ, pluie forte.
- Outils : `tools/godot/measure_night_lights.gd` de la sonde A (plan 87) et son équivalent Unreal.
- Dépassement : abaisser le défaut de F+19 (Lumières des adversaires) ou le plafond de sources de circuit, puis remesurer une fois ; toujours au-delà : le signaler, sans élargir le budget.
- Scénarios : aucun.
- Critère de sortie : tableau des mesures dans `docs/plans/etudes/heure-nuit-saisons-sondes.md`, section « Mesures du plan 89 ».
