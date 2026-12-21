# Prompt 03 — Banc en boucle locale UDP et débit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-udp.md](contrat-udp.md) (sections 5 et 6).

- **Objectif** : `NetworkRigSetup.Transport` (`RigTransport.Udp`) ; les scénarios du 3a et du 3b repassent en UDP réel sur 127.0.0.1 avec les conditions de référence injectées ; relevé du débit par type de message.
- **Fichiers de départ** :
  - `src/RacingGame.Harness/NetworkRig.cs` (`NetworkRigSetup`, construction du serveur et des clients, `AddClient`, `RunFor`) ;
  - `src/RacingGame.Harness/DeuxClientsScenarios.cs`, `ContactReseauScenarios.cs`, `PisteReseauScenarios.cs`, `ParticipantsScenarios.cs` (paramètre de transport à ajouter, seuils inchangés) ;
  - `src/RacingGame.Race.Udp` (prompt 02).
- **Tests** : `tests/RacingGame.Reference.Tests/Multijoueur/UdpBoucleTests.cs` : un cas par scénario du § 6, plus le relevé de débit (2 cas, sans seuil, valeurs écrites dans la sortie du test).
- **Règles** :
  - ne pas modifier les seuils des scénarios existants ni leurs tests ; un seuil inatteignable en UDP = `Bloqué (échec : …)` avec les chiffres mesurés et la cause supposée ;
  - les cas `Simulated` existants restent identiques au bit près (`-Only Multijoueur` sans changement de valeur) ;
  - écoute sur 127.0.0.1 seulement.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier reference -Only UdpBoucle` ;
  - `-Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent ; le compte rendu donne les écarts mesurés (prédiction, contacts, piste) et le débit par type de message et par client dans les deux cas, et le total du serveur.
