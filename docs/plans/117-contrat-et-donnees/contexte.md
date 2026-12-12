# Chantier « contrat-et-donnees » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Fiche d'origine (statut décidé, B2 complet) : [../archives/etudes/cadrage-contrat-et-donnees.md](../archives/etudes/cadrage-contrat-et-donnees.md). Elle n'est pas recopiée ici.

## Faits établis (2026-12-12)

- Versions à cette date : `RG_API_VERSION` 26 (la fiche disait 25), README de l'hôte : « `FrameView.CurrentVersion` (24 actuellement) » dans « Ajouter un champ à FrameView », historique arrêté à des lignes anciennes. D'où la règle « lier à la constante, jamais recopier la valeur ».
- `OpponentViews.MaxOpponents` (31, `Host.Contract/FrameView.cs`) et `PhysicsSession.MaxOpponents` (Session) : `InlineArray` des deux côtés, donc constantes de compilation. Le graphe interdit toute référence entre `Host.Contract` (aucune référence) et `Session` (référence `Physics` seul) : une définition physique unique est impossible.
- `tools/unreal/rg_constants.py` lit déjà ses valeurs dans `rg_host.h` (`host_constant`), sans recopie : il est vérifié, pas régénéré.
- Types JSON de `content/` : environ 30 (19 par spéciale sous `content/stages/<id>/`, `rig.json` par espèce sous `content/wildlife/`, et des fichiers uniques : `vehicle.json`, `surfaces.json`, `vegetation/species.json`, `vegetation/phenology.json`, `wildlife/species.json`, `trackside/assets.json`, `look/grading.json`, `audio/impacts/impacts.json`, `audio/acoustics-tuning.json`). Inventaire exact au prompt 01.
- Lecteurs C# : `RacingGame.Frontend` (`Content/VehicleCatalog`, `Content/StageCatalog`, `Scene/SceneJson`, `Scene/StageVocabulary`, `Sky/SeasonData`, `Wildlife/WildlifeData`) et `RacingGame.Audio` (`AcousticField`, `ImpactSet`).
- `tools/verify.ps1`, étape `documentation`, lance déjà des contrôles Python (`check_docs.py`).

## Décisions

- Prérequis : plan 118 (hôte modulaire, fiche A) fusionné, comme l'exige la fiche (liste des blocs et écrivains stabilisée ; mêmes fichiers `docs/ARCHITECTURE.md` et README de l'hôte). Le prompt 01 le vérifie et s'arrête sinon. Écart à `/write-plan` (« un plan qui dépend d'un autre non fusionné ne s'écrit pas ») : écrit sur demande explicite ; ses fichiers de départ sont revérifiés par `check_plans.py --symboles` au lancement.
- `MaxOpponents` « défini une fois » interprété ainsi : source = `OpponentViews.MaxOpponents` (contrat, vu des clients) ; `PhysicsSession.MaxOpponents` reste un miroir imposé par le graphe, comparé par le scénario « constantes : source unique » et documenté comme tel. Signalé à l'utilisateur.
- Retrait d'un membre public : dépréciation `[Obsolete("Retiré par le plan NNN")]` et ligne dans `PublicAPI.Deprecated.txt` ; un `*REMOVED*` sans ligne de dépréciation fait échouer le scénario « contrat : dépréciations ». `PublicApiAnalyzers` ne suit pas l'état `Obsolete`, d'où ce fichier.
- Schémas : `content/schemas/<type>.schema.json` (Draft 2020-12), sauf les deux existants laissés en place ; `additionalProperties: false` par défaut, champs obligatoires, `version` en `const`. Validateur générique `tools/content/validate_content.py` ; un JSON de `content/` sans type connu est une erreur (couverture forcée).
- Version : lecteurs tolérants à l'absence pendant les prompts 05 à 08, exigeants au prompt 09 (pré-mortem de la fiche).
- `vehicle.json` d'`indycar_2026_road` porte des modifications non commitées sur `main` : l'ajout de `version` (prompt 05) y créera un conflit trivial à la fusion, à signaler.
- Questions ouvertes de la fiche : `rg_constants.py` vérifié seulement (il lit déjà `rg_host.h`) ; pas de migration générique des réglages utilisateur.
