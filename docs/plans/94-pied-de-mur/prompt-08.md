# Prompt 08 — Semer et afficher les objets

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-objets.md](contrat-objets.md), [contrat-format.md](contrat-format.md), [contrat-geometrie.md](contrat-geometrie.md).

- Objectif et périmètre : clé `instances` dans `build_wall_foot.py` avec son test, régénération de Sebring et Long Beach, portée et masquage des `wf_*` dans les deux clients.
- Fichiers de départ : `tools/content/trackside/build_wall_foot.py`, `test_build_wall_foot.py`, `dressing/{sebring,long_beach}_wallfoot.json` ; Godot `Track/TracksideField.cs` (`Build`, plages de visibilité ~108) ; Unreal `RacingTrackside.cpp` (`AddAsset` ~27, `Tick`), `tools/unreal/rg_trackside_import.py` (`place` ~50).
- `src/RacingGame.Physics.Headless/FrontiereSceneScenarios.cs` : seuls les comptes d'objets attendus changent s'ils incluent désormais les `wf_*` (les exclure du compte).
- Scénarios d'itération : `RG_ONLY="équivalence scène de piste"` ; tests Python ; build des deux clients.
- Critère de sortie : au plus 8 000 instances par circuit, compte dans les journaux `TRACKSIDE` et `RG_IMPORT trackside`.
