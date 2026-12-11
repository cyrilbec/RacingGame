# Contexte — portage de rg_host_trackside_objects vers Unreal

## Problème

La dérogation Unreal `rg_host_trackside_objects` (`src/RacingGame.Physics.Headless/FrontiereCouvertureScenarios.cs`, `UnrealDerogation`, plan 105 prompt 04) reste sans plan. Le client Unreal n'appelle pas l'export. Le contrôle « contrat d'hôte : aucune exception sans plan » échoue tant qu'elle existe.

## Faits établis (cartographie du 11 décembre 2026)

- Export actuel : `IGameSession.TracksideObjects` (`src/RacingGame.Host.Contract/IGameSession.cs:110`), implémenté dans `src/RacingGame.Host.Native/Exports.Trackside.cs:9`, déclaré dans `include/rg_host.h:569`.
- Struct C `rg_trackside_object` (`rg_host.h:235-241`, 40 octets) : `binding_index`, `pose`, `compression_m`, `family`, `flags`. Les poses ne portent pas les identifiants ni le parent.
- Table de liaison : `SessionInfo.TracksideObjects` (`src/RacingGame.Host.Contract/SessionInfo.cs:12`), type `TracksideObjectInfo(Id, ParentId, Family, VisualBindings)` (`SessionInfo.cs:31`), plus `ClipCenterMeters` et `ClipHalfSizeMeters`. Pas de champ « maillage » : les liaisons visuelles sont les clés des entrées `visuals` du manifeste.
- Construction : `src/RacingGame.Host/GameHost.Compose.cs:99` et `:343` (`BuildTracksideObjects`), buffer `src/RacingGame.Host/HostBuffers.cs:29`.
- Référence de test : `src/RacingGame.Physics.Headless/MobileObjectScenarios.cs:43-67`.
- Client Unreal : aucune lecture de l'export ni de `trackside_object_count` (`src/clients/RacingGame.Client.Unreal/Source`). Le scatter de décor (`RacingTrackside*`) n'est pas concerné.
- Besoins : `tools/reference_client/besoins.json:570-594` (`bordpiste.objets`, `bordpiste.poses`, source `export`, `controle: appel`). Client de référence : `tools/reference_client/rg_tampons.py:72-78`.
- Version d'API : `RG_API_VERSION 24` (`rg_host.h:15`). Exports attendus : `tools/native/publish-host.ps1:8` (`$expectedExports`, 59 entrées) et `NativeHostScenarios.Api2.cs:299` (59) et `:315` (compte des `RG_API`), `:239` (`apiVersion() == 24`), `:602`.
- Périmées à corriger au passage : `src/clients/RacingGame.Client.Unreal/Source/RacingGame/Tests/RoadApiTest.cpp:13` (attend 23), `docs/ARCHITECTURE.md:25` (« 57 exports »), `docs/ARCHITECTURE.md:73` (« API C 19 »).
- Règle de bump : aucune règle écrite dans `docs/regles-agents.md` ; la pratique (plans 64 et 69) est « RG_API_VERSION +1 » et mise à jour des attentes dans `NativeHostScenarios.Api2.cs` et `RoadApiTest.cpp`.
- Génération : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write` pour l'en-tête généré (garde-fou RG0004, `GardeFousScenarios.cs:93-116`).

## Décisions

- **Option retenue** : étendre l'ABI C par un export de table de liaison (`rg_host_trackside_bindings`), à côté de l'export des poses, qui reste inchangé. Décidé par l'utilisateur.
- **Critère de réussite** : scénario headless seul. Décidé par l'utilisateur. Pas d'essai en jeu dans ce plan ; le rendu des objets reste hors périmètre (plan 104).
- **Périmètre strict** : portage de l'export et levée de la dérogation Unreal. Décidé par l'utilisateur.
- **Modèles** : le contrat (prompt 01) est une décision d'ABI, confiée à Sonnet. Les prompts d'implémentation sont Haiku, comme demandé.

## Écartées

- **Poses seules, mapping côté Unreal** : l'ordre implicite des index est fragile et ne donne pas les identifiants ni le parent. Écartée par l'utilisateur.
- **Reporter** : garde la dérogation hors plan. Écartée par l'utilisateur.

## Pré-mortem

- Le contrat ne tient pas l'ordre et la taille de la table : un identifiant change d'index d'une session à l'autre. → le contrat fixe que `binding_index` est l'index dans `SessionInfo.TracksideObjects` et ne change pas pendant la session ; test de parité (prompt 02).
- Les liaisons visuelles sont des chaînes : un export C sans texte stable casse le client. → prompt 01 choisit la forme (index de visuel dans une table, ou texte via le type déjà utilisé par les événements) et l'écrit dans le contrat.
- L'en-tête généré diverge du contrat : garde-fou RG1003/RG1004 et RG0004. → prompt 03 régénère et compile le natif.
- Le besoin `bordpiste.poses` reste en « appel » sans lecture réelle : le contrôle passerait sans consommation. → prompt 05 vérifie que le besoin pointe vers la nouvelle lecture Unreal.
- Plusieurs scénarios de référence codés en dur (59, 23, 24). → prompt 03 et 04 les mettent à jour ; liste exhaustive dans les prompts.

## Suite

Ce plan n'a pas de validation en jeu. Le rendu des objets de bord de piste relève du plan 104.
Il ne corrige pas les échecs préexistants de `./tools/verify-quick.ps1` (physique, ABS, pluie, calibrage) : la validation complète du prompt 05 les signalera et ne les traitera pas.
