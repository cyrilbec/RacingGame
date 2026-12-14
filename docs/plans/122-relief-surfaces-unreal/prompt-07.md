# Prompt 07 — Godot : relief des sols meubles depuis la valeur publiée

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-coeur.md](contrat-coeur.md).

- Objectif : le relief POM des sols meubles de Godot lit `SurfaceReliefGravelMeters` (gravier) et `SurfaceReliefDirtMeters` (sable) au lieu de 0,03 m codé en dur. Décision de l'utilisateur : le gravier passe de 30 à 15 mm.
- Fichiers de départ : `src/clients/RacingGame.Client.Godot/Track/SoilGround.gdshader` (uniform `relief`), `src/clients/RacingGame.Client.Godot/Track/StageMaterials.cs` (création des matériaux de sol meuble, distinction sable/gravier). Le sous-agent ne cherche rien d'autre.
- Code : `StageMaterials` pose `relief` selon la classe du sol ; défaut du shader à 0 (aucun littéral repris d'Unreal ni du contrat).
- Hors périmètre : `GrassGround.gdshader`, `KerbDetail.gdshaderinc`, dents des vibreurs sous Godot.
- Contrôles : `RG_ONLY=frontière : formules en double|frontière : client Godot sans fichier de contenu` ; capture Godot d'une vue de bac à gravier de Sebring, avant et après (outil qui lit `tools/godot/capture_track_views.json`).
- Critère de sortie : scénarios verts ; relief du gravier visible et plus fin sur la capture après ; aucune erreur de shader dans le journal Godot.
- Acquis à proposer : méthode de `StageMaterials` modifiée, chemins des captures avant et après.
