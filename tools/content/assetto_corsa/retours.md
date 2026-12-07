# Retours d'expérience des imports de circuits

Lu au début de chaque import par le skill `/import-circuit`, enrichi à la fin. Une entrée par défaut distinct : symptôme, cause, détection, remède. La détection nomme la porte qui l'attrape (`C…` : [audit_stage.py](audit_stage.py) ; `V…` : [validate-ac-track.ps1](validate-ac-track.ps1) ; `Œil` : juge des captures ; `Essai` : seul l'essai en jeu le voit).

Règle d'ajout : un défaut déjà listé se complète, il ne se duplique pas. Une entrée `Essai` ou `Œil` qui revient deux fois devient une porte chiffrée (voir [ameliorations.md](ameliorations.md)).

## Mod et lecture des fichiers

| Id | Symptôme | Cause et remède | Détection |
| --- | --- | --- | --- |
| R01 | Import interrompu sur un `.ini` | Lignes décoratives (tirets) : tolérées par l'importeur. Un autre écart de syntaxe se corrige dans `read_ini`, avec un test | import |
| R02 | Mur traversé | Clé collée à `WALL` (`1wallbarr…`, `1WALLmp…`) non déclarée : traitée comme mur | C06, Essai |
| R03 | Modèle cité par `models.ini` absent | Normal dans certains mods : ligne d'information, rien à faire | inventaire |
| R04 | `.kn5` de personnages illisible | Maillage skinné : le fichier entier est ignoré. L'écarter par `exclude` s'il n'a pas d'autre contenu utile | inventaire |
| R05 | Fichier physique très loin sous la route | À Long Beach, `physics_road_surface.kn5` tombe 578 m sous la chaussée : à écarter | inventaire (30 m) |
| R06 | Avions, ballons, sons inutiles | `heli_`, `blimp`, `plane`, `airliner`, `audio` : à écarter. Leur avertissement `ROTATION` est alors sans effet | inventaire |
| R07 | Objet mal orienté | `ROTATION` de `models.ini` non appliquée, seule `POSITION` l'est | avertissement, Œil |

## Surfaces et contact

| Id | Symptôme | Cause et remède | Détection |
| --- | --- | --- | --- |
| R10 | Trou dans la route, l'IA ne boucle pas | Clé absente de `surfaces.ini` et de la table : maillage écarté. À Road Atlanta, les clés PITS, T et TURN (maillages `1PITS-LANE`, `1TURN10A`, `1T5PATCH`) sont de l’asphalte ; la clé PATCH aussi, la clé NOCUT est de l’herbe | C04a, C04b, V3 |
| R11 | Surface classée au hasard | Clé inconnue classée par frottement. Corriger par la table de surfaces. Précédents : `OUT` et `OFFTRACK` en `Asphalt` de priorité basse, `CARPET` et `PITS` en `Asphalt` | inventaire |
| R12 | Roue qui accroche sur un dévers fort | Pneu calculé point par point : `followSlope` dans la recette (Daytona, p99 30 deg ; Sebring 2 deg) | C08 |
| R13 | Avertissement « repères de route sans contact » | Un point posé exactement sur une arête donne un faux trou (Sebring, station 2004). L'audit réessaie 5 cm à côté ; un vrai trou reste en échec | C04a |
| R14 | Ligne IA collée au mur | Les lignes AC longent le bord (Daytona, Sebring) : contact exigé à ±1 m, bords jusqu'à ±3 m en avertissement | C04c, C06 |
| R15 | Tour de référence de la gomme qui tape un mur | Le tour garde une demi-largeur de voiture et 0,8 m de marge. Un échec de carte de gomme vient d'abord du contact | étape cartes |
| R16 | Spéciale sans arrivée ou sans `fast_lane.ai` | Arrivée en fin d'axe, ou axe fourni par `-Axis` | avertissement, C02 |

## Roulage automatique

| Id | Symptôme | Cause et remède | Détection |
| --- | --- | --- | --- |
| R20 | L'IA ne termine pas ou perd beaucoup de temps | Chercher d'abord le point d'arrêt (`audit_stage.py --locate`), puis le contact et les obstacles en amont | V3 |
| R21 | Sebring : la 911 GT3 R ne termine pas, la Cup met le double du temps | Ouvert. L'AMG boucle. Arrêt vers la station 5600. Cause non établie (IA ou contact) | V3 |

