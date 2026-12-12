# Prompt 12 — Ajouter la compliance des silentblocs

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C4](../../etudes/migration-physique/contrat-tangent-ffb.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md).

- Ajouter l’état de compliance par roue (pincement, carrossage, recul) piloté par l’effort au moyeu calculé depuis les états du début de pas, avec sa constante de temps et sa mise à jour exacte. Aucune boucle algébrique avec la carcasse du pneu ; la souplesse latérale du pneu reste dans le seul état de carcasse.
- Points de départ : `VehicleSimulator.Kinematics.cs` (~193–258), `VehicleSimulator.TireForces.cs`, banc train seul du plan 108.
- Garder intacts les scénarios et seuils du Prompt 01. Cibler compliance, réponse en braquage à deux vitesses, absence de double comptage, 0 allocation et historique. Sortie : gain et longueur de relaxation effectifs conformes à `σ/(1 + C_t C_α)` à la tolérance du contrat.
