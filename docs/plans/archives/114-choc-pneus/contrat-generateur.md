# Contrat — liaison automatique des piles de pneus

Lu par les prompts 05 et 06. Outils : `tools/content/trackside/build_physics_pilot.py` (`tire()` ~105-133, `materialize()` ~135, `validate_profile()` ~152, `apply_corrections()` ~177-255, `main()` ~263), `detect()` (segments candidats), mode `--families` du plan 113, tests `tools/content/trackside/test_physics_pilot.py`, lots `tools/content/trackside/lots/<stage>_physics.json`.

## Option `--auto-link tireBarrier` (prompt 05)

- Chaque segment candidat de `detect()` sans entrée `link` ni `exclude` dans le lot est lié au profil `tire-row` du lot, sans entrée manuelle.
- Les contrôles de `tire()` (rangée complète `coversBox`, `0,15 < stroke < 2`, rien de bloquant devant la face, famille GLB `tireBarrier`, correspondance GLB présente) s'appliquent. En liaison automatique, un segment qui échoue n'arrête pas le générateur : il est ignoré, reste rigide dans `obstacles.json`, et compté par raison. Un lien manuel garde le comportement actuel (`require` bloquant).
- Motif de rejet « collision source hors couche avant butée » : la collision source doit tenir entièrement dans la couche avant la butée (`front - épaisseur >= -0,003` et `front + épaisseur <= course`), comme le contrôle de `TireBarrierManifest.Split`. Sinon la barrière est ignorée et comptée.
- Deux segments liés ne peuvent revendiquer le même obstacle (règle `claims` existante) ; en cas de conflit, le plus petit indice d'obstacle gagne, l'autre est compté rejeté.
- Identifiant : `<stage>-tires-<indice d'obstacle>` (forme actuelle de `sebring-tires-5418`).
- Combinable avec `--families` : `--families mobile,tireBarrier` écrit les deux familles ; sans `--families`, lot complet (Sebring).
- `validate_profile()` accepte le champ optionnel `unloadEnergyFraction` (`0 < η ≤ 0,5`).
- Rapport (sortie standard) : `pneus : <n> liés auto, <n> manuels, rejets : <raison>=<n> ...`.
- Test : `test_physics_pilot.py`, deux cas synthétiques : segment valide lié automatiquement ; segment `coversBox` faux rejeté et compté, générateur sans erreur.

## Manifestes (prompt 06)

- Lots `daytona`, `long_beach`, `road_atlanta` : profil `tire-row` copié de `sebring_physics.json` (valeurs recalibrées du prompt 03).
- Commandes : Sebring : lot complet + `--auto-link tireBarrier` ; autres : `--families mobile,tireBarrier --auto-link tireBarrier`. Sorties : `content/stages/<id>/trackside_physics.json`.
- Le chargement de chaque manifeste ne rend aucun diagnostic (scénario de manifeste existant du plan 113 ou `TireBarrierScenarios.Manifest`).
