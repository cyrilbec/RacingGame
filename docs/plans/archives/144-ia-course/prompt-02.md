# Prompt 02 — Mesure, seuils et réglage

Modèle : Sonnet, thinking high (réglage sur des courses entières)

Contrats à lire : [contrat-course.md](contrat-course.md)

Lancer les scénarios C1 à C5 (plan 142) et R1 à R8, fixer les seuils par la mesure, régler les constantes de `RacecraftSettings` et `TacticalSettings`, puis mesurer 31 IA au banc.

## Validation

`./tools/test.ps1 -Palier reference -Only IaCourse`, puis `-Palier unit,architecture` et `-Palier bench`
