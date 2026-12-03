# Prompt 21 — Ombres lointaines

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-ombres-lointaines.md](contrat-ombres-lointaines.md), [contrat-post.md](contrat-post.md), [contrat-qualite.md](contrat-qualite.md).

- Objectif : au-delà de la distance des cascades (325 m en Haut, 500 m en Ultra), le relief, les arbres et les tribunes projettent encore leur ombre. Le lointain cesse d'être plat. Ligne « 21 » de la table.
- Fichiers de départ :
  - `src/RacingGame.Client/Gameplay/Post/CloudShadowEffect.cs` et son `.glsl` (prompt 11) : reconstruction de position, push constants ;
  - `src/RacingGame.Client/Gameplay/Post/PostChain.cs` (prompt 11) ;
  - `src/RacingGame.Client/Assembly/RenderQualitySettings.cs` : distance des ombres et `FarShadowSteps` ;
  - `src/RacingGame.Client/Track/StageMaterials.cs` : `Apply` (~48), modèle de lecture d'un fichier du package.
- À écrire :
  - `Track/FarHeightField.cs` (contrat) ;
  - terme d'ombre lointaine dans le shader de `CloudShadowEffect`. Effet actif si `RenderFeature.CloudShadows` **ou** `FarShadows` : sans nuages, seul le terme lointain s'applique ;
  - uniformes ajoutés (origine, `cell`, `baseY`, W, H, `D`, N, `k`), sans dépasser 128 octets de push constants. Au-delà, passer par un tampon uniforme créé une fois.
- Vérifier sur une planche que `DirectionalShadowFadeStart` vaut bien 0,8 dans la scène. Sinon, prendre sa valeur dans `w`.
- `-Debug lointain` (par `SetRenderDebugForVerification`) : affiche `occ × w` en niveaux de gris, pour la planche de diagnostic.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) :
  - `-Tag 21-ombres-lointaines -Compare 19-feuillage` ;
  - puis `-Tag 21-ombres-lointaines-ultra -Quality Ultra -Compare 19-feuillage-ultra` ;
  - puis `-Tag 21-lointain-debug -Debug lointain`.
  - Vues `ligne`, `aerien` et `depart`, au sec : ombres du relief et des arbres au loin, sans bande visible au raccord, et sans ombre sur le ciel ni sur la route dégagée.
- Critère de sortie : surcoût ≤ 0,4 ms et `gpu_ms` en Haut ≤ 7,0 ; sinon la ligne passe en Ultra seul.
- Acquis à proposer : `k` retenu ; surcoût mesuré ; préréglages actifs.
