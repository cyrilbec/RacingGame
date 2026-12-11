# Prompt 07 — Banc 2 000 Hz par circuit avec barrières

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-banc.md](contrat-banc.md).

- Objectif et périmètre : ajouter au banc la mesure du coût de `AdvanceTireBarriers` (contrat), puis mesurer les 4 circuits. Pas d'optimisation ici.
- Fichiers de départ : `src/RacingGame.Physics.Headless/Bench/RealtimeBench.cs` (~78, et la mesure du monde mobile ajoutée par le plan 113), `src/RacingGame.Physics.Headless/HeadlessOptions.cs` (~85, `--stage`), `src/RacingGame.Session/PhysicsSession.cs` (~362, appel de `AdvanceTireBarriers`).
- Commande : `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles --bench --stage <id>`, une fois par circuit, machine au repos ; un `AVERT` se reconfirme une fois au repos.
- Scénarios d'itération : aucun (banc seul) ; `RG_ONLY=TireBarrier` si le chronomètre touche `PhysicsSession`.
- Critère de sortie : Acquis : par circuit, nombre de barrières, µs par pas (arrêt / longeant), `AVERT` ou non, et verdict de la règle d'élagage (« requis » ou « inutile : <max µs> »).
