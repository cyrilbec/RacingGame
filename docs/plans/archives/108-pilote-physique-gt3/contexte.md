# Chantier « Pilote physique GT3 » — contexte

Le pilote est la Porsche 992 GT3 R livrée, à Sebring. Le modèle historique sert de contrôle avec les mêmes commandes, réglages et états initiaux. Activer le nouveau modèle au chargement du véhicule. Les garde-fous s’appliquent aux modes solo, adversaires, réinitialisation et rejeu. Le choix de modèle et les signaux quantifiés sont fixés par le plan 107. Le pilote garde l’aéro actuelle, sans sillage ; le plan 110 suit.

## Points d’intégration vérifiés

- `VehicleSimulator.Advance` orchestre la géométrie, l’aéro, les contacts, les efforts, le groupe motopropulseur, la direction et le châssis. `VehicleSimulator.Suspension.cs` possède l’ensemencement, les efforts verticaux et l’intégration du débattement. `VehicleSimulator.Kinematics.cs` et `Suspension/AxleKinematics.cs` relient pose, dérivées et effort généralisé.
- `VehicleSimulator.TireForces.cs` et `VehicleSimulator.Tires.cs` possèdent une partie des états et du couplage contact–pneu. `ITireForceModel` isole déjà la loi d’efforts stationnaire. La carcasse, les surfaces humides ou meubles, l’usure et la thermique ont déjà des scénarios.
- La révision globale du solveur affecte les rejeux et trajectoires optimales. L’identité numérique des voitures historiques et la capacité à relire un ancien rejeu se contrôlent par des preuves distinctes.

## Recette du pilote

Comparer historique et opt-in à Sebring. Reproduire passage sur un vibreur avec délestage et reprise du contact, freinage dégressif avec braquage, puis arrêt et redémarrage en pente. Sebring étant plat, la pente est vérifiée par un scénario headless sur plan incliné et en jeu au lieu fixé par la décision 107. Relever sans retoucher les réglages pendant la comparaison. Juger le rebond après contact, la progressivité à la limite, le maintien à l’arrêt et la cohérence du couple au volant avec la charge. L’étude 107 fixe les valeurs et tolérances, y compris les conditions de banc et les critères de retour arrière.
