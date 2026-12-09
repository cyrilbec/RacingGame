# Prompt 08 — Finalisation

Modèle : Haiku, thinking low

- Documentation : `content/vehicles/README.md` (bloc `thermal`, sens de `nominalPressureBar` avec le bloc), `src/RacingGame.Physics.Headless/README.md` (nouveaux scénarios « thermique pneu »), aide de l'option dans le catalogue si elle manque.
- Validation de dernier prompt (`AGENTS.md`) : suite headless complète, puis `./tools/verify-quick.ps1` complet depuis la racine. Banc obligatoire (coût du pas modifié) : même commande avec `--bench` ; un `AVERT` de cadence se signale.
- Correction d'un échec de code délicat : sous-agent `sonnet` demandé explicitement.
- Archivage selon `docs/plans/README.md` (fin de plan).
- Essais en jeu à lister à l'utilisateur : 992 GT3 R sur Imola, départ à froid, 4 tours (grip réduit au tour 1, températures de surface 75-95 °C ensuite) ; même essai avec couvertures à 80 °C (grip plein dès le départ) ; pression affichée proche de 1,95 bar à chaud.
