# Prompt 01 — Référence, audit, conception, lanceur et premiers contrôles en temps virtuel

Modèle : Opus 5.5, thinking high (choix d'architecture du banc et invariants de déterminisme ; fait, conservé pour l'historique)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-constats.md](contrat-constats.md).

Fait par une session Opus autonome, avant le découpage du reste du chantier en prompts 02 à 11.

1. **Référence** : suite complète séquentielle (programme principal puis un processus par circuit) deux fois au repos, une fois sous charge CPU saturée, plus la répartition actuelle de `tools/verify.ps1` ; inventaire `RG_LIST=1` ; chiffres et échecs préexistants dans `contexte.md`.
2. **Audit** : classement des contrôles (déterministe ; horloge, ordonnanceur ou charge ; machine ; coûteux) consigné dans `contrat-audit.md` avec l'action de chaque fichier ; vingt contrôles les plus longs relevés.
3. **Conception** dans `contexte.md` : taxonomie, suite bloquante et banc, injection du temps, lanceur multiprocessus, gains attendus, ordre des lots.
4. **Premier lot** : registre (`CheckRegistry`), lanceur (`SuiteRunner`, un processus par contrôle, empreintes, résultats), culture invariante, banc `--bench`, points d'injection d'horloge (`RealtimeLoopOptions.Clock`, `PhysicsSession.Clock`, `ConfiguredDriver.Clock`, `OptimalLapOptions.Clock`, `IDeadlineWaiter`), boucle temps réel et chrono optimal en temps virtuel (`VirtualClock`, `SteppingClock`).
