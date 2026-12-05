# Amélioration continue de l'import

Tenu par le skill `/import-circuit` : chaque import mesure, apprend et réduit le travail du suivant. Les défauts sont dans [retours.md](retours.md).

## Règles

1. Un contournement va dans la recette, un fichier de configuration ou le code ; jamais en retouche à la main d'un fichier généré.
2. Un geste manuel fait sur deux circuits s'automatise au troisième.
3. Un défaut trouvé par l'utilisateur à l'essai final reçoit d'abord une porte ou une ligne de la liste visuelle qui échoue, puis son correctif.
4. Un changement de l'importeur porte un test sur le mini-mod et laisse les circuits livrés identiques ([check_recipes.py](check_recipes.py)). Un changement voulu de leurs données est signalé à l'essai final.
5. Chaque import traite deux chantiers de la liste au plus, les mieux classés.
6. Un seuil se recalibre sur tous les circuits livrés, avec la mesure écrite ici ; jamais pour faire passer le circuit en cours.

## Chantiers ouverts

Classés. « Preuve » dit ce qui montre que le chantier est fait.

| Rang | Chantier | Pourquoi | Preuve |
| --- | --- | --- | --- |
| 1 | Proposer la configuration des arbres 3D depuis les matériaux de cartes | R39, R52 : réglée à la main sur quatre circuits. Appris à Road Atlanta : la liste `cards` ne se déduit pas du nom seul (`treeline` gardé, `alfie_bushes` buissons, ombres peintes à masquer), les seuils et `snapToGroundM` se règlent sur la planche d'essences. Commencer par un inventaire (nom, nombre de cartes, hauteur, alpha) qui propose `cards`, `weldCards` et `roadCheck` | configuration proposée pour un circuit neuf, V6 vert |
| 2 | Mesures de pixels sur la planche (aplats translucides, gris des cartes, brillance par temps sec), script conservé | R39, R40, R70 : ligne 4 refusée deux fois à Road Atlanta | porte qui échoue sur la planche de Road Atlanta et passe sur les circuits livrés |
| 3 | Mesurer le pied des arbres 3D contre le sol visible | R55 : mesuré à la main par le juge, aucune vue ne le cadre | V6 échoue sans `snapToGroundM` sur Road Atlanta |
| 4 | Importer en opaque les matériaux `ksPerPixelReflection` sans mélange alpha | R32 : liste écrite à la main à Daytona | Daytona sans clé `opaque`, planche identique |
| 5 | Signaler les surfaces en dur proches de l'axe absentes de la liste `road` | R35 : dalle sèche vue à l'œil | nouvelle porte `C…` qui échoue sur Road Atlanta sans clé `road` |
| 6 | Élucider l'échec de l'IA à Sebring | R21 : V3 sans valeur sur ce circuit | trois voitures dans la tolérance de V3 |
| 7 | Détecter les calques visuels en double, flottants ou quasi invisibles | R31, R33, R34, R44 : vus à l'œil seulement | nouvelle porte `C…` qui échoue sur Daytona sans `hiddenNodes` |
| 8 | Proposer une surface aux clés écartées dont les noms de maillages évoquent la route | R10 : `T` et `TURN` (`1T5PATCH`, `1TURN10A`) ajoutées à la main | test sur le mini-mod |
| 9 | Ignorer le seul nœud skinné d'un `.kn5`, pas le fichier | R04 | test sur le mini-mod |
| 10 | Appliquer `ROTATION` de `models.ini` | R07 | test sur le mini-mod |
| 11 | Ajouter un conifère à la bibliothèque d'arbres (modèle libre de droits à choisir par l'utilisateur) | R56 | pins de Road Atlanta rendus en conifères |
| 12 | Importer le circuit dans le client Unreal (`tools/unreal/import-content.ps1`) | non couvert par le skill | contrôle Unreal du circuit neuf |

## Chantiers faits

| Import | Chantier | Preuve |
| --- | --- | --- |
| road_atlanta | Inscrire un circuit dans les listes du dépôt par un script ([register_stage.py](register_stage.py)) | listes d'avant l'import : C14 3 oublis, une commande, C14 PASS, fichiers C# identiques à ceux écrits à la main ; test sur le mini-mod ([test_audit_stage.py](test_audit_stage.py)) |
| road_atlanta | Isoler le dossier de réglages dans les outils Godot restants (`bake-far-height.ps1`, `capture-car-render.ps1`, R68) | [test_godot_isolation.py](../../godot/test_godot_isolation.py) : 2 scripts fautifs avant, 0 après ; deux outils rejoués, `far_height.bin` identique, réglages réels inchangés |

## Règles du skill à changer

À appliquer hors d'un import (le skill ne se modifie pas pendant un import).

- [Modèle du prompt 03](../../../.claude/skills/import-circuit/modele-plan/prompt-03.md), étape 3 : remplacer l'inscription à la main par `register_stage.py <id>`, puis compléter la section du README.
- [Modèle de contrat](../../../.claude/skills/import-circuit/modele-plan/contrat-regles.md) et prompt 06 : tout critère visuel chiffré garde son script, sa pose et un témoin dans `artifacts/ac-validation/<id>/` (R70).
- [Portes](../../../.claude/skills/import-circuit/portes.md), juge visuel : ligne 10, mesurer le sol sous les pieds d'arbres proches de l'axe tant que V6 ne le fait pas (R55) ; ligne 3, ajouter une vue de la voie des stands (restée `indécidable` à Road Atlanta).
- Même fichier, juge visuel : lister les faux positifs de R45.

## Historique des imports

Une ligne par import, ajoutée à la capitalisation puis complétée après l'essai final. Elle montre si le système progresse.

| Circuit | Recette | Prompts relancés | Portes en échec au premier passage | Gestes manuels | Défauts trouvés par l'utilisateur |
| --- | --- | --- | --- | --- | --- |
| sebring | [sebring.json](recipes/sebring.json) | non mesuré | non mesuré | arbres 3D, familles | scintillement des arbres, sols secs sous la pluie |
| daytona | [daytona.json](recipes/daytona.json) | non mesuré | non mesuré | surfaces, visuel physique, opaques, calques | transparences, doublons, traces noires |
| long_beach | [long_beach.json](recipes/long_beach.json) | non mesuré | non mesuré | surfaces, exclusions, murs, arbres | non mesuré |
| road_atlanta | [road_atlanta.json](recipes/road_atlanta.json) | recette passée trois fois, correctifs 09 et 10 | C12 avant habillage ; V7 au premier passage de recette (réglages partagés) ; lignes visuelles 2, 4, 9, 10 | clés `T` et `TURN`, listes, familles, arbres 3D | à compléter après l'essai (parqué avant essai : buissons gris) |
