# Prompt 02 — Scénarios de parité (échouent d'abord)

Modèle : Haiku, thinking medium (écrire des tests à partir d'un contrat figé).

Contrats à lire : [contrat-trackside.md](contrat-trackside.md).

- Objectif : écrire le scénario headless qui vérifie le contrat : l'export `rg_host_trackside_bindings` existe, son nombre d'entrées égale celui de `SessionInfo.TracksideObjects`, et chaque entrée (index, parent, famille, clip, liaisons) égale la valeur attendue du contrat. Le scénario échoue tant que l'export n'existe pas.
- Fichiers de départ : `src/RacingGame.Physics.Headless/MobileObjectScenarios.cs:43-67` (session de référence et valeurs) ; `src/RacingGame.Physics.Headless/NativeHostScenarios.Api2.cs:291-315` (liste d'exports, compte) pour le modèle d'écriture.
- Créer `src/RacingGame.Physics.Headless/TracksideBindingScenarios.cs` (nouveau fichier) ; l'enregistrer comme les autres scénarios de `Program.cs`. Nom du scénario : « bordpiste : table de liaison (rang, parent, famille, clip, liaisons) ».
- Ne pas modifier les seuils ni les scénarios existants.
- Scénarios d'itération : `RG_ONLY=bordpiste : table de liaison` (doit échouer ici, c'est attendu).
- Critère de sortie : le scénario compile, il échoue avec un message qui dit « export absent » ou équivalent. Commit `test(plan 111): scénario de la table de liaison (en attente)`.
