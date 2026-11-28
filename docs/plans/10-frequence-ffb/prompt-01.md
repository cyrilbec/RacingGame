# Prompt 01 — Physique à 2 000 Hz par défaut

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-physique.md](contrat-physique.md).

- Implémenter le contrat « Fréquence de la physique ». Commencer par le renommage `ReferenceFrequencyHz`, sans changement de valeur, et vérifier que la sortie reste identique en `RG_ONLY`. Passer ensuite le défaut du jeu à 2 000 Hz.
- Contrôler les usages qui supposent la fréquence par défaut :
  - files audio de cabine et d'essuie-glace : fréquence transmise à la construction, capacité en secondes ;
  - repli de `ReplayLauncher` ;
  - interpolation de présentation.
- Ajouter 2 000 Hz aux scénarios qui balaient les fréquences : `RealtimeLoopScenarios` (listes l. 95 et 125, libellé « fréquences configurées »), la cohérence FFB 400/4 000 Hz si elle se généralise sans nouveau seuil, et `FfbPhysicsBenchmark`.
- Scénario « Fréquence physique 2 000 Hz » :
  - `SubStepsPerBatch` = 2, lots à 1 000 Hz ;
  - boucle temps réel pendant 1 s : 1 990 à 2 000 pas/s, aucun lot abandonné ;
  - un replay enregistré à 2 000 Hz se relit à 2 000 Hz ;
  - un replay à 400 Hz reste relu à 400 Hz.
- Reporter dans `docs/force-feedback.md` le coût mesuré par lot à 2 000 Hz (moyenne, p99, dépassements du budget de 1 ms).
