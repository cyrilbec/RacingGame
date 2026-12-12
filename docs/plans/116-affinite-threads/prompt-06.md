# Prompt 06 — Suite complète, build livré et banc

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-affinite.md](contrat-affinite.md).

- Objectif et périmètre : vérifier les trois critères « assertions actives partout en développement, absentes du livré, cadence intacte ». Aucune nouvelle fonctionnalité.
- Étapes : suite headless complète (assertions actives) ; `./tools/native/publish-host.ps1` puis `./tools/native/run-bench.ps1` (build livré, `RgShippingBuild=true`) ; banc temps réel selon `docs/regles-agents.md`, « Validation » (la boucle et le FFB ont été touchés). Signaler tout `AVERT` de cadence et le confirmer au repos.
- Échec de la suite : vérifier s'il est préexistant (`git stash` ou comparaison avec `origin/main`) ; une assertion qui se déclenche sur un chemin légitime se corrige par élargissement (règle du contrat `contrat-points.md`, à lire alors) ; toute autre correction délicate = `Bloqué (échec : …)`.
- Fichiers de départ : aucun à modifier a priori.
- Critère de sortie : suite verte ; banc sans `AVERT` (ou `AVERT` confirmé préexistant) ; Acquis : µs de `rg_host_tick` du banc natif, durée de la suite, élargissements éventuels.
