# Prompt 07 — Contrôles de vraisemblance

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-participants.md](contrat-participants.md) (section 5, scénario « Vraisemblance » du § 6).

- **Objectif** : `Plausibility` côté serveur (vitesse, gain de vitesse, téléportation, fenêtres d'excuse), portes par tiers de tour et tour annulé après une téléportation, avertissement, pénalité et exclusion, jeton refusé après exclusion.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/RaceServer.cs` (`OnCarState`, `OnContact`), `RaceDirector.cs` (`AddWarning`, `AddPenaltyMs`), `RaceTracker.cs` (comptage des tours) ;
  - `src/RacingGame.Harness/NetworkRig.cs` (connexion de test qui modifie les états postés).
- **Tests** : scénario « Vraisemblance » dans `ParticipantsTests` ; cas unitaires de chaque règle (valeur juste sous et juste au-dessus du seuil, fenêtre d'excuse) dans `tests/RacingGame.Race.Tests/PlausibilityTests.cs`.
- **Règles** :
  - aucune allocation dans le pas ; les IA ne sont pas contrôlées ;
  - ne pas modifier les seuils ni le scénario ; un faux positif sur le client honnête = `Bloqué (échec : …)` avec la règle et la valeur.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Plausibility` ;
  - `-Palier reference -Only Participants` et `-Only CourseTroisTours` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.