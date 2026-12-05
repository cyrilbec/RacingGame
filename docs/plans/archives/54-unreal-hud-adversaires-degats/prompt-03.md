# Prompt 03 — Import des cibles de dégâts

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-hud-adversaires-degats.md](contrat-hud-adversaires-degats.md) (« Dégâts », import).

- Objectif et périmètre : expérience décisive : import en maillage squelettique des nœuds à cibles `dmg_<zone>`, `kind` dans `nodes.json`, chargement par `ARacingCarPawn` des deux sortes de nœuds. Échec d'Interchange sur les cibles : essayer l'import du glTF entier en squelettique limité à ces nœuds ; sinon `Bloqué (cibles de morphing non importées : …)`.
- Fichiers de départ : `tools/unreal/import_content.py` (pipelines l.28-45, import de la voiture), `RacingCarPawn.cpp` (`LoadNodes` l.51-93), `src/clients/RacingGame.Client.Godot/Vehicle/VehicleDamageVisualizer.cs` (référence des noms).
- Scénarios d'itération : `import-content.ps1`, `build.ps1`, `test.ps1` (test d'alignement compris), `capture-track-render.ps1 -Tag p03 -Views car -State sec`.
- Critère de sortie : journal `RG_IMPORT degats` avec les cibles de la Porsche ; test d'alignement vert ; voiture identique à `p02` du plan 50 sur `avant34` (contrôle à l'œil).
