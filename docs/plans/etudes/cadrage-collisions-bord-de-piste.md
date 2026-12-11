# Cadrage : collisions et casse des objets de bord de piste

**Statut** : décidé (option B, Sebring en premier incrément ; dynamiques = plots et panneaux seulement)
**Date** : 2026-12-11

## Symptôme
La voiture traverse les panneaux et les plots sans effet. Seul Sebring a des colliders de bord de piste (`trackside_physics.json`) ; Daytona, Long Beach et Road Atlanta n'ont que du visuel et des murs (`obstacles.json`).

## Réussi si
- Scénario / mesure : scénario `RacingGame.Physics.Headless` « choc plot / panneau » : plot percuté à vitesse donnée = projeté (vitesse et distance dans une plage) ; panneau cassé au-dessus d'un seuil d'impulsion, intact en dessous. Option désactivée : sortie identique au bit à la version actuelle. Banc de cadence 2 000 Hz sans `AVERT` avec option activée, sur chaque circuit.
- Essai en jeu : sur chacun des 4 circuits, percuter un plot (projeté, voiture peu ralentie), un panneau à faible puis forte vitesse (intact / plié ou cassé), un poteau ou une barrière (choc dur, aucune casse).

## Priorité et hors périmètre
Priorité : coût CPU, puis ressenti, puis fidélité physique.
Hors périmètre non précisé par l'utilisateur ; par défaut : dégâts carrosserie, débris persistants, effets son et rendu spécifiques, multijoueur et replays.

## Contraintes dures
- Option du launcher (catalogue d'options de l'hôte, modèle `controls.inputHud`) qui coupe tout ; désactivée, sortie identique au bit.
- Tenue du pas à 2 000 Hz, aucune allocation dans `Step`, unités SI, ISO 8855.
- Client : données uniquement via le contrat de frontière (RG1003), aucune règle de simulation côté client.
- 4 circuits : Sebring, Daytona, Long Beach, Road Atlanta.

## État existant
- Collisions : `VehicleSimulator.Chassis.cs`, `Track/StageCollisionQuery.cs` (boîtes orientées), `IExternalContactTarget.ApplyContactImpulse`, `ChassisContactModel`. Aucun corps rigide générique non-voiture.
- Manifeste Sebring : `trackside_physics.json`, chargé par `TireBarrierManifest.cs` et `StagePackage.cs` ; familles `mobile`, `rigid`, `tireBarrier`, profil `traffic-cone`. Comportement actuel de `mobile` non vérifié.
- Placement visuel : `TracksideField.cs` (+ `.Dynamic.cs`) côté Godot ; sources `content/stages/<id>/trackside.json`, `dressing.json`.
- Options : `OptionCatalog.<Groupe>.cs`, `OptionTypes.cs` ; tests `OptionsScenarios.cs` (`ExpectedIds`) ; procédure « Ajouter une option » dans `docs/ARCHITECTURE.md`.
- Daytona : environ 3 800 pneus, 1 700 poteaux, 770 glissières.

## Options
| Option | Gain sur « réussi si » | Coût | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Statique + événement de casse | Panneaux seulement, pas de plots projetés | ~5 prompts | Faible | Non, insuffisante |
| B. Corps légers éveillés par proximité, nombre actif borné, rupture par seuil d'impulsion | Tout | ~8-10 prompts | Moyen (coût 2 000 Hz, déterminisme) | Non |
| C. Solveur d'impulsions général (Catto/Box2D, rupture à la Bullet) | Fidélité maximale | > 12 prompts | Élevé | Oui (coût CPU) |

## Option retenue et pourquoi
B : seule à couvrir « plots projetés » et « panneaux cassés » en respectant la priorité CPU, grâce à l'éveil par proximité et au plafond de corps actifs. Dynamiques : plots et panneaux seulement ; pneus, glissières et poteaux restent rigides (Daytona).

## Mesures préalables (premier prompt du plan)
- Vérifier ce que font déjà `mobile` et `traffic-cone` sur Sebring.
- Banc headless 2 000 Hz sur Sebring avec le manifeste actif : coût du test voiture / objets, base de référence pour le budget.

## Pré-mortem : causes et contre-mesures
- Coût du pas dégradé sur Daytona (milliers d'objets) : grille de proximité, plafond de corps actifs, banc de cadence par circuit comme critère de sortie.
- Sortie différente option désactivée : scénario de non-régression bit à bit avec option coupée.
- Génération des colliders des 3 autres circuits imprécise (objets mal placés ou mal classés) : script de génération avec rapport de comptes par famille, `— essai en jeu` par circuit.
- Plot projeté trop fort ou voiture trop freinée : plages de réglage dans le scénario, essai en jeu.
- Seuil de casse mal calibré : seuil en impulsion (N·s) exposé dans le manifeste, essai en jeu à plusieurs vitesses.
- Casse visible côté client mais pas synchronisée : état des objets transmis uniquement via le contrat de frontière, scénario `FrontiereReglagesScenarios`.
- Option absente ou non appliquée en partie : `ExpectedIds` à jour, option non modifiable en cours de partie.

## Questions ouvertes
- Hors-périmètre à confirmer (dégâts carrosserie, débris, sons).
- L'objet cassé disparaît-il, est-il remplacé par un modèle plié, ou reste-t-il au sol ?
- Remise à zéro des objets au redémarrage de la session.
