# Prompt 07 — Mesure des coûts du temps qui avance

Modèle : Sonnet, thinking low

- Objectif : au banc, Road Atlanta, ×60, de 19:30 à 21:30, préréglage Haut (annoncer la résolution) : `gpu_ms` moyen et pire image dans les deux moteurs, F+21 actif puis coupé ; cadences physique et FFB (`--bench` headless).
- Seuils : surcoût moyen ≤ +0,5 ms GPU par rapport à ×1 à la même heure ; pire image ≤ +4 ms au moment d'un pas ; aucun `AVERT` de cadence physique ni FFB.
- Dépassement : allonger le pas (0,1° ou 4 s) dans `SkyStepper` et le contrat, remesurer une fois ; toujours au-delà : le signaler.
- Scénarios : `RG_ONLY=ciel : horloge de séance` si le pas change.
- Critère de sortie : section « Mesures du plan 90 » dans `docs/plans/archives/heure-nuit-saisons-sondes.md`.
