# Prompt 02 — Étendre les trains indépendants

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parc.md](contrat-parc.md), [C3](../../etudes/migration-physique/contrat-vertical-aero.md), [C5](../../etudes/migration-physique/contrat-phenomenes.md).

- Ajouter les producteurs de tables des trains indépendants non couverts par le pilote : MacPherson, multibras à cinq biellettes, pushrod/pullrod à basculeur, courbes K&C paramétriques. Ajouter l’élément de pompage et la réaction des freins et arbres (intérieurs ou extérieurs). Les trains liés et la compliance relèvent des prompts 11 et 12. Réutiliser le contrat de pose et la voie de calcul d’effort.
- Points de départ : `Suspension/AxleKinematics.cs` (~92–120), `VehicleSimulator.Kinematics.cs` (~193–258), `VehicleSimulator.Suspension.cs` (~130–216).
- Garder intacts les scénarios et seuils du Prompt 01. Cibler pompage/roulis, anti-plongée/anti-cabrage, butées, symétrie et énergie passive. Sortie : couverture analytique par architecture indépendante avec signes et efforts vérifiés.
