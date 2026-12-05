# Prompt 04 — Relevé des vibreurs du lot

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-profil.md](contrat-profil.md), [contrat-glb.md](contrat-glb.md).

- Objectif : `tools/content/trackside/build_kerbs.py --stage content/stages/sebring --lot <lot.json>` écrit `kerbs.json` ; créer le fichier de lot.
- Bandes : triangles du matériau `SEBRING_KERBS_1` dont la station du centre est dans le lot et dont le centre UV a `v mod 1` dans [0,12 ; 0,26] (dents peintes). Composantes connexes (sommets à 1 cm) ; par composante, tranches de 0,5 m de station : milieu et demi-étendue latérale donnent l'axe et `halfWidthMeters` (médiane). Composante de moins de 1,5 m : ignorée. `phaseMeters` 0.
- Lecture du GLB : `tools/content/glb_geometry.py` (`GlbGeometry` ; ajouter `VEC2` à `accessor`). Projection : `tools/content/road_uv/road_projection.py` ; repères : `--road-frames` (voir README de `road_uv`). Lancer Python avec `-I`.
- Mesures imprimées : nombre de bandes, longueur, surface couverte (référence : environ 82 à 85 m² à dents entre 980 et 1220, mesure du relevé), distribution de l'écart vertical entre GLB et `terrain.bin` sous les axes (médiane, p95).
- Test : `tools/content/trackside/test_build_kerbs.py` sur un maillage synthétique (bande droite et courbe).
- Scénario « dents : sebring » dans `KerbTeethScenarios.cs` : le paquet `content/stages/sebring` chargé donne un champ ; en chaque point milieu de bande, `ImportedTrack` répond avec un contact et le champ avec une couverture ≥ 0,9.
- Scénarios d'itération : `RG_ONLY=dents :|sebring`.
- Critère de sortie : `kerbs.json` commité, scénarios verts, mesures dans « Acquis ». Écart GLB / contact p95 > 15 mm ou surface hors [30 ; 85] m² : `Bloqué` avec les chiffres.
