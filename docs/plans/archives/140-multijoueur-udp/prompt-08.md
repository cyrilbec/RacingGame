# Prompt 08 — Failles laissées par le plan 3b

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-verification.md](contrat-verification.md) (section 4).

- **Objectif** : bornes de l'`EmitStep` reçu ; excuse de contact seulement après un contact relayé ; impulsions d'un humain vers une IA bornées ; `RaceServer.Reset` remet le pas à 0 ; `docs/ARCHITECTURE.md`, ligne « Limites laissées au plan 4 » remplacée par ce qui est fait.
- **Fichiers de départ** :
  - `src/RacingGame.Race.Server/Plausibility.cs` (`Check`, excuses), `RaceServer.cs` (`OnCarState`, `OnContact`, `Reset`, `AdvanceStep`), `AiWorld` (masse et inertie d'une voiture IA : à retrouver par grep de `MassKg` dans `src/RacingGame.Race.Server`) ;
  - `src/RacingGame.Race.Protocol/ClockedConnection.cs` (conversion des pas) ;
  - `tests/RacingGame.Race.Tests/PlausibilityTests.cs`, `RaceServerTests` (à retrouver par grep).
- **Tests** : cas unitaires du § 4 ; scénarios `Multijoueur` existants (« Vraisemblance » : client honnête sans alerte, tricheur exclu) inchangés.
- **Règles** :
  - un client honnête n'a toujours aucune violation (`-Only Multijoueur`) ;
  - ne pas modifier les seuils des scénarios existants ; un seuil faux = `Bloqué (échec : …)`.
- **Scénarios d'itération** :
  - `./tools/test.ps1 -Palier unit -Only Plausibility` ;
  - `-Palier reference -Only Multijoueur` ;
  - `-Palier unit,architecture`.
- **Critère de sortie** : les tests passent.
