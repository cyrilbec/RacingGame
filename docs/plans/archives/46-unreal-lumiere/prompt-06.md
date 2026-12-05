# Prompt 06 — Script de planches, statistiques et comparaison

Modèle : Haiku, thinking medium (script PowerShell suivant un contrat et un modèle existant).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-capture.md](contrat-capture.md).

- Objectif : écrire `tools/unreal/capture-track-render.ps1` (section « Script » du contrat de capture) et produire la première planche.
- Fichiers de départ :
  - `tools/godot/capture-track-render.ps1` : modèle pour les paramètres et l'assemblage côte à côte (l.~56-94).
  - `tools/godot/capture_track_views.json` : vues par circuit, à recopier dans la tâche.
  - `tools/unreal/import-content.ps1` : modèle pour trouver le moteur (`find-unreal.ps1`) et le `.uproject`.
- Le script ne lance jamais Godot. `-Compare` lit un dossier de planches Godot déjà produites.
- `-State tous` enchaîne `sec`, `couvert`, `pluie`, un lancement d'Unreal par état, l'un après l'autre.
- Planche à produire : `./tools/unreal/capture-track-render.ps1 -Tag p06 -Stage imola_2024 -State sec -Quality Haut`.
- Scénarios d'itération : aucun.
- Critère de sortie : critères d'une planche (contrat-outils.md) pour `p06` ; pour chaque vue, `noir` ≤ 0,5 dans `stats.txt` (l'image n'est pas noire).
- Si un critère échoue à cause du C++ (prompts 03 à 05) et non du script : `Bloqué (échec : <ligne du journal>)`, sans corriger le C++.
- Acquis à proposer : chemin de la planche, lignes de `gpu.txt` et de `stats.txt` pour `depart`, `aerien` et `ligne`, durée du script.
