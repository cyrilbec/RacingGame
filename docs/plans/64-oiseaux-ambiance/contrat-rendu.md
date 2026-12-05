# Contrat — rendu (Godot et Unreal)

Repère de l'oiseau (GLB) : x droite, y haut, avant = −z. Paramètres : `rig.json`. Données par instance : (`FlapPhase01`, `FlapAmplitude01`, `Head01`).

## Ailes (maillages `fly`)

sh = demi-largeur d'épaule, yS = hauteur d'épaule, hs = demi-envergure. Pour |x| > sh : d = |x| − sh, a = 60°·amp·sin(2π·phase).
x' = signe(x)·(sh + d·cos a) ; y' = y + d·sin a.
Bout d'aile : m = (hs − sh)/2 ; si d > m : a2 = a + 25°·amp·sin(2π·phase − 0,9) ; x' = signe(x)·(sh + m·cos a + (d−m)·cos a2) ; y' = y + m·sin a + (d−m)·sin a2.

## Tête (maillages `ground`)

f = −z. w = smoothstep(0 ; 0,03 ; f − neckForward) si y > neckHeight − 0,02, sinon 0. Rotation de (f, y) autour de (neckForward, neckHeight), bec vers le bas, angle headPitchDown·Head01·w.

## Affichage

- `lod0` à moins de 40 m de la caméra, `lod1` jusqu'à 250 m (`soar` : `lod1` jusqu'à 1 500 m). Ombres : `ground_lod0` seulement.
- Instances groupées par (espèce, posé/vol, lod) ; capacité 256 ; nombre visible ajusté, aucune création de nœud par image.
- Position et orientation viennent de `BirdInstanceView`, échelle uniforme `Scale` ; aucune règle de comportement côté client.
- `BirdSpecies` vide : rien n'est créé. Modèle absent : un avertissement, espèce ignorée.
