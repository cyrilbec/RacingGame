# Prompt 16 — Banc et plafond d'adversaires

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-course-rapide.md](contrat-course-rapide.md).

- Objectif : mesurer au banc le coût d'une course complète (trafic, dégâts complets, couche tactique) et fixer `QuickRaceLimits.MaxOpponents`.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Bench/` (modèle d'un contrôle de coût des adversaires, `grep -rn "adversaires : coût" src/RacingGame.Physics.Headless`), `src/RacingGame.Physics.Headless/CourseIaScenarios.cs` (mise en course).
- Ajouter le contrôle de banc « course IA : coût (N) » pour N ∈ {31, 23, 15, 11} sur Sebring, 60 s simulées en temps réel, aux seuils de cadence existants des adversaires (1000 Hz). `MaxOpponents` = plus grand N sans `AVERT` de cadence ; si aucun, 11 et le signaler. Lancer un contrôle à la fois, machine au repos.
- Scénarios d'itération : banc `RG_ONLY=course IA : coût` avec `--bench`.
- Critère de sortie : constante fixée et justifiée (chiffres dans « Acquis ») ; « course rapide : » toujours vert.
