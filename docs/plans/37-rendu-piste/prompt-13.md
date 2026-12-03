# Prompt 13 — Flou de mouvement

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-post.md](contrat-post.md), [contrat-qualite.md](contrat-qualite.md), [contrat-capture-piste.md](contrat-capture-piste.md).

- Objectif : `Gameplay/Post/MotionBlurEffect.cs` et `MotionBlur.glsl`, troisième effet de `PostChain`, tirés des vecteurs de mouvement de FSR2. Ligne « 13 » de la table.
- Fichiers de départ :
  - `src/RacingGame.Client/Gameplay/Post/PostChain.cs` et `CloudShadowEffect.cs` (prompt 11), comme modèle de compute ;
  - `tools/capture_track_render.gd` (prompt 01).
- Le contrat donne la formule. Points délicats :
  - unité de la couche de vitesse de Godot 4.7 : à lire dans la documentation de `RenderSceneBuffersRD`, et à confirmer en imprimant une valeur pour un mouvement de caméra connu ;
  - si la couche n'est pas accessible avant l'upscaler, se placer au callback qui la fournit et le noter dans le contrat.
- Vue de capture ajoutée, `vitesse`. Caméra libre avancée de 55 m/s × Δt à chaque image le long de la route, à partir de la station de `depart`, offset 0, hauteur 1,1. Capture à la 30ᵉ image, en mouvement ; en Bas, image nette.
- Scénarios d'itération : aucun. Fin de prompt : validation de `AGENTS.md`.
- Planche (`capture`) : `-Tag 13-flou -Compare 12-gi-brouillard`, puis `-Tag 13-flou-ultra -Quality Ultra -Compare 12-gi-brouillard-ultra`.
  - Vue `vitesse` : bas-côtés étirés, centre net.
  - Vues fixes : aucun changement.
- Critère de sortie : surcoût ≤ 0,4 ms en Haut ; aucun flou sur une image fixe ; carrosserie et habitacle nets (vérification en vue cockpit si `capture_track_render.gd` peut la prendre ; sinon, essai en jeu à reporter).
- Acquis à proposer : callback et unité de vitesse retenus ; surcoût mesuré.
