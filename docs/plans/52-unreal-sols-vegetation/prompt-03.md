# Prompt 03 — Arbres de Sebring

Modèle : Sonnet, thinking medium.

Contrats à lire : [contrat-sols.md](contrat-sols.md) (« Arbres », feuillage dans « Maîtres de sol »).

- Objectif et périmètre : `M_RgFoliage`, import des modèles d'arbres en Nanite, placement par instances depuis `vegetation.json`. — essai en jeu
- Fichiers de départ : `content/stages/sebring/vegetation.json`, `content/stages/README.md` (format), `src/clients/RacingGame.Client.Godot/Track/VegetationField.cs` (référence du placement), `tools/content/blender/vegetation/build.py` (sorties), `tools/unreal/import_content.py`.
- Scénarios d'itération : `import-content.ps1 -Stage sebring`, `capture-track-render.ps1 -Tag p03 -Stage sebring -State sec`.
- Critère de sortie : `RG_IMPORT vegetation arbres=3099` ; contrôle à l'œil sur `aerien` et `feuillage` : arbres debout, au sol, orientés comme sur la planche Godot correspondante (`captures/rendu-piste/` si présente) ; `gpu_ms` dans les Acquis.
