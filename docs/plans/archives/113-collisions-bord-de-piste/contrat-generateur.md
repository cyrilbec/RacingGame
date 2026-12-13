# Contrat — générateur de manifestes mobiles

Lu par les prompts 01, 04, 05 et 06. Outils : `tools/content/trackside/pilot_inventory.py` (`family()` ~34-42), `build_physics_pilot.py` (`main()` ~263-307, `apply_corrections()` ~177-255), lots `tools/content/trackside/lots/<stage>_physics.json`.

## Classification mobile (prompt 04)

Candidat mobile si l'une des règles vaut, sinon classement actuel inchangé :

| Classe | Règle lexicale (nœud, maillage ou matériau) | Règle de taille (demi-tailles hx, hy, hz en m, boîte englobante) | Profil |
|---|---|---|---|
| plot | `cone`, `bollard`, `marker` | hz ≤ 0,6 et max(hx, hy) ≤ 0,4 | `traffic-cone` |
| panneau de freinage | `brake.board` (y compris `dressing.json`) | aucune | `braking-board` |
| panneau libre | `sign`, `board`, `panel` | hz ≤ 0,9 ; max(hx, hy) ≤ 1,2 ; min(hx, hy) ≤ 0,4 ; bas de la boîte à ≤ 0,3 m du sol ; aucun candidat rigide `pole`, `fence`, `armco` à moins de 0,3 m | `sign-panel` |

Un candidat qui échoue la règle de taille reste rigide. Le rapport (sortie standard) donne par circuit le compte par classe retenue et le compte rejeté par taille.

## Mode mobile seul

Option `--families mobile` de `build_physics_pilot.py` : n'écrit que les objets `mobile` et leurs morceaux ; `rigid` et `tireBarrier` sont ignorés (ils restent dans `obstacles.json`). Sebring garde son lot complet actuel, sans cette option.

## Profils (copiés dans chaque lot)

- `traffic-cone` et `braking-board` : valeurs exactes du lot Sebring actuel.
- `sign-panel` : `massKg` 12 ; `inertiaKgM2` = celle de `braking-board` × 12/7 ; `groundFriction`, `rollingResistance`, `restitution`, champs de sommeil et `forceWindowSeconds` = ceux de `braking-board` ; `breakForceN` = 1,5 × celui de `braking-board` ; `pieces` : 2 morceaux, panneau (8 kg, moitié haute) et pied (4 kg, moitié basse), `offsetMeters` ±hz/2 sur z, demi-tailles = boîte de l'objet avec hz/2.
- Lien automatique : un candidat retenu est lié sans entrée `link` manuelle ; le lot ne porte que `profiles` et, au besoin, des `exclude` motivés (`reason`).

## Sorties

`content/stages/<id>/trackside_physics.json` (schéma 1), un par circuit : `daytona`, `long_beach`, `road_atlanta` en mode mobile seul ; `sebring` régénéré complet (les 10 panneaux de `dressing.json` deviennent mobiles). Identifiants : `<stage>-<classe>-<n>`.
