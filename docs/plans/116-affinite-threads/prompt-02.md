# Prompt 02 — Scénarios négatifs par rôle

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-affinite.md](contrat-affinite.md), [contrat-points.md](contrat-points.md).

- Objectif et périmètre : ajouter à `ThreadAffinityScenarios.Verify` les cas 3 et 4 du contrat (un cas négatif par rôle sur un vrai point, et le cas `Dsp` par `Record`). Aucun code de production modifié.
- Fichiers de départ : `src/RacingGame.Physics.Headless/ThreadAffinityScenarios.cs` (prompt 01) ; constructeurs `ReplayRecorder(IDriverCommandSource, int, bool)` (`src/RacingGame.Session/Replay/ReplayRecorder.cs`), `CabinVibrationQueue` (`src/RacingGame.Session/CabinVibration.cs`), `DeviceSampleBank` (`src/RacingGame.Controls/DeviceSampleBank.cs`) ; interface `IDriverCommandSource` (modèle de source triviale : `ParkedDriver` dans `src/RacingGame.Host/GameHost.cs`).
- Résultat attendu : les cas 3 et 4 échouent tant que les prompts 03 à 05 n'ont pas posé les assertions (le harnais n'a pas d'état « en attente ») ; c'est voulu. Ne pas affaiblir les cas pour les faire passer.
- Ce prompt écrit les scénarios ; les suivants ne modifient ni `ThreadAffinityScenarios.cs` ni ses cas. Un cas impossible à écrire tel quel = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=threads : affinité` (cas 1-2 verts, 3-4 rouges).
- Critère de sortie : compilation sans avertissement ; Acquis : liste des cas rouges attendus (nom du cas tel qu'affiché).
