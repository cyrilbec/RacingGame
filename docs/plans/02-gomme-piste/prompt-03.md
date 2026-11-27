# Prompt 03 — Outil de carte de référence et carte d'Imola

Modèle : Haiku, thinking low

Contrats à lire : [contrat-physique.md](contrat-physique.md).

**But.** Produire pour chaque circuit une carte « fin de week-end de course » et calibrer `depositPerJoule` / `marblesPerJoule`.

**Fichiers.** `src/RacingGame.Physics.Headless/` (option de ligne de commande, cf. `HeadlessOptions.cs`), nouveau `RubberBaselineTool.cs`, `src/RacingGame.Client/stages/imola_2024/stage.json` et `rubber.bin`, `tools/README.md`, `docs/integration-circuit-toolkit.md`.

**Travail.**
1. Option `--build-rubber-map --stages <dossier> --stage <id> [--car-laps 600] [--spread 0.35] [--seed 1]`.
2. Simuler un tour du pilote IA (réutiliser `LapSimulation` comme `OptimalLapScenarios`) avec une `TrackRubberState` vide et `DepositPerJoule = MarblesPerJoule = 1` → grille brute `G` (unités : joules).
3. Construire la référence : somme de `car-laps` copies de `G` décalées latéralement par une marche aléatoire lissée (écart-type `spread`, corrélée sur 50 m, graine fixe). Normaliser : gomme au 95e centile des cellules roulées = 1 ; billes au 95e centile = 0,6.
4. En déduire `depositPerJoule = 1 / (car-laps · p95(G.Rubber))` et `marblesPerJoule` de même, puis les écrire dans le bloc `rubber` de `stage.json` avec `"map": "rubber.bin"`.
5. Générer `imola_2024/rubber.bin` et afficher seulement : taille de la grille, p50/p95 de la gomme et des billes, valeurs écrites.

**Scénario.** La carte d'Imola se charge ; sur la trajectoire de l'IA, gomme moyenne > 0,6 ; à 4 m de la trajectoire, < 0,2 ; billes surtout à l'extérieur des virages (rapport extérieur/intérieur > 2 sur les 5 virages les plus serrés).

**Doc.** `tools/README.md` (index), `docs/integration-circuit-toolkit.md` (nouvelle étape « Carte de gomme de référence » entre 5 et 6 ; ajout à la fiche courte pour un agent).

---
