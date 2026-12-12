# Cadrage : évolution du contrat, schémas de contenu, constantes uniques

**Statut** : décidé (B2 : complet)
**Date** : 2026-12-12

Fiche B d'un ensemble de trois. Dépend de la fiche A (`cadrage-hote-modulaire.md`) pour la liste des blocs de `FrameView` et leurs écrivains ; à lancer après elle.

## Symptôme

Prévention. Le contrat évolue sans règle écrite ni trace de surface (`FrameView` version 23, API C 25, `src/RacingGame.Host/README.md` affiche encore 15) ; le contenu n'a que deux schémas et la plupart des JSON n'ont pas de version ; des constantes de dimensionnement sont recopiées sans contrôle (`MaxOpponents`). Chaque nouvelle fonctionnalité ajoute un champ de contrat, un fichier de contenu ou une constante : sans garde-fou, l'écart se découvre en jeu.

## Réussi si

- Scénario / mesure :
  - Build : tout changement de la surface publique de `Host.Contract` apparaît dans `PublicAPI.Unshipped.txt` (sinon erreur) ; retrait d'un membre seulement après une dépréciation qui nomme le plan qui le retire.
  - Politique écrite (une section de `docs/ARCHITECTURE.md`) : changements additifs, `struct_size`, quand incrémenter `FrameView.CurrentVersion` et `RG_API_VERSION` ; README de l'hôte corrigé et lié à la constante, pas à une valeur recopiée.
  - Contenu : chaque type de JSON de `content/` a un champ `version`, un schéma et passe un validateur générique ; un fichier invalide ou d'une version inconnue fait échouer la validation (scénario ou `verify-quick`).
  - Constantes : `MaxOpponents` défini une fois ; scénario « constantes : source unique » compare toute constante en miroir (C#, `rg_host.h`, `tools/unreal/rg_constants.py`, `tools/reference_client/rg_binding.py`) à sa source.
- Essai en jeu : aucun (pas de changement de comportement) ; lancement d'une partie pour confirmer que tout le contenu se charge.

## Priorité et hors périmètre

Priorité : refonte d'abord (constante unique, version partout) puis verrous. Hors périmètre : client Unreal (aucune modification C++ ni de l'import ; `rg_constants.py` est vérifié, pas régénéré), solveur, launcher, nouveaux champs de contrat.

## Contraintes dures

Contenu existant lu à l'identique (empreinte et scénarios inchangés). Pas de rupture de l'API C (Unreal hors périmètre ne doit pas avoir à recompiler pour suivre). Validateurs dans `tools/content/` sans dépendance nouvelle hors `jsonschema` déjà utilisé.

## État existant

- Versions : `FrameView.CurrentVersion` (23, `Host.Contract/FrameView.cs`) ; `RG_API_VERSION` (25, `Host.Native/include/rg_host.h`, `struct_size` obligatoire) ; `SceneDescriptionJson.Version` (1) ; `ReplayFile.CurrentFormatVersion` (4) ; `SessionRequest.CurrentVersion` ; `LinkProtocol.Version`. Règles éparses : README de l'hôte (ajouts en fin de structure, clés JSON ajoutées), `rg_host.h`. Aucun `Obsolete`, aucun `PublicApiAnalyzers` ni `PublicAPI*.txt`.
- Contenu : version présente dans `impacts.json`, `grading.json`, `acoustics.json`, `road_materials.json`, `materials_look.json` (v2 imposée par `StageVocabulary`, migration `tools/content/migrate_materials_look.py`) ; absente de `stage.json`, `route.json`, `vegetation.json`, `vegetation/species.json`, `wildlife/species.json`, `wildlife.json`, `rig.json`, `surfaces.json`, `trackside/assets.json`, `vehicle.json`.
- Schémas : `content/vehicles/vehicle.schema.json`, `content/surfaces/surfaces.schema.json`. Validateurs : `tools/content/validate_vehicle_schema.py` ; contrôles ciblés `check_flore.py`, `check_vegetation_wind.py`, `check_phenology.py`, `check_night_lights.py`, `check_site.py`, `check_recipes.py`. Aucun pour `surfaces.json`.
- Lecteurs C# : `VehicleCatalog.ReadManifest`, `StageCatalog`, `StageVocabulary`, `SceneJson`, `Placement`, `SeasonData`, `WildlifeData`, `AcousticField`, `ImpactSet`.
- Réglages utilisateur : `AtomicJsonFile` (refuse une version future), `CurrentVersion = 1` pour `ControlProfile`, `VehicleUserSettings`, `SessionRequest` ; migration `ProfileStore.MigrateForceFeedback` ; `UserDataMigration` ; scénarios `VehicleSettingsScenarios`, `OptionsScenarios`.
- Constantes : `MaxOpponents` (31) dans `OpponentViews` (`FrameView.cs`) et `PhysicsSession`, sans comparaison ; `PresentationConstants` (31, nombre vérifié par `FrontiereConstantesScenarios`) ; `SceneConstants` contre `SceneRules` comparées par `ContratHoteScenarios` ; `tools/unreal/rg_constants.py`, `tools/reference_client/rg_binding.py` sans contrôle croisé. `rg_frame_view.h` et `rg_vocab.py` déjà générés par `HeaderGenerator`.

