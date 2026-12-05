# Prompt 05 — Bancs et sorties propres à la machine

Modèle : Sonnet, thinking low (déplacements bornés, points d'entrée donnés)

Contrats à lire : [contrat-objectifs.md](contrat-objectifs.md), [contrat-audit.md](contrat-audit.md), [contrat-lanceur.md](contrat-lanceur.md).

- Objectif : la suite bloquante ne vérifie plus aucune durée et n'imprime aucune valeur propre à la machine hors lignes `~` ; le banc (`--bench`) porte toutes les mesures de temps réel et de coût, aux seuils actuels.
- Fichiers de départ : section « Prompt 05 » de `contrat-audit.md` ; `Program.cs` (`Run`/`Bench`, l. ~287, ~560, ~570, ~631-640, ~660, ~678-680, ~709-718).
- Bancs : chaque corps de banc va dans un type dont le nom finit par `Bench` (par exemple `RealtimeBench`, `CostBench`) sous `src/RacingGame.Physics.Headless/Bench/`, appelé par `Bench(...)` ; un contrôle qui mêlait allocation et durée est scindé : la partie allocation reste `Run(...)` avec son assertion exacte, la partie durée devient `Bench(...)` avec son seuil exact. Libellés existants conservés ; un nouveau libellé de banc reprend le libellé d'origine suivi de ` : durée`.
- `HeadlessOptions.Usage` (`HeadlessOptions.cs`) : documenter `--bench`.
- Interdits : seuil modifié, assertion retirée, banc ajouté sans contrôle bloquant de la logique quand il en existait un.
- Scénarios d'itération : `RG_ONLY="émissions|pare-brise|adversaires|aérodynamique|contact|empreinte|suspension|dynamique"` puis `--bench` complet (seul sur la machine) ; deux passes de la suite filtrée, empreintes identiques.
- Critère de sortie : suite filtrée et banc verts ; `RG_LIST=1` avec et sans `--bench` cité dans le compte rendu (nombre de contrôles de chaque côté).
