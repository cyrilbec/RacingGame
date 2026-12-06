# Contrat — attributs de vent des modèles d'arbres

- Seconde couche UV nommée `wind`, exportée en `TEXCOORD_1` dans chaque LOD des essences `hd_tree` et `hd_palm`.
- Dans le GLB : `u` = poids de branche `bw` (0 à 1) ; `v` = phase de branche `p` (0 à 1). L'export glTF inverse le `v` de Blender : écrire `1 - p` côté Blender.
- `bw` : 0 sur le tronc et à l'insertion d'une charpentière, croît linéairement avec l'abscisse le long de la branche jusqu'à 1 à son extrémité. Une carte de feuilles ou un amas de mousse prend le `bw` du point de bois qui le porte (une valeur par carte). Palme : 0 à la base, 1 à la pointe.
- `p` : une valeur par charpentière (ou par palme), tirée de la graine de l'essence ; branches filles et cartes héritent. Aucune autre sortie du générateur ne change (positions, normales, `UVMap`, `ao`, triangles).
- `scrub` et `saw_palmetto` (ancien générateur) : pas de couche ; le shader retombe sur `UV2` = (0 ; 0).
- Un modèle ancien sans `UV2` reste lisible.
