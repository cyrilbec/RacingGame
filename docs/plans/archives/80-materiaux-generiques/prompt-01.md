# Prompt 01 — Scénarios du vocabulaire (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vocabulaire.md](contrat-vocabulaire.md), [contrat-correspondance.md](contrat-correspondance.md).

- Objectif : dans `src/RacingGame.Physics.Headless/FrontiereMateriauxScenarios.cs` et un nouveau `VocabulaireScenarios.cs` :
  - « vocabulaire : équivalence » : pour les 5 spéciales, chaque valeur de l'ancienne description (attendus de `FrontiereMateriauxAttendus`) se retrouve dans `StageLook` selon la correspondance ;
  - « vocabulaire : deux clients » : chaque valeur de chaque énumération du vocabulaire a un `case` dans Godot (lecture des sources) et une entrée `HANDLERS` dans l'import Unreal ; `rg_vocab.py` à jour ;
  - suppression de `UnrealNotRead` et de la recherche de clé entre guillemets (faux positif, l.182-186).
- Ne crée pas les types (prompt 02) : les scénarios échouent, attendu.
- Scénarios d'itération : `RG_ONLY=vocabulaire|frontière rôles`.
- Critère de sortie : scénarios rouges pour la bonne raison ; build vert.
