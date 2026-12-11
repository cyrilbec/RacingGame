# Prompt 01 — Contrat de la table de liaison

Modèle : Sonnet, thinking medium (choix d'ABI : layout de struct et représentation du texte côté C).

Contrats à lire : [contrat-trackside.md](contrat-trackside.md).

- Objectif : fixer la forme C de l'export `rg_host_trackside_bindings` et réécrire `contrat-trackside.md` avec la struct, la signature, les règles de taille et les valeurs de test.
- Fichiers de départ : `src/RacingGame.Host.Native/include/rg_host.h` (struct `rg_trackside_object` lignes ~235-241, export lignes ~569, types texte et `rg_blob` ~ligne 65) ; `src/RacingGame.Host.Native/Exports.Trackside.cs:9` ; `src/RacingGame.Host.Contract/SessionInfo.cs:12,31` ; `src/RacingGame.Host.Contract/FrameView.cs:16` (`TracksideObjectView`).
- Lire le type de texte utilisé par les événements (`rg_host_next_event`) : le contrat s'en sert si le texte est nécessaire. Ne pas inventer un nouveau type de texte si un existe.
- Écrire la struct `rg_trackside_binding` complète : chaque champ, son type C, sa taille, l'alignement, et un static_assert de taille. Écrire la signature de l'export (même convention que `rg_host_trackside_objects` : pointeur de destination et capacité, retour du nombre d'entrées).
- Scénarios d'itération : aucun.
- Critère de sortie : `contrat-trackside.md` contient la struct, la signature, la règle de bump (24 → 25), et une liste de valeurs de test pour la session de référence (`MobileObjectScenarios.cs:43-67`). Commit `docs(plan 111): contrat de la table de liaison`.
