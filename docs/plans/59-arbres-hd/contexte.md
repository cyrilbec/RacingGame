# Chantier « arbres HD » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche

- Symptôme : les essences hors chêne de Virginie sortent du générateur générique (`common.py`, `palm.py`) et jurent à côté du nouveau `live_oak`.
- Réussi si : les 5 essences suivent le procédé HD, dans leurs budgets, avec `verify_vegetation.gd` réussi sur les 4 circuits, et chaque arbre jugé bon en jeu par l'utilisateur.
- Priorité : aspect, puis coût de rendu (pas plus lourd qu'avant), puis durée.
- Hors périmètre : placements (`vegetation.json`), client Unreal, nouvelle essence, vent, compression des textures, physique.

## Demande (2026-12-05)

« Prépare un plan pour refaire tous les arbres selon le même procéder. Un prompt par arbre, je fournirai les photos à chaque fois. fusionne sur main direct. » Puis, pendant l'intégration du chêne : « ne perd plus de temps, avec les aperçus ».

Lecture retenue : le plan est fusionné dans `main` à sa création, et chaque arbre est livré dans `main` dès son prompt terminé, sans attendre la finalisation. C'est une exception demandée à « jamais sur main » de `docs/plans/README.md`.

## Faits établis (2026-12-05)

- Chêne HD intégré (commit d21a7db) : `hd_tree.py`, `hd_textures.py`, `species/live_oak.py` réduit à des données. LOD0 à 15 000 triangles contre 31 000 ; temps GPU en jeu stable ou en baisse (road_atlanta, vue proche : 16,1 → 12,9 ms ; sebring : 9,6 → 8,5 ms). Jugé bon par l'utilisateur.
- Placements (daytona, long_beach, road_atlanta, sebring) : `laurel_oak` 3151, `live_oak` 1194, `washingtonia` 876, `slender_oak` 499, `sabal` 448. D'où l'ordre des prompts.
- GLB non versionnés, rangés dans `RacingGame-ressources/content/vegetation/` ; `sync-assets.ps1 -Collect` n'est permis que dans le dépôt principal.
- Le client Unreal de `main` ne lit pas la végétation.
- Textures d'arbres importées sans compression (`compress/mode=0`) : le jeu HD coûte quelques dizaines de Mo de mémoire vidéo par essence, d'où les tailles plafonnées au contrat.
- Limites connues du chêne : quelques brindilles anguleuses, cartes vues en rasant, LOD2 plus clairsemé, charpentières basses pouvant couper le terrain en pente, couronne un peu plus étroite que l'ancienne.

## Options

- Retenue : socle partagé (données par essence dans `hd_tree.py` ; `hd_palm.py` pour les palmiers), un prompt par arbre.
- Écartée : copier `hd_tree.py` par essence (corrections à reporter cinq fois).
- Écartée : retoucher seulement les textures du générateur générique (ne donne pas la charpente ni la silhouette des photos).

## Pré-mortem

- Arbre qui ne ressemble pas aux photos : photos obligatoires, morphologie écrite dans le module, 3 itérations sur planche, livraison en jeu arbre par arbre.
- Fréquence d'images en baisse (3151 chênes laurier) : budgets au plus égaux aux anciens maximums, essai en jeu à sebring.
- Triangles sombres en cartes rasantes : `alphaMipScale` 0,04 et `fixedCardNormals` au contrat.
- Arbres mal mis à l'échelle ou couronne dans le couloir : dimensions de référence à ±15 %, `verify_vegetation.gd`.
- Socle qui déforme le chêne : prompt 01 contrôlé à l'identique sur `live_oak`.
- Dépôt principal occupé par un autre chantier à la livraison : le prompt se bloque au lieu de forcer.

## Décisions

- 2026-12-05 : pas de suite headless complète ni de `verify-quick`, même en finalisation (préférence de l'utilisateur) ; contrôles ciblés.
- 2026-12-05 : pas de capture en jeu pour régler l'aspect ; planche Blender seule, l'utilisateur juge en jeu.
- Suite possible, hors plan : compression des textures d'arbres, retrait de l'ancien générateur feuillu de `common.py`, vent.
