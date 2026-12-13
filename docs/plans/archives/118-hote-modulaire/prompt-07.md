# Prompt 07 — Budgets par module

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-registre.md](contrat-registre.md).

- Objectif et périmètre : option `HostOptions.MeasureFeatures`, chronométrage dans la boucle des modules, banc « hôte : coût par module », budgets calculés par la formule du contrat et écrits dans `HostFeatureEntry`, ligne `AVERT` au dépassement.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (boucle des modules), `src/RacingGame.Host/Features/HostFeatures.cs`, `src/RacingGame.Physics.Headless/HoteReferenceScenarios.cs` (séquence, à réutiliser sans la modifier), sortie `AVERT` existante du banc (grep `AVERT` dans `src/RacingGame.Physics.Headless/Bench/`).
- Mesure au repos (aucun build ni Godot en parallèle), deux passages, le plus bas retenu ; recopier les mesures dans le compte rendu.
- Contraintes : 0 allocation par `Tick`, option éteinte comme allumée ; référence intouchable.
- Scénarios d'itération : `RG_ONLY=hôte : coût par module|hôte : vue rejouée identique|ContratHote`.
- Critère de sortie : banc sans `AVERT` au repos ; Acquis : tableau compact `module µs-p99 budget-µs budget-%` (une ligne par module, sur 1 à 3 lignes).
