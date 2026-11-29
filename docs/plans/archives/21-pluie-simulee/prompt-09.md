# Prompt 09 — Tests du film et du balai

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-api.md](contrat-api.md), [contrat-film.md](contrat-film.md), [contrat-balai.md](contrat-balai.md).

- Objectif : écrire les scénarios `pare-brise simulé : film et sillages` et `pare-brise simulé : balai` avec les valeurs des contrats, et les membres qu'ils appellent (`BeadBins`, `ThicknessAt`, `AddVolume` s'ils manquent, corps vides ou nuls). Ils échouent tant que le code manque : c'est voulu.
- Fichiers de départ : `src/RacingGame.Physics.Headless/WindscreenDropScenarios.cs` (ajouter deux `Run`, sans toucher aux six existants ni à leurs seuils) ; `Program.cs` (enregistrement après les six) ; `src/RacingGame.Physics/Presentation/WindscreenDrops.cs`, `WindscreenFilm.cs`.
- Chaque cas de référence devient une assertion avec la valeur et la tolérance écrites ; angle de balai triangulaire calculé à la fin de chaque appel ; polaire d'une goutte : `r = |p − P|`, `φ = atan2(cross(d0, p − P), dot(d0, p − P))`.
- Ne pas modifier `WindscreenScenarios.cs` ni ses seuils.
- Scénarios d'itération : `RG_ONLY=pare-brise simulé` ; fin de prompt : headless complet.
- Critère de sortie : compilation sans avertissement ; les six scénarios du prompt 02 toujours verts ; `film et sillages` et `balai` en échec (attendu), aucun autre échec.
