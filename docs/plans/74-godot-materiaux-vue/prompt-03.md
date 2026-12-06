# Prompt 03 — Publier les rôles par matériau (lot 03)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-description.md](contrat-description.md), [contrat-inventaire.md](contrat-inventaire.md) (lot 03).

- Objectif : `StageRoles.Read` remplit les rôles du lot 03 (par défaut `Opaque`, `Road`, `FullDetail`, `SoilLook`, `Matte`, `Water` ; la liste réelle est la colonne Lot de l'inventaire), `StageSceneDescription.Describe` les place dans `Roles`, l'hôte les copie, le JSON les écrit. Le reste de `Roles` et `Values` reste vide.
- Fichiers de départ : `src/RacingGame.Frontend/Scene/MaterialClasses.cs` (`Read` ~25, `ReadGrassNames` ~39 : motif de lecture d'une clé de `materials_look.json` et de test des noms), `StageSceneDescription.cs` (`Describe` ~40-60), `Host/SessionInfoBuilder.cs` (`StageScene` ~57-85), `Host/SceneInfo.cs` (`StageSceneInfo` ~40-55), `Host.Native/SceneDescriptionJson.cs` (`StageSceneJson` ~10, `Stage` ~50-65). Sites Godot à transcrire fidèlement (expression, options, clé absente = liste vide) : colonne « Site Godot » de l'inventaire.
- Ne pas modifier les scénarios du prompt 02 ni leurs listes ; ne pas toucher au client Godot ni aux scripts Unreal (prompts 07 et 09). Aucune version d'API.
- Scénarios d'itération : `RG_ONLY=rôles de la description|rôles et valeurs de la description|équivalence scène|description de scène|architecture` ; les listes du lot ne figurent plus dans l'échec de B et de D ; build de `RacingGame.Physics.Headless`.
- Critère de sortie : listes du lot égales aux listes en dur sur les cinq circuits (écart zéro, y compris Imola, Sebring et Road Atlanta) ; scénarios existants verts ; un écart de nom est un `Bloqué (échec : circuit, liste)`, jamais une liste en dur modifiée.
