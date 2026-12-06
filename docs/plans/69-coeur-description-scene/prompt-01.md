# Prompt 01 — Types vides et scénarios d'équivalence

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-scene.md](contrat-scene.md).

- Objectif : écrire d'abord les scénarios qui fixent le résultat attendu, sur des types vides. Créer tous les types de `contrat-scene.md` dans `src/RacingGame.Frontend/Scene/` et `src/RacingGame.Host/` avec des corps `throw new NotImplementedException()`, assez pour compiler.
- Scénarios (nouveau fichier `src/RacingGame.Physics.Headless/FrontiereSceneScenarios.cs`, enregistrés dans `Program.cs` près des autres « frontière : équivalence », lignes ~393-411, forme `Run("libellé", Méthode)`) :
  - « frontière : équivalence scène de piste : matériaux et aspect » : pour `imola_2024`, `sebring` et `daytona`, `Classify` de 5 noms de matériaux réels pris dans `materials.json` et `materials_look.json` de `content/stages/<id>`, valeurs de `StageLookSettings`, nombre et premier élément de `Underpasses`, nombre de rubans.
  - « frontière : équivalence scène de piste : placement » : `ScatterHash.Hash` et `HashChunk` sur 6 entrées fixes, `GrassLayout.Default`, nombre de plantes de Sebring, première plante (espèce, variante, position à 1 mm près), nombre d'éléments de bord de piste.
  - « frontière : équivalence scène de véhicule » : pour chaque voiture de `content/vehicles`, `DriverEyeMeters` et `SteeringPivotMeters` à 1 mm près, noms des 4 nœuds de roue.
- Valeurs attendues : les calculer en lisant le code Godot cité dans le contrat (et `RacingTscn.cpp` pour le `.tscn`), les écrire en dur avec leur origine en commentaire. Jamais calculées par le code testé.
- Les trois scénarios doivent compiler et échouer (`NotImplementedException`).
- Scénarios d'itération : `RG_ONLY=équivalence scène` (échec attendu) et `RG_ONLY=architecture|frontière : surface` (réussite).
- Critère de sortie : build vert, trois scénarios en échec pour la seule raison `NotImplementedException`, « architecture » et « surface de l'hôte » verts.
