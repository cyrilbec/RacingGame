# Prompt 04 — Constantes : source unique

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-constantes.md](contrat-constantes.md).

- Objectif et périmètre : scénario « constantes : source unique » avec la table du contrat complétée par les groupes de l'Acquis du prompt 01 ; commentaire de miroir sur `PhysicsSession.MaxOpponents` ; scripts Python qui recopient une valeur de `rg_host.h` passés à la lecture par `host_constant` quand c'est sans risque (sinon ils restent dans la table).
- Fichiers de départ : `src/RacingGame.Physics.Headless/FrontiereConstantesScenarios.cs` et `ContratHoteScenarios.cs` (modèles de comparaison, `SceneConstants` contre `SceneRules`) ; `src/RacingGame.Session/PhysicsSession*.cs` (`MaxOpponents`) ; `src/RacingGame.Host.Contract/FrameView.cs` (`OpponentViews`) ; `tools/unreal/rg_constants.py` (`host_constant`) ; `tools/reference_client/rg_binding.py` ; `tools/content/list_mirrored_constants.py`.
- Contraintes : aucune valeur changée ; aucun fichier C++ ni script d'import Unreal modifié en dehors de la lecture de constantes ; le scénario ne lance pas Python.
- Test négatif : la fonction de comparaison, appelée sur une table fictive avec une valeur différente, doit échouer (cas dans le scénario).
- Scénarios d'itération : `RG_ONLY=constantes : source unique|frontière : constantes|ContratHote`.
- Critère de sortie : scénarios verts ; Acquis : nombre de lignes de la table, scripts passés à `host_constant`.