## Visuel

| Id | Symptôme | Cause et remède | Détection |
| --- | --- | --- | --- |
| R30 | Herbe, vibreurs ou stands invisibles | Le mod n'a ce sol qu'en maillage physique : `visualKeepPhysical`, ancré sur les clés voulues. Daytona : `1ROAD`, `1GRASS`, `1KERB`, `1OUT`, `1SAND`, `1PITLANE` | C10 |
| R31 | Route doublée après R30 | Un regex large garde `ROAD_PATCH_WET` ou un calque : compter les maillages gardés dans `import.log` | Œil |
| R32 | Véhicules, grues, logos au sol à moitié transparents | Shader `ksPerPixelReflection` sans mélange alpha importé à alpha 0,5 : entrée `materials` (`match`, `alphaMode` `Opaque`) de `materials_look.json`. Les vitres et les bords de piste restent transparents | C11, Œil |
| R33 | Traces de pneus noires ou maillages visuels en double | Clé `hiddenNodes` de `materials_look.json` (Daytona : `^SKIDS-`) | Œil |
| R34 | Couche de gomme flottant 40 cm au-dessus de l'asphalte | Matériau `tyres_add2` : abaissé par le client. Tout autre calque flottant se traite de même | Œil, Essai |
| R35 | Dégagements secs sous la pluie | La carte d'eau couvre ±12 m ; au-delà, film humide du client. Vérifier aussi les calques et l'herbe multicouche À Road Atlanta, une dalle en béton sur la trajectoire (`RATL_CONC_PITS`) restait sèche : la cuisson ne classe pas `road` un matériau dont la plupart des sommets sont hors de la route ; clé `road` de `materials_look.json` | Œil (planche mouillée) : comparer la luminance sec et mouillé à celle de la route voisine |
| R36 | Herbe mouillée comme de la route | Multicouche d'herbe classée `road` par la cuisson : vérifier la liste `road` imprimée à l'étape cuisson Sans effet visible sur `RATL_MAINGRASS` à Road Atlanta (`RATL_GRASS_DAMAGE` : à juger à l’essai) | étape cuisson, Œil |
| R37 | Route qui s'estompe en angle rasant | Filtrage anisotrope appliqué par le client aux matériaux standard | Œil |
| R38 | Arbres lointains qui scintillent | Textures de végétation sans mipmaps | V6 |
| R39 | Arbres en cartes rendus en carrés translucides | Vu à Road Atlanta : remplacer les cartes par des arbres 3D (`vegetation.json`) ou corriger leur transparence Les buissons restés en cartes (`alfie_bushes`, vert sombre dans le mod) sortent en cônes gris et mouchetures : ouvert, parqué. `MetallicSpecular = 0` réduit le gris (28,5 à 8,1 % à la pose mesurée) sans le supprimer ; alpha haché, normales et SSR non départagés. Autour des arbres 3D : halos de l’alpha haché dans le ciel, feuillage en traînées, bord net de la lisière gardée | Œil |
| R40 | Route brillante ou herbe grisâtre par temps sec | Vu à Road Atlanta, ouvert : comparer la planche sèche à celle d'un circuit livré Comparé à Sebring dans la même session : route et herbe comparables ; herbe blanchie à contre-jour sous la pluie sur les deux. Reste à l’essai | Œil |
| R41 | Panneau publicitaire rendu comme de l’herbe | Un nom en `grass` (`grass_ad_boards`) suffisait : les noms en `board`, `banner` ou `sponsor` sont exclus par le client | `verify_stage_materials.gd`, Œil |
| R42 | Brins d’herbe à travers le vibreur | Herbe du mod 0,3 à 2,3 cm sous le vibreur : `GrassBlades` ne pose plus de touffe sous un vibreur de `road_materials.json` | `verify_stage_materials.gd`, Œil (vue `depart`) |
| R43 | Rectangles pointillés dans le ciel autour des arbres lointains | Case d’atlas d’imposteur calculée en flottant : mipmap grossier lu, alpha moyen tramé. Corrigé dans `VegetationImpostor.gdshader` (case en entiers) ; tous les circuits en profitent | Œil |
| R44 | Pointillés noirs au sol sous les arbres | Décalques d’ombre des cartes (alpha de 10/255 au plus) rendus en alpha haché : clé `hiddenNodes` (`^TREESHADOWS`) | Œil |
| R45 | Faux défauts relevés par le juge | Communs avec Sebring : points noirs sur la route (billes de gomme), taches grises des vibreurs (usure de `KerbDetail.gdshaderinc`). Triangles sombres en vue haute : murs d’un passage inférieur | Œil : comparer à la planche de référence |

