# Prompt 12 — Unreal : import des visuels mobiles

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-liaison.md](contrat-liaison.md).

- Objectif : à l'import d'un circuit doté d'un manifeste, chaque nœud GLB lié en `replace` est exclu du décor statique et importé à part (`SM_TS_<stage>_<node>`) ; les placements `replace` de `trackside.json` / `dressing.json` sont marqués pour masquage à l'exécution.
- Déjà fait hors plan (voir « Déjà codé » du contrat) : clés `fichier#rang` des placements dans `ARacingTrackside` (`AddAsset` à 4 paramètres, `DetachSource`) ; description `sourceFile`/`sourceIndex`. Reste : nœuds GLB `replace` (plot `cone_022.001` de Sebring, autres circuits), `SM_TS_*`.
- Fichiers de départ : `tools/unreal/import_content.py` (import du GLB de spéciale), `tools/unreal/rg_trackside_import.py` (placements, `ARacingTrackside::AddAsset` côté C++ : `Source/RacingGame/RacingTrackside.cpp:~30`), `tools/unreal/prepare.ps1`, `content/stages/<id>/trackside_physics.json` (clés `visuals`).
- Lire les clés depuis le manifeste du circuit (même grammaire que le contrat) ; aucun identifiant de circuit ou d'objet en dur.
- Préférer une table de données produite à l'import (id d'objet → maillage ou indices de placements), lue au démarrage par le client ; si le moteur l'impose autrement, le noter dans l'Acquis.
- Ne pas lancer d'import forcé sans raison constatée (`AGENTS.md`) ; ici l'import des 4 circuits est la raison : `prepare.ps1` une fois après la modification.
- Scénarios d'itération : aucun headless ; fin de prompt : validation `-Client unreal`.
- Critère de sortie : import des 4 circuits sans erreur ; Acquis : noms des actifs produits, format de la table, nombre de maillages par circuit.
