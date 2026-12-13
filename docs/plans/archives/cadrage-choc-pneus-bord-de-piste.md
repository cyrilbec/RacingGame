# Cadrage : choc réaliste contre les pneus de bord de piste

**Statut** : décidé (option A, tous les circuits, option launcher séparée)
**Date** : 2026-12-11

## Symptôme
Au choc contre une pile de pneus : arrêt trop brutal, rebond trop sec, pneus immobiles (aucune dispersion). Impression en jeu, non mesurée ; circuit concerné non précisé.

## Réussi si
- Scénario / mesure : scénario `RacingGame.Physics.Headless` « choc pneus » : impact frontal à ~28 m/s (100 km/h) ; décélération pic et rebond (vitesse de sortie / d'entrée) dans des plages réalistes (rebond faible, énergie absorbée majoritaire), course de pénétration plausible. Option coupée : sortie identique au bit. Banc 2 000 Hz sans `AVERT`.
- Essai en jeu : Sebring, frontal ~100 km/h contre une pile de pneus : décélération progressive, pas de rebond sec, pneus déplacés.

## Priorité et hors périmètre
Priorité : fidélité physique, puis ressenti, puis CPU (arbitrage à confirmer, cf. contrainte Daytona).
Hors périmètre (par défaut) : choc latéral en glisse (non retenu comme essai), dégâts carrosserie, sons, rendu spécifique, FFB matériel.

## Contraintes dures
- Remet en cause la décision du plan 113 : « pneus, glissières et poteaux restent rigides » (`contexte.md`, 2026-12-11).
- Option désactivable dans le launcher (demande utilisateur) : catalogue d'options de l'hôte (`OptionCatalog.<Groupe>.cs`, `ExpectedIds` dans `OptionsScenarios.cs`, procédure « Ajouter une option » de `docs/ARCHITECTURE.md`), modèle `ControlsService.SetTracksidePhysics(bool)` du plan 113 ; à décider : sous-option distincte ou réutilisation de l'option du plan 113. Désactivée : pneus comme aujourd'hui.
- 2 000 Hz, aucune allocation dans `Step`, SI, ISO 8855 ; option qui coupe tout, sortie identique au bit.
- Client : données par le contrat de frontière uniquement (RG1003).
- Daytona : ~3 800 pneus.

## État existant
- Sebring a déjà des barrières de pneus compressibles (`TireBarrierManifest.cs`, `PhysicsSession.TireBarriers.cs`, `Track/TireBarrierDefinition.cs`) : butée ~1 m, compression, amortissement, pic et rebond mesurés par `TireBarrierScenarios.cs`. Les pneus ne se déplacent pas.
- Autres circuits : pneus dans `obstacles.json` (murs rigides) ; plan 113 ne les change pas.
- Collisions : `VehicleSimulator.Chassis.cs`, `StageCollisionQuery.cs`, `IExternalContactTarget.ApplyContactImpulse`.
- À vérifier : sur quel circuit le symptôme est observé (Sebring = modèle à recalibrer ; autre = mur rigide).

## Options
| Option | Gain sur « réussi si » | Coût | Risque | Éliminée ? |
|---|---|---|---|---|
| A. Recalibrer le modèle compressible de Sebring (amortissement, hystérésis, course) et l'étendre aux piles de pneus des autres circuits | Arrêt et rebond ; pneus immobiles | ~4-6 prompts | Faible | Non |
| B. A + pneus mobiles : corps légers éveillés par proximité, plafond de corps actifs, dispersion (extension du plan 113) | Tout | ~8-12 prompts | Moyen (coût Daytona, déterminisme) | Non |
| C. Piles de pneus en corps rigides articulés/empilés (solveur général) | Fidélité maximale | > 15 prompts | Élevé | Oui : coût CPU, 3 800 pneus |

Référence du domaine : barrières de pneus modélisées en ressort-amortisseur à hystérésis (absorption d'énergie majoritaire, restitution faible) ; source à confirmer par recherche web avant `/write-plan`.

## Option retenue et pourquoi
A, sur tous les circuits (Sebring, Daytona, Long Beach, Road Atlanta), avec une option de launcher séparée de celle du plan 113 (nouvel identifiant dans le catalogue, `ExpectedIds` à jour). Le modèle compressible existe, c'est le plus petit changement qui permette de juger. Les pneus restent fixes : « pneus immobiles » n'est pas traité ; B pourra suivre après le plan 113.
Conséquence : les piles de pneus de `obstacles.json` des 3 autres circuits (Daytona ~3 800) passent du mur rigide au modèle compressible ; le coût du pas à 2 000 Hz devient un critère de sortie par circuit.

## Mesures préalables (premier prompt du plan)
Mesurer le choc actuel : scénario à 28 m/s, pic de décélération, rebond, énergie absorbée, sur Sebring (barrière compressible) et sur un circuit à pneus rigides ; comparer à la plage réaliste.

## Pré-mortem : causes et contre-mesures
- Calibrage de référence introuvable : plages documentées dans le scénario avec leur source ; essai en jeu.
- Coût Daytona : grille de proximité, plafond de corps actifs, banc par circuit.
- Sortie changée option coupée : scénario bit à bit.
- Conflit avec le plan 113 (même zone de code) : exécuter après sa clôture ou amender son contexte.
- Voiture trop freinée, ressenti « mou » : plages de réglage exposées dans le manifeste, essai en jeu à plusieurs vitesses.

## Questions ouvertes
- Circuit où le symptôme a été observé (sert à la mesure préalable) ?
- Plan distinct du 113 (supposé, option séparée) : à confirmer à l'écriture.
- Génération des définitions de barrières depuis `obstacles.json` des 3 autres circuits : critère de classement « pneu » à définir au premier prompt.
