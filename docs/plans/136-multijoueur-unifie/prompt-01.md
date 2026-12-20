# Prompt 01 — Mesures préalables et porte des contacts

Modèle : Sonnet, thinking high (inconnue décisive, réponse du corps à reproduire au bit)

Contrats à lire : [contrat-mesures.md](contrat-mesures.md), [contrat-contacts.md](contrat-contacts.md).

- **Objectif** : mesurer si les contacts asymétriques restent à ±10 % du symétrique (mesure 1 : la **porte**). Figer les références des mesures 2 et 3. Le jeu ne change pas de comportement.
- **À écrire** :
  - **Physics/Contracts** : `CarDescription`, `BodyResponseData` et `IExternalImpulseTarget`.
  - **Physics** : `VehicleSimulator.Describe` et `VehicleSimulator.ApplyExternalImpulse`. Faire passer `VehicleSimulator` par `BodyResponseData.Solve`, au bit près.
  - **Session** : `RemoteCarBody`, dans `src/RacingGame.Session/Race/`.
  - **Harness** : `ContactAsymetriqueScenarios` et `PelotonScenarios`.
  - **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/ContactAsymetriqueTests.cs` et `PelotonPariteTests.cs`. Les tests unitaires de `RemoteCarBody` et de l'identité `ApplyContactImpulse` / `ApplyExternalImpulse` vont dans `tests/RacingGame.Physics.Tests` et `tests/RacingGame.Session.Tests`.
- **Fichiers de départ** :
  - `src/RacingGame.Physics/VehicleSimulator.ExternalContact.cs` (`VehicleSimulator.ApplyContactImpulse`, `InverseContactMass`) ;
  - le champ `_bodyResponse` de `VehicleSimulator` ;
  - `src/RacingGame.Physics/Contracts/IExternalContactTarget.cs` ;
  - `src/RacingGame.Session/CarContactSolver.cs` (`CarContactSolver.Resolve`) ;
  - `src/RacingGame.Harness/AdversairesScenarios.cs` (`ConstantDriver`, `ManeuverDriver`) et `src/RacingGame.Harness/AiDriverScenarios.cs` (`SyntheticStage.Oval`) ;
  - `src/RacingGame.Host/GameHost.Compose.cs` (`GameHost.AiOpponentFactory`) ;
  - `tests/RacingGame.Reference.Tests/Ports/RealtimeAdversaireTests.cs`, comme modèle de test.
- **Mesure 3** : le banc du contrat, lancé une seule fois, sur une machine au repos.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only Multijoueur` ;
  - `-Palier unit -Only RemoteCar` ;
  - `-Palier unit -Only ExternalImpulse` ;
  - `-Palier reference -Only SoloIdentical` (sans adversaire, identique au bit près : l'empreinte du solveur ne doit pas bouger).
- **Critère de sortie** :
  - les tests sont écrits et passent, avec les constantes figées ;
  - l'empreinte du solveur et `SoloIdentical` sont inchangés ;
  - dans le compte rendu, les 4 combinaisons de la mesure 1 (valeur symétrique, valeur asymétrique, écart en %), le résultat de la mesure 2 (reproductible au bit, oui ou non, et la cause) et les chiffres de la mesure 3.
- **Reprise du 2026-12-20** : le commit `e2e6e74d` contient déjà les types, les scénarios et les tests (asymétriques en `Skip`). La porte a échoué par double résolution. Ne refaire que ceci :
  - les impulsions en vol (`contrat-contacts.md`) dans `RemoteCarBody` et `ContactAsymetriqueScenarios` ;
  - retirer le `Skip` de `ContactAsymetriqueTests` ;
  - relancer `-Only Multijoueur`.
- **Porte** : si un écart de la mesure 1 dépasse ±10 %, ou si l'interpénétration dépasse la limite, rendre `Bloqué (porte : <cas, fréquence, écart>)`.
  - Commiter quand même les scénarios et les tests, avec les tests asymétriques marqués `Skip` (raison : porte).
  - Ne pas ajuster la prédiction pour franchir le seuil : la suite du plan est alors revue avec l'utilisateur.
