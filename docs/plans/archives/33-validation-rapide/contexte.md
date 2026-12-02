# Chantier « validation-rapide » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-02)

- **Symptôme** : la validation complète (`./tools/verify-quick.ps1` avec Godot) est lente ; elle pèse sur chaque fin de plan et chaque fin de tâche.
- **Réussi si** : durée totale de la validation complète −40 % par rapport à la référence du prompt 01 (médiane de deux passes, même machine, 16 cœurs logiques), sans test retiré ni affaibli ; trois passes complètes consécutives sans échec après la parallélisation.
- **Priorité** : durée du chantier et fiabilité de la validation avant le gain maximal.
- **Hors périmètre** : rien d'interdit par l'utilisateur. Le plan s'impose de ne pas affaiblir un test pour le faire passer en parallèle.

## Faits établis (2026-12-02)

- `tools/verify.ps1` : documentation, `dotnet build RacingGame.sln -c Debug` (mode complet), `dotnet build` du headless en Release, catalogue (`headless-catalogue.ps1 -Check -NoBuild`), suite headless en lots parallèles (`RG_SHARD`, jusqu'à 8 lots, plus 3 par spéciale), contrôles `RunIsolated` seuls, puis Godot.
- Godot : 38 lancements séquentiels. 14 uniques (dont 4 rendus : skidmarks, rubber-overlay, wet-track, rain-render ; deux couples `write`/`read` : controls-ui, ffb-ui) et 8 tests par véhicule × 3 véhicules (`2024_porsche_992_gt3_r`, `porsche_992_gt3_cup`, `mercedes_amg_gt3`). Chaque test a son propre `APPDATA` (`Invoke-GodotTest`) : les processus sont indépendants. Les 3 enregistrements `--ai-lap` (pour `verify_stage_replay.gd`) sont séquentiels.
- Scripts `verify_*.gd` : `extends SceneTree`, sans base commune, `quit()` au PASS ; la plupart chargent le menu puis `Main.tscn`. Les couples `write`/`read` exigent deux processus (persistance vérifiée).
- Aucune mesure de durée dans `verify.ps1` ; le banc affiche `PASS  [x.x s]` par contrôle.
- `RG_ONLY` : sous-chaîne du libellé, sans casse, fragments séparés par `|` (`CheckFilter.cs`) ; aucun lien entre fichiers source et contrôles. Domaines du catalogue codés en dur dans `headless-catalogue.ps1` (lignes ~51-66).

## Options

- **A, retenue** : chronométrer, paralléliser les tests Godot sans rendu et les enregistrements, réduire les compilations si la mesure le justifie ; sélection `RG_ONLY` d'après le diff pour les itérations (n'agit pas sur le symptôme, demandée dans l'option).
- B, écartée : un seul processus Godot pour tous les scripts. Refonte de 19 scripts, état partagé entre contrôles (autoload `ControlsHost`, `user://`) qui peut masquer une erreur ; `write`/`read` et rendus resteraient à part. Gain du même ordre que A pour un coût et un risque plus élevés.
- C, écartée : mesure seule. Intégrée à A comme prompt 01.

## Pré-mortem

- Godot ne domine pas le temps : −40 % hors d'atteinte par le seul parallélisme → prompt 01 mesure par phase ; prompt 03 traite les compilations ; écart final rapporté sans nouvelle fonctionnalité.
- Tests instables sous charge (attentes `create_timer`) : trois passes complètes au prompt 02 ; un test instable passe en liste séquentielle avec sa raison, jamais assoupli.
- Mémoire ou dossier `.godot/` partagé entre instances : simultanéité réglable (`-GodotJobs`), trois passes.
- Carte du diff périmée : `-Check` dans `verify.ps1` refuse un fragment sans contrôle ; chemin inconnu → suite complète.

## Décisions

- 2026-12-02 : option A choisie par l'utilisateur ; critère −40 %.
- Exception à `AGENTS.md` (jamais deux validations identiques) : les mesures exigent des passes répétées, bornées par chaque prompt.

## Résultat

- Référence (prompt 01) : `total` 326,2 s, dont `catalogue` 298,5 s (échec connu de CATALOGUE.md périmé).
- Final : non mesuré. Une passe `verify-quick` a été menée (173,9 s, arrêtée à l'étape `json`, échec préexistant) ; la seconde n'a pas été lancée.
- Gain : non relevé ; critère −40 % non vérifié. Parts : compilations en parallèle (`build debug` 41,2 s → 19,6 s, prompt 03) ; sélection `RG_ONLY` d'après le diff en place (prompt 04).
- Plan finalisé sans les deux passes complètes, à la demande de l'utilisateur.

## Suite possible

- Lancer le paquet Godot pendant les lots headless (hors `RunIsolated`) si la mesure montre des cœurs libres.
- Sélection des tests Godot d'après le diff.
