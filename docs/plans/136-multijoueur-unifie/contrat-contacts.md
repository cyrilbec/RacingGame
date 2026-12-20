# Contrat — contacts asymétriques

Lu par les prompts 01 et 05.

**Conventions** :
- unités SI et repère ISO 8855 (+X avant, +Y gauche, +Z haut), en coordonnées monde ;
- un pas est un pas de physique du joueur, de durée dt = `SimulationRate.StepSeconds` ;
- la position de référence d'une voiture est `VehicleState.PositionMeters`, celle qu'utilise `VehicleSimulator.ApplyContactImpulse` (`_position`).

## Données de corps (prompt 01, `RacingGame.Physics.Contracts`)

- `CarDescription` (readonly struct, blittable) :
  - au plus 16 sphères de collision en repère caisse (centre en m, rayon en m) ;
  - `BodyResponseData`, copie publique et exacte des données qu'utilise `VehicleSimulator._bodyResponse` (lire son type ; mêmes champs, mêmes types flottants) ;
  - un rayon englobant.
- `CarDescription VehicleSimulator.Describe()` : sphères non écrasées (`_specs.ChassisCollisionSpheres`).
- `BodyResponseData.Solve(Vector3 localImpulse, Vector3 localArm)` : même résultat au bit que `_bodyResponse.Solve`. `VehicleSimulator` s'en sert pour lui-même, afin d'avoir une seule formule.

## Corps fantôme `RacingGame.Session.Race.RemoteCarBody` (prompt 01)

Classe publique scellée qui implémente `IChassisCollisionBody`. Aucune allocation après construction.

- `RemoteCarBody(in CarDescription description)`.
- `void SetSample(long step, in VehicleState state)` : enregistre l'état reçu de la voiture distante à la fin du pas `step`.
- `void PredictTo(long step)` :
  - Δt = (step − sampleStep) × dt ;
  - p = p0 + v0 Δt ;
  - q = Normalize(Concatenate(q0, CreateFromAxisAngle(ω0 / |ω0|, |ω0| Δt))), où la rotation monde est appliquée après q0 ; si |ω0| < 1e-6 rad/s, q = q0 ;
  - v = v0 et ω = ω0 (ω en repère monde ; convertir si `VehicleState.AngularVelocityRadPerSec` est en repère caisse, après vérification dans `VehicleSimulator`) ;
  - remet les accumulateurs à zéro.
- `GetCollisionSphere(i)` : sphère caisse transformée par (p, q). `GetBoundingSphere` : de même.
- `ContactVelocityAt(P)` = v + ω × (P − p).
- `InverseContactMass(P, n)` : même formule que `VehicleSimulator.InverseContactMass`, avec `BodyResponseData` et q.
- `ApplyContactImpulse(P, J)` :
  - J_tot += J et L_tot += (P − p) × J ;
  - (Δv, Δω) = `BodyResponseData.Solve` (impulsion et bras en repère caisse, résultat ramené en monde, comme dans `VehicleSimulator.ApplyContactImpulse`) ;
  - v += Δv et ω += Δω.
- `ApplyContactPositionShift(s)` : s_tot += s et p += s.
- `bool TakeImpulse(out Vector3 linearNs, out Vector3 angularNms, out Vector3 shiftMeters)` : vrai si l'un des trois est non nul, puis remet les accumulateurs à zéro.

## Application à la voiture cible (prompt 01)

- `IExternalImpulseTarget` (`Physics/Contracts`), implémenté par `VehicleSimulator` : `void ApplyExternalImpulse(Vector3 linearNs, Vector3 angularNmsAboutPosition, Vector3 shiftMeters)`.
  - Le calcul est celui de `ApplyContactImpulse`, avec `localImpulse` = Transform(linear, inverse) et `arm` = Transform(angular, inverse).
  - Le décalage s'ajoute à `_pendingPositionShift`, et l'effet est appliqué au début du pas suivant (`ApplyPendingContact`).
- **Test unitaire** : pour P, J quelconques, `ApplyContactImpulse(P, J)` et `ApplyExternalImpulse(J, (P − p) × J, 0)` donnent les mêmes vitesses à 1e-6 près en relatif.

## Arbitrage (prompt 05)

| Paire | Résolveur |
|---|---|
| IA contre IA | `CarWorld.ResolveContacts`, symétrique, dans le monde des IA |
| Joueur contre IA | session du joueur, contre le `RemoteCarBody` de l'IA |
| Humain contre humain (plan 3) | participant au plus petit `ParticipantId` |
| Voiture contre objet mobile | propriétaire de la voiture (inchangé) |

- `CarContactSolver.Resolve(bodies, centers, radii, count, localCount)` ne résout une paire (i, j), avec i < j, que si i < `localCount`. L'ancienne surcharge vaut `localCount` = `count`, et son comportement reste identique au bit près.
- Dans la session : le joueur est en indice 0, puis les fantômes, avec `localCount` = 1. Après la résolution, pour chaque fantôme, `TakeImpulse` donne un `ContactMessage` adressé à l'IA (`contrat-protocole.md`).
- Dans le monde des IA, il n'y a aucun fantôme du joueur au plan 1.
- **Registre** (`ContactLedger`, Session, compteurs préalloués) : un compte par paire et par pas, de chaque côté. Les tests exigent au plus une application par pas et par côté, et une somme des impulsions linéaires de la paire nulle à 1e-6 N·s près.
