# Prompt 11 — Chaîne de post-traitement et ombres de nuages

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-post.md](contrat-post.md), [contrat-nuages.md](contrat-nuages.md) (section « Ombres de nuages »), [contrat-qualite.md](contrat-qualite.md).

- Objectif :
  - `Gameplay/Post/PostChain.cs`, posé sur la caméra de jeu seule ;
  - `Gameplay/Post/CloudShadowEffect.cs` et `CloudShadow.glsl` ;
  - des ombres de nuages qui glissent sur la piste, le décor et les voitures ;
  - ligne « 11 » de la table.
- Fichiers de départ, dans `src/RacingGame.Client/` :
  - `RacingGameRoot.cs` : `_camera` (~254) et caméra active (~302) ;
  - `Gameplay/CloudField.cs` (prompt 10) : `rg_cloud_*` et la texture de couverture ;
  - rétroviseurs : `Vehicle/VehicleView.Cockpit.cs`, à exclure.
- La couverture est lue en GLSL par un `Rid` de la texture de `CloudField` (`RenderingServer.TextureGetRdTexture`). Les paramètres sont poussés à chaque image, sans allocation.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 11-ombres-nuages -Compare 10-ciel`, puis `-Tag 11-ombres-nuages-ultra -Quality Ultra -Compare 10-ciel-ultra`.
  - Vues `aerien` et `ligne` : taches d'ombre larges et douces.
  - Au mouillé : effet presque nul (× (1 − Rain01)).
  - Ajouter au script de capture une seconde image `aerien` 20 s plus tard (`<stage>-<état>-aerien-t20.png`) pour montrer le déplacement.
- Critère de sortie : surcoût de `gpu_ms` ≤ 0,4 ms en Haut ; total ≤ 7,0 ; aucun effet dans les rétroviseurs.
- Acquis à proposer : ordre de la chaîne effectivement en place ; surcoût mesuré.
