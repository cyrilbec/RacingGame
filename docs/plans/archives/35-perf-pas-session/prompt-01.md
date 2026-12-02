# Prompt 01 — Mesure de référence à 31 adversaires

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : créer le scénario `charge à 31` du contrat, puis relever la référence. Aucun changement de `src/` hors de `RacingGame.Physics.Headless`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/AdversairesScenarios.cs` (`Rate` ~l.20, `Solver` ~l.48, `Build` ~l.52-61, `Cost` ~l.171-193 à prendre pour modèle) ; `src/RacingGame.Physics.Headless/Program.cs` (ligne `adversaires : coût par voiture` ~l.594). `PhysicsSession.AdvanceBatch(out bool)` est public. Le sous-agent ne cherche rien d'autre.
- Scénarios d'itération : `RG_ONLY=charge à 31|coût par voiture` ; fin de prompt : headless complet (`AGENTS.md`).
- Mesure : trois lancements isolés de `RG_ONLY=charge à 31`, sans autre charge sur la machine ; relever la médiane par fréquence.
- Acquis proposés : `référence CHARGE 1000 Hz <x> %`, `référence CHARGE 2000 Hz <y> %`, `µs par lot` des deux médianes.
- Critère de sortie : scénario présent, 0 octet alloué, deux médianes relevées.
