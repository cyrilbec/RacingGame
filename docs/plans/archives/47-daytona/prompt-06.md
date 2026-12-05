# Prompt 06 — Relevé des dévers et du maillage

Modèle : Sonnet, thinking medium

- Objectif : chiffrer les relevés importés et leur régularité, pour savoir si un tremblement en jeu viendrait du maillage. Mesure seule : aucune correction du terrain ni de la physique.
- Outil : mode headless `--bank-report <id>` dans un nouveau fichier `src/RacingGame.Physics.Headless/BankReportTool.cs`, sur le modèle des modes `--build-rubber-map` (`Program.cs`, `RubberBaselineTool.cs`). Chargement : `StagePackage` (`src/RacingGame.Session/StagePackage.cs` ~55-90), requêtes `TryQuery` le long de la route.
- Mesure : tous les 0,5 m de station, aux décalages latéraux −6, −3, 0, +3, +6 m : dévers (degrés, composante de la normale transverse à la route) ; différence seconde de hauteur le long de la station `h(s+0,5) − 2·h(s) + h(s−0,5)` ; points sans sol.
- Sortie (quelques lignes) : dévers maximal et sa station ; plages de station où le dévers dépasse 20° ; maximum et 99ᵉ centile de la différence seconde, avec la station du maximum, dans ces plages et ailleurs ; nombre de points sans sol.
- Lancer sur `daytona` et sur `sebring` (référence). Une ligne dans `tools/README.md` ou le README headless.
- Scénarios d'itération : aucun (outil de mesure).
- Critère de sortie : dévers maximal entre 28 et 33° (annoncé 31°) ; hors de cette plage : `Bloqué` avec la sortie. « Acquis » : les chiffres des deux circuits et les stations à essayer en jeu (en particulier toute différence seconde dans les relevés supérieure à 3 fois le 99ᵉ centile de Sebring).
