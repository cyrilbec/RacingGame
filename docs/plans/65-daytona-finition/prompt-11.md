# Prompt 11 — Tribunes, public, infield et paddock

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md).

- Objectif : tribunes (`bldg_dayt_grandstand*`, `rising_grandstand*`, `pitgrandstand*`, sièges `*chairs*`) peuplées, infield et camping en grappes (`veh_rv`, `veh_na_camper`, `rceday_tent_*`, `rceday_ezup_*`), paddock vivant (`rceday_pitkit_*`), postes de commissaires avec personnages (nœuds `marshalls` du mod exclus), écrans, drapeaux.
- `dressing/daytona.json` sur le modèle de Sebring (`camps`, `corners`, bandes) et de Long Beach (`rows`, `personMinAxisMeters` 30, `blockedGround` avec les noms de ce mod). Personnages seulement au-delà de 30 m, commissaires compris.
- Public du mod : `rt_daytona_crowds.kn5` (ressources, `ac_tracks/rt_daytona`) ne contient que 18 plans à matériau `CROWDSTEX`, marqués invisibles, sans texture (`null.dds` : AC y met ses sprites de public) ; l'importeur les écarte à raison et rien n'est importable. Les positions de ces plans (nœuds `CF_*`, `CFSTAND_*`, `CFGROUND_*`, `CFBLD_*`, lisibles par `kn5.py`) indiquent où AC place le public : s'en servir pour les zones `rows` des tribunes, avec les personnages de la bibliothèque.
- Panneaux de freinage : seulement si l'inventaire et les images de signalisation n'en montrent pas (le dire).
- Zones tirées de l'inventaire et des repères du circuit ; aucun objet sur sol en dur, sous un toit ou devant le premier obstacle. Rangs de gradins : `rows` pour les tribunes bordant la piste ; plafond de personnages à fixer par script (budget de rendu : prompt 14).
- Drapeaux du mod (`FLAGS_LIT1` à `3`, `USA_Flag`) : clé `flagNodes` en fragment `materials_look`.
- Fichiers de départ : `place_dressing.py`, `test_place_dressing.py`, les modèles. Code changé : les autres circuits gardent les mêmes octets.
- Contrôles : tests Python ; deux passes : mêmes octets. `verify_trackside.gd` : prompt 12.
- Critère de sortie : instances par zone et total de personnages dans « Acquis ».