## Arbres 3D

| Id | Leçon |
| --- | --- |
| R50 | Remplacer les cartes seulement ; garder les palmiers et pins déjà en 3D dans le mod |
| R51 | Les listes d'arbres CSP ne sont pas dans le même repère de placement : information, pas source |
| R52 | `weldCards` pour les cartes en étoile ; `cardSpecies` à `null` classe par la forme ; `minHeightM` écarte les buissons |
| R53 | Une essence nouvelle s'ajoute à la fin de `content/vegetation/species.json` |
| R54 | Le script refuse un repère route/visuel incohérent : choisir `roadCheck` sur le matériau d'asphalte réel |
| R55 | Arbres au pied dans le vide (cartes posées au-dessus du terrain, jusqu’à 3,2 m à Road Atlanta) : `snapToGroundM` (0,5). La planche ne les cadre pas : mesurer le sol sous chaque pied. Contrepartie : des pieds enterrés (89 au-delà de 0,6 m) |
| R56 | La bibliothèque n’a aucun conifère : les pins en cartes sortent en `slender_oak`. À annoncer à l’essai |
| R57 | Une lisière lointaine (`treeline`) reste en cartes ; le sol sous la forêt paraît pâle une fois les cartes retirées (ouvert, vues hautes) |

## Outillage et dépôt

| Id | Symptôme | Cause et remède |
| --- | --- | --- |
| R60 | Étape Godot « réussie » en 0 s, aucun `.import` | `RACINGGAME_GODOT` désigne l'exécutable graphique : les scripts d'import prennent la console voisine. Tout nouveau script fait de même |
| R61 | Fichiers écrits à la main perdus au réimport | `-Force` conserve `materials_look.json`, `vegetation.json` et les `.import` |
| R62 | Réimport refusé dans un worktree | Circuit déjà rangé dans le magasin : itérer avec `-NoStore`, ranger une seule fois avant la fusion |
| R63 | Commande documentée différente du package livré | La recette JSON fait foi ; [check_recipes.py](check_recipes.py) la compare au package |
| R64 | `.import` non suivis par git | Les `.import` du GLB et des textures se commitent avec le circuit |
| R65 | Circuit absent d'un outil Godot | Captures, hauteurs et contrôle des arbres découvrent les circuits ; ne pas réintroduire de liste fermée |
| R66 | Scénarios « json » ou « frontière » en échec après import | Listes de référence à compléter (C14) : `python -I tools/content/assetto_corsa/register_stage.py <id>` ajoute les trois inscriptions, empreinte comprise. Compléter ensuite la section du README (layout, auteur, exclusions) |
| R67 | « json » échoue sur `stage:daytona` | Préexistant sur `main` (82d1186) : empreinte non recalée après un réimport. Le message liste tous les écarts : lire la ligne du nouveau circuit ; tout autre écart vient de la branche. Retirer cette entrée une fois l'empreinte recalée |
| R68 | Captures refusées (« réglages déjà utilisés par une autre partie ») ou réglages réels modifiés | .NET ignore `APPDATA` : tout script qui lance le client pose aussi `RACINGGAME_USERDATA` ; contrôle [test_godot_isolation.py](../../godot/test_godot_isolation.py) |
| R69 | Arbres à demi tramés sur les captures | Image prise pendant le fondu des niveaux d’arbres après un saut de caméra : `capture_track_render.gd` attend 30 images |
| R70 | Critère visuel chiffré impossible à reproduire | Le script de mesure de la recette n’avait pas été gardé : le ranger dans `artifacts/ac-validation/<id>/` avec la pose, le seuil et un témoin (même géométrie, texture brute) avant de fixer le critère |
| R71 | « architecture », contrôle « taille des fichiers » en échec | Préexistant (`VehicleSimulator.Tires.cs`, `VehiclePackageDefinition.cs`), sans lien avec un import. Retirer cette entrée une fois les fichiers découpés |
