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
| 1 | Importer en opaque les matériaux `ksPerPixelReflection` sans mélange alpha | R32 : liste écrite à la main à Daytona | Daytona sans clé `opaque`, planche identique |
| 2 | Proposer la configuration des arbres 3D depuis les matériaux de cartes | R39, R52 : réglée à la main sur trois circuits | configuration proposée pour un circuit neuf, V6 vert |
| 3 | Élucider l'échec de l'IA à Sebring | R21 : V3 sans valeur sur ce circuit | trois voitures dans la tolérance de V3 |
| 4 | Inscrire un circuit dans les listes du dépôt par un script | C14 : gestes manuels à chaque import | C14 vert après une commande |
| 5 | Détecter les calques visuels en double ou flottants | R31, R33, R34 : vus à l'œil seulement | nouvelle porte `C…` qui échoue sur Daytona sans `hiddenNodes` |
| 6 | Mesures de pixels sur la planche (aplats translucides, brillance par temps sec) | R39, R40 | porte qui échoue sur la planche de Road Atlanta |
| 7 | Ignorer le seul nœud skinné d'un `.kn5`, pas le fichier | R04 | test sur le mini-mod |
| 8 | Appliquer `ROTATION` de `models.ini` | R07 | test sur le mini-mod |
| 9 | Importer le circuit dans le client Unreal (`tools/unreal/import-content.ps1`) | non couvert par le skill | contrôle Unreal du circuit neuf |

## Historique des imports

Une ligne par import, ajoutée à la capitalisation puis complétée après l'essai final. Elle montre si le système progresse.

| Circuit | Recette | Prompts relancés | Portes en échec au premier passage | Gestes manuels | Défauts trouvés par l'utilisateur |
| --- | --- | --- | --- | --- | --- |
| sebring | [sebring.json](recipes/sebring.json) | non mesuré | non mesuré | arbres 3D, familles | scintillement des arbres, sols secs sous la pluie |
| daytona | [daytona.json](recipes/daytona.json) | non mesuré | non mesuré | surfaces, visuel physique, opaques, calques | transparences, doublons, traces noires |
| long_beach | [long_beach.json](recipes/long_beach.json) | non mesuré | non mesuré | surfaces, exclusions, murs, arbres | non mesuré |
