# Prompt 04 — Intégrer les états du pneu et leurs sorties

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C2](../../etudes/migration-physique/contrat-etat-cadence.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md).

- Appliquer les écarts attestés du contrat thermique/usure : couches surface, masse, carcasse et gaz, pression par le gaz, ambiante d’air et de route lues dans la météo au lieu de 20 °C fixes, sous-cadence fixée par la décision. Vérifier le bilan dissipatif, la circulation de chaleur, la pression, l’évolution d’adhérence et le plat périodique. Vérifier salissure et récupération. Publier les nouvelles grandeurs depuis l’hôte si le dossier de décision l’exige.
- Points de départ : `VehicleSimulator.TireForces.cs` (~183–224), `VehicleSimulator.Advance` (~394), `Program.cs` (~775–823), procédure FrameView dans le README de `RacingGame.Host`.
- Garder intacts les scénarios et seuils du Prompt 01. Cibler thermique, usure, émissions, flat spots, architecture et frontière. Sortie : preuve de sens physique et publication sans rétroaction.
