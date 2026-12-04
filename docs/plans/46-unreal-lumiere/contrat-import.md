# Contrat — import du décor

Lu par le prompt 02. Fichier : `tools/unreal/import_content.py`.

## Carte

- `build_map` ne crée plus aucun acteur de lumière, de ciel ni de brouillard : la boucle sur `DirectionalLight`, `SkyAtmosphere`, `SkyLight`, `ExponentialHeightFog` (l.~122-125) est supprimée. L'éclairage vient du C++ (`ARacingEnvironment`, prompt 04).
- La carte ne contient que les `StaticMeshActor` du décor, à l'origine, lacet +90, comme aujourd'hui.

## Maillages du décor (pas ceux de la voiture)

Pour chaque `StaticMesh` du circuit, avant sa sauvegarde :

| Réglage | Valeur | Condition |
|---|---|---|
| Nanite activé | oui | tous les matériaux du maillage ont le mode de fusion `OPAQUE` (`MaterialInterface.get_blend_mode()`) |
| Repli Nanite | sans réduction (100 % des triangles, erreur relative 0) | Nanite activé |
| Cartes Lumen par maillage (`max_lumen_mesh_cards` des réglages de construction du LOD 0) | 32 | toujours |
| Champ de distance | généré (réglage du projet, prompt 03) | — |

- Les noms exacts des propriétés se lisent par `dir()` sur l'objet (`nanite_settings`, réglages de construction du LOD 0). Propriété introuvable : `Bloqué`, jamais d'échec silencieux.
- Un maillage dont un matériau est masqué ou translucide reste sans Nanite.

## Journal et rapport

- Ligne `RG_IMPORT rendu <stage> : maillages=<n> nanite=<n> sans_nanite=<n>`.
- `Content/Imported/import-report.json` : objet `stageRender` avec `meshes`, `nanite`, `nonNanite`.

## Critères

- `stageCheck.worstGapCm` ≤ 1 et `vehicleCheck.meshWorstGapCm` ≤ 1 dans `import-report.json`.
- `nanite` ≥ 1.
- `./tools/unreal/test.ps1` rend 0.
