# Prompt 05 — Vibreurs : géométrie des dents à l'import et choix au chargement

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-coeur.md](contrat-coeur.md), [contrat-reglages.md](contrat-reglages.md).

- Objectif : les vibreurs des quatre spéciales à `kerbs.json` ont la géométrie des dents que la roue touche ; peinture et UV d'origine conservées.
- Fichiers de départ : voie et fonctions de subdivision de l'acquis S7 (prompt 02) ; `tools/unreal/rg_scene.py` (`_load` et appels ctypes de la DLL, `road_names`), `tools/unreal/import_content.py` (`configure_stage_mesh`, rapport d'import, `to_unreal`), `tools/unreal/rg_ground_scan.py` (`build_twins` : modèle de jumeau et de bloc `stageRender`), `tools/unreal/rg_constants.py`, `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingGroundLook.cpp` (`RacingRender::ChooseGroundMaterial`), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests/RenderGroundTest.cpp`.
- Code :
  - `tools/unreal/rg_kerb_geometry.py` appelé par l'import de la spéciale : pour chaque `<SM>` à triangles vibreur, jumeau `<SM>_Kerb` ; triangles vibreur subdivisés jusqu'à `KerbMeshEdgeMeters` ; hauteur de chaque sommet par `rg_content_kerb_heights` (sommets convertis Unreal → ISO selon le contrat, un appel par maillage) ; relèvement en +Z de h × 100 cm ; sommets partagés avec des triangles non vibreur laissés à 0 ; Nanite comme `configure_stage_mesh` ; bloc `stageRender.kerbs` et ses échecs d'import.
  - Liaison ctypes de l'export dans `rg_scene.py` (même chargement que `describe_stage`).
  - `RacingRender::ApplyKerbGeometry` (jumeau chargé par chemin, journal `RG_KERBS`), appelé là où les jumeaux `_Scan` sont choisis.
- Test Unreal : `RenderGroundTest.cpp`, choix du jumeau `_Kerb` selon `KerbGeometryActive()`.
- Contrôles : `./tools/unreal/import-content.ps1 -Stage <id>` pour sebring, daytona, long_beach, road_atlanta ; `./tools/unreal/build.ps1` ; `./tools/unreal/test.ps1` ; capture `-Views relief -Extra "-rgkerbs=1"` puis `"-rgkerbs=0"` à Sebring, `compare-captures.ps1`.
- Critère de sortie : `aligned01` ≥ 0,6 et `maxHeightMeters` ≤ 0,05 sur les quatre spéciales ; `ecart_luma` ≥ 2 sur `relief-vibreur` ; aucune couture visible sur la planche. Si `aligned01` < 0,6, vérifier la conversion de repère sur un point connu avant tout autre réglage ; persistant = `Bloqué (échec : aligned01 …)`.
- Acquis à proposer : chiffres `stageRender.kerbs` par spéciale, durée d'import ajoutée, chemin de la planche.
