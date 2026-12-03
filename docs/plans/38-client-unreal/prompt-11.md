# Prompt 11 — Finalisation

Modèle : Haiku, thinking low

- Objectif : documentation, validations complètes, archivage. Aucune fonctionnalité nouvelle ; une correction de code délicate est confiée à un sous-agent `sonnet`.
- Documentation (ajouts ciblés, pas de réécriture) :
  - `docs/portage-moteur.md` §3 « Intégration Unreal » : état réel (projet `RacingGame.Host.Native`, exports, scripts `tools/native/` et `tools/unreal/`, projet `src/RacingGame.Unreal/`) ; §5 « Points ouverts » : retirer ce qui est résolu (publication NativeAOT, DirectInput dans une DLL), garder le reste ;
  - `docs/ARCHITECTURE.md` : ligne `RacingGame.Host.Native` de la table (prompt 01) relue ; « Points d'extension », « Autre client » : une phrase vers l'API C ;
  - `src/RacingGame.Host/README.md` : lien vers `rg_host.h` ;
  - `tools/README.md` : `tools/native/` et `tools/unreal/` (une ligne chacun) ;
  - `python -I tools/check_docs.py` sans erreur.
- Validations, dans l'ordre :
  1. `./tools/verify-quick.ps1` complet (Godot compris) ;
  2. `./tools/native/publish-host.ps1`, puis `./tools/native/run-bench.ps1` (empreintes égales) ;
  3. `./tools/unreal/build.ps1`, puis `./tools/unreal/test.ps1` (deux tests « Success »).
  - Un échec : le corriger dans ce prompt s'il est local, sinon `Bloqué (<étape> : <message>)`.
- Archivage : suivre `docs/plans/README.md`, « Checklist de fin de plan ».
- Essai en jeu à demander à l'utilisateur :
  - Unreal : `UnrealEditor.exe src/RacingGame.Unreal/RacingGame.uproject -game`, un tour d'Imola au Moza ; vérifier retour de force, son, côté du poste de pilotage et sens des roues ;
  - Godot : le même tour, sans différence de ressenti au volant ;
  - banc : `./tools/native/run-bench.ps1 -Drive`, si l'essai du prompt 06 n'a pas été fait.
- Critère de sortie : les trois validations passent, le plan est archivé, les essais sont listés pour l'utilisateur.
