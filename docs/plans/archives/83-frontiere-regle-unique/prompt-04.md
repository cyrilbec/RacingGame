# Prompt 04 — Godot sous le contrôle « aucun fichier de contenu »

Modèle : Haiku, thinking medium

- Objectif : le client Godot est soumis à la même interdiction que le client Unreal : aucun nom de fichier de contenu, aucun lecteur de JSON hors liste admise.
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereUnrealScenarios.cs` (`ForbiddenFiles` l.25 à rendre `internal` et partagée, `JsonReaders` l.31, `VerifyNoRule` l.61 comme modèle) ; `Program.cs` l.396 (enregistrement du contrôle Unreal, ajouter le nouveau juste après) ; `FrontiereScenarios.cs` l.124-129 (parcours des `.cs` de Godot hors `obj`, `bin`, `.godot`).
- À faire : nouveau fichier `src/RacingGame.Physics.Headless/FrontiereGodotScenarios.cs`, contrôle « frontière : client Godot sans fichier de contenu (aucun nom de content/ hors liste admise, JSON lu par les seuls fichiers admis) ». Parcourt `src/clients/RacingGame.Client.Godot/**/*.cs` hors `obj`, `bin`, `.godot` et hors jonctions `vehicles`, `stages`, `surfaces`, `vegetation`, `trackside` ; ignore les lignes dont le début (sans espaces) est `//`. Une ligne contenant un nom de `ForbiddenFiles` échoue sauf fichier admis ; `JsonDocument` ou `JsonSerializer` hors fichier admis échoue.
- Listes admises (dictionnaire fichier → raison, toute entrée absente du disque = échec « liste périmée ») : noms de fichiers : `RacingGameRoot.cs` (« chemin res:// du paquet du véhicule, jamais lu comme JSON ») ; JSON : `Track/StageMaterials.cs` (« EntryJson fourni par l'hôte »). Ne rien admettre d'autre : un autre écart trouvé = `Bloqué (échec : <fichier:ligne>)`.
- Auto-test : une ligne fictive `"route.json"` hors liste est rejetée (comme l'auto-test de `FrontiereScenarios.cs` l.120).
- Itération : `RG_ONLY=client Godot sans fichier|client Unreal sans règle|architecture`. Fin : headless complet.
- Critère de sortie : contrôle vert sur l'arbre actuel, rouge sur l'auto-test.