## Options

| Option | Gain sur « réussi si » | Coût (prompts, Sonnet) | Risque | Éliminée ? |
|---|---|---|---|---|
| B1 minimal (politique, `MaxOpponents`, version partout) | Partiel : aucun verrou de surface ni schéma | 3, Sonnet | Faible | Non, écartée (gain) |
| **B2 complet** | Tous | 6-7, Sonnet | `PublicApiAnalyzers` bruyant sur un contrat large ; schémas rétro-écrits trop laxistes | Non |
| Référence : génération de tout le contrat depuis un IDL (FlatBuffers, protobuf) | Tous, plus bindings générés | 12+ | Refonte de `Host.Native` et d'Unreal (hors périmètre) | Oui (Unreal hors périmètre) |

## Option retenue et pourquoi

B2. `PublicApiAnalyzers` est l'outil standard de .NET pour suivre une surface publique (Roslyn, fichiers `Shipped` / `Unshipped`) ; il complète `RG1003` sans le recouvrir. Les schémas suivent le modèle déjà en place pour `vehicle.json`. Ordre : politique et README ; `PublicApiAnalyzers` et état initial ; constante unique et contrôle croisé ; version dans chaque JSON avec lecteurs qui refusent l'inconnu ; schémas et validateur générique (deux prompts) ; verrouillage et doc.

## Mesures préalables

Inventaire automatique (script) des types de JSON de `content/` et du nombre de fichiers par type, pour dimensionner les schémas ; liste des constantes en miroir par recherche de valeurs égales entre `Host.Contract`, `Session`, `rg_host.h` et les scripts.

## Pré-mortem : causes et contre-mesures

- Schémas écrits d'après les fichiers existants, donc tout passe, rien n'est protégé → `additionalProperties` refusé par défaut et champs obligatoires ; un scénario injecte un fichier invalide par type et attend l'échec.
- Le validateur n'est lancé par personne → branché dans `verify-quick` et dans l'import de circuit.
- Ajouter `version` casse un lecteur ou un outil d'import → lecteurs tolérants à l'absence pendant un seul prompt, puis exigence ; scénarios de chargement de tout le contenu.
- `PublicApiAnalyzers` bloque chaque prompt de plan par des mises à jour de fichiers → procédure dans le README de l'hôte, à côté de « ajouter un champ à `FrameView` ».
- Contrôle croisé fragile (analyse de texte des scripts Python) → les scripts exposent leurs constantes sous une forme simple et nommée ; à défaut, générées par `HeaderGenerator` comme `rg_vocab.py` (sans toucher à Unreal lui-même).

## Questions ouvertes

- `rg_constants.py` : vérifié seulement, ou généré par `HeaderGenerator` ? Génération proposée si le format le permet sans modifier l'import Unreal.
- Réglages utilisateur : déjà versionnés ; une migration générique n'est pas incluse sauf besoin constaté.
