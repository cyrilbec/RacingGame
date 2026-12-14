# Prompt 02 — Sondes : déplacement Nanite (S5) et subdivision des vibreurs (S7)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif : trancher deux inconnues par l'expérience, sans code de production. Scripts de sonde dans un dossier temporaire hors dépôt ; seul `RacingGame.uproject` peut être commité (plugin, si S7 positive par Geometry Script).
- Fichiers de départ : `tools/unreal/rg_ground_materials.py` (`build_all`, maître `M_RgGroundSimple`), `tools/unreal/rg_polyhaven_import.py` (cartes `Displacement` en `TC_DISPLACEMENTMAP`), `tools/unreal/import_content.py` (`configure_stage_mesh`), `tools/unreal/rg_scene.py` (`describe_stage`, `road_names`), `src/clients/RacingGame.Client.Unreal/RacingGame.uproject`.
- S5 (plan 86 : négative, cause non établie, piste « Material Attributes » ou capture sans tessellation) : matériau Substrate natif (entrée `Displacement` reliée directement, sans Material Attributes), hauteur = carte Poly Haven du gravier, `displacement_scaling` amplitude 1,5 cm centre 0,5 ; un maillage de gravier de Sebring avec déplacement Nanite activé dans ses réglages Nanite ; cvars de tessellation Nanite nécessaires (projet et exécution). Capture de la vue `relief-gravier` avec et sans ; positive si `compare-captures.ps1` donne `ecart_luma` ≥ 2 et que la silhouette du sol change. Négative : trouver le chemin exact de la fonction moteur de parallax occlusion et vérifier qu'elle compile dans une copie de `M_RgGroundSimple`.
- S7 : sur un maillage de Sebring qui porte un matériau vibreur, copier le maillage, subdiviser les seuls triangles vibreur jusqu'à une arête ≤ 3,75 cm, relever leurs sommets d'un sinus test de 8 mm, écrire un nouveau maillage statique Nanite. D'abord par Geometry Script (activer le plugin `GeometryScripting`), sinon par `MeshDescription` (`StaticMeshDescription`). Mesurer : triangles vibreur avant et après, durée, coutures avec les triangles voisins (sommets partagés restés à 0).
- Scénarios d'itération : aucun.
- Critère de sortie : pour chaque sonde, issue positive ou négative et preuve (captures, chiffres).
- Acquis à proposer (noms exacts, réutilisés par 05 et 06) : S5 positive/négative ; si positive, propriétés de matériau, réglages Nanite du maillage et cvars ; si négative, chemin de la fonction POM et ses entrées. S7 : voie retenue (Geometry Script ou MeshDescription), fonctions Python exactes, triangles et durée pour Sebring.
