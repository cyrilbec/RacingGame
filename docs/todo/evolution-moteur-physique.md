> **Contexte :** Tu travailles sur le moteur physique C# de `RacingGame` (`src/RacingGame.Physics/VehicleSimulator.cs`, `vehicle.schema.json`, solveur 1000 Hz en ISO 8855). La base du moteur doit rester intacte et **100 % rétrocompatible** avec les `vehicle.json` existants.
>
> **Objectif :** Faire évoluer le moteur avec 4 ajouts ciblés pour couvrir fidèlement les monoplaces modernes (ex. IndyCar 2026), les hybrides/électriques et les voitures assistées :
>
> 1. **3e ressort (*Heave / Third spring*) par essieu :** Ajouter un ressort et un amortisseur de pompage optionnels dans `suspension.front` et `suspension.rear` travaillant uniquement sur la compression moyenne gauche/droite (sans affecter le roulis).
> 2. **Module Hybride / ERS & Push-to-Pass :** Ajouter un bloc optionnel dans `engine`/`powertrain` gérant une MGU (couple/puissance max en déploiement et en régénération au freinage/décélération sur l’essieu moteur, capacité en kJ, limites par tour) et un mode Push-to-Pass (suralimentation turbo temporaire + quota). Intégrer le couple de régénération dans l'équilibre de freinage dynamique et la chauffe des disques.
> 3. **Assistance de direction (FFB) :** Ajouter un paramètre optionnel d'assistance sur la crémaillère/colonne (gain ou courbe selon couple/vitesse) pour garder un FFB cohérent entre voitures assistées (GT3/route) et non assistées (IndyCar).
> 4. **Sillage aéro différencié :** Permettre aux facteurs de sillage reçus par la session de moduler séparément la traînée ($C_x$) et la perte d’appui avant/arrière ($C_{z,\text{AV}} / C_{z,\text{AR}}$).
>
> **Contraintes d’implémentation :**
> - Tous les nouveaux champs de `vehicle.schema.json` doivent être optionnels avec des valeurs neutres par défaut.
> - Élimine ou clarifie dans le chargeur toute ambiguïté entre champs racines et surcharges (ex. `body.dragCoefficient` vs `aeroMap`, pression turbo absolue vs relative, signe du carrossage).
> - Propose d'abord le plan de modification des fichiers (`vehicle.schema.json`, structures solveur, `VehicleSimulator.cs`) et les tests de non-régression sur les bancs headless avant de coder.