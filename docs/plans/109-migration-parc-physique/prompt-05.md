# Prompt 05 — Migrer l’IndyCar

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md).

- Relever d’abord les points durs pushrod et basculeur de `content/vehicles/indycar_2026_road` (seule voiture sans bloc `kinematics`) depuis la source retenue par la décision, avec leur incertitude dans la fiche. Calibrer puis qualifier la voiture selon le contrat et sa fiche SPECIFICATIONS. Couvrir les trois montes et mesurer l’assiette dynamique avec la charge aéro, le talonnage et la réponse en pompage.
- Cibler les scénarios de réglage IndyCar, les comparaisons de montes, le contact, l’aéro et le coût. Garder intacts les seuils et scénarios du Prompt 01. Essai à Road Atlanta sous charge et sur relief.
- Sortie : bascule autorisée par les preuves et validation en jeu, ou écart documenté.
