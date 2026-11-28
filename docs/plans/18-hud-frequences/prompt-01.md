# Prompt 01 — Compteurs de fréquence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif : créer `RateCounter`, `FrequencySnapshot`, `FrequencyRegistry` dans `src/RacingGame.Session/FrequencyMonitor.cs`, selon le contrat. Aucun branchement dans les boucles.
- Fichier modèle : `src/RacingGame.Session/RealtimeLoopMetrics.cs` (fenêtre, `Stopwatch`).
- Scénario « Fréquences : compteur » : 1 000 ticks/s pendant 2 s → 1 000 Hz ± 2 % ; plusieurs threads qui incrémentent ; 0 octet alloué par `Tick` et `Snapshot` ; santé Ok/Warn/Bad aux seuils.
- Scénarios d'itération : `RG_ONLY=Fréquences` ; fin de prompt : headless complet.
- Critère de sortie : scénarios verts, commit des fichiers du prompt.
