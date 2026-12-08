# Contrat — rendu (Godot et Unreal)

Repère de l'oiseau (GLB) : x droite, y haut, avant = −z. Paramètres de forme : `BirdSpeciesInfo` de la description de scène (aucun client ne lit `rig.json`). Données par instance : `BirdInstanceView` (`FlapPhase01`, `FlapAmplitude01`, `Head01`, `Mesh`, `Lod`).

## Constantes (`PresentationConstants`, lues par les deux clients)

`BirdWingFlapDeg` = 60, `BirdWingTipFlapDeg` = 25, `BirdWingTipLagRad` = 0,9, `BirdNeckBlendMeters` = 0,03, `BirdNeckMarginMeters` = 0,02, `BirdShadowMesh` = 0, `BirdShadowLod` = 0. Les formules ci-dessous les nomment ; aucun client ne recopie leur valeur.

## Ailes (maillages `fly`)

sh = demi-largeur d'épaule, yS = hauteur d'épaule, hs = demi-envergure. Pour |x| > sh : d = |x| − sh, a = BirdWingFlapDeg·amp·sin(2π·phase).
x' = signe(x)·(sh + d·cos a) ; y' = y + d·sin a.
Bout d'aile : m = (hs − sh)/2 ; si d > m : a2 = a + BirdWingTipFlapDeg·amp·sin(2π·phase − BirdWingTipLagRad) ; x' = signe(x)·(sh + m·cos a + (d−m)·cos a2) ; y' = y + m·sin a + (d−m)·sin a2.

## Tête (maillages `ground`)

f = −z. w = smoothstep(0 ; BirdNeckBlendMeters ; f − neckForward) si y > neckHeight − BirdNeckMarginMeters, sinon 0. Rotation de (f, y) autour de (neckForward, neckHeight), bec vers le bas, angle headPitchDown·Head01·w.

## Affichage

- Choix par l'hôte (`BirdPublisher`) : `Lod` 0 à moins de 40 m de la caméra, 1 jusqu'à 250 m (`soar` : 1 jusqu'à 1 500 m), au-delà non publié. Constantes de l'hôte, pas du contrat.
- Client : instances groupées par (espèce, `Mesh`, `Lod`) ; ombre seulement pour le groupe `Mesh` = `BirdShadowMesh` et `Lod` = `BirdShadowLod` ; capacité 256 ; nombre visible ajusté, aucune création de nœud par image.
- Position et orientation viennent de `BirdInstanceView`, échelle uniforme `Scale` ; aucune règle de comportement ni de distance côté client.
- `StageSceneInfo.Birds.Species` vide : rien n'est créé. Modèle absent : un avertissement, espèce ignorée.
