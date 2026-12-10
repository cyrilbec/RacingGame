# Contrat — réalisation des objets de bord de piste

## Invariants confirmés

- La simulation appartient au cœur, en coordonnées monde ISO 8855 et unités SI. Un client ne lit que `RacingGame.Host.Contract`.
- Un obstacle rigide conserve sa collision actuelle. Une barrière de pneus garde ses ancrages et sa butée, se comprime sous la charge, récupère sa forme après le choc et ne casse pas. Le contact dissipe de l'énergie, limite le rebond et ne permet pas de traverser la butée.
- Un objet mobile a une identité stable et un état commun à toutes les voitures. L'impulsion est réciproque via `IChassisCollisionBody`. Un objet endormi reste détectable et se réveille au contact.
- Un panneau touché sous son seuil reste entier et se déplace. Au seuil ou au-dessus, il passe une seule fois à l'état cassé et libère les pièces définies dans son profil. Les pièces utilisent les mêmes règles de mouvement, sommeil et réveil, avec un nombre borné. À la réinitialisation de la session, reconstituer le panneau et restaurer toutes les poses et vitesses initiales.
- Un nom d'asset, un matériau ou une proximité peut proposer une association. L'activation exige une géométrie et une correspondance non ambiguës. Conserver le traitement existant des cas ambigus jusqu'à correction.
- Les fréquences physiques et FFB existantes et leurs seuils restent inchangés. Aucun coût cible ne se déduit des bancs synthétiques de l'étude 104.

## Données de l'étude 104, non calibrées

- Le prototype synthétique utilise `k = 50 000 N/m`, `c = 72 000 N·s/m`, course 0,85 m, et un plot de 5 kg, rayon 0,12 m, décélération au sol de 4 m/s², restitution 0,08. Ces valeurs ne sont pas des paramètres de production.
- À 35 m/s, la sonde de châssis du prototype pneus freine de 90 à 10 % en 37 ms, rebondit à 0,375 m/s et atteint 0,564 m de course. À 90 m/s, la butée est presque atteinte et le pic vaut 45 288 m/s².
- L'étude recense 97 565 instances visuelles `tyre` et 27 432 boîtes d'obstacles sur Daytona, Long Beach, Road Atlanta et Sebring. Le lien entre ces instances et boîtes reste non résolu. `imola_2024` n'a pas de manifeste exploitable.
- Aucun plafond CPU d'objets actifs n'a été établi. Les résultats de banc de l'étude sont des observations de machine et ne constituent pas un seuil produit.

## Manifeste et réglages du pilote

- Décrire la version du format, l'identifiant persistant, la famille, le repère et la pose, la géométrie, le lien visuel et les collisions d'origine conservées ou remplacées. Séparer les profils physiques réutilisables des placements. Rejeter les identifiants en double, références incohérentes et valeurs hors domaine.
- Initialiser les profils de Sebring avec des valeurs numériques explicites en SI. Pour chaque valeur, documenter son origine, sa plage et l'effet du réglage. Les estimations de départ sont permises pour le pilote et identifiées comme telles. Les ajuster avec un mur témoin, des chocs de biais et les essais en jeu. Les résultats du prototype 104 servent de comparaison.
- Pneus : définir la courbe force/course, la dissipation en compression et en retour, la course par segment d'après la géométrie de Sebring et la transition à la butée. La déformation visible provient de la compression simulée.
- Mobiles : définir masse, géométrie, inertie, frottement de glissement et résistance au roulement sans dimension, restitution et sommeil. La résistance au roulement applique un couple opposé borné par `coefficient × impulsion normale × rayon de support`. Valeur pilote initiale : 0,08, à régler aux essais. Pour les panneaux, définir aussi le seuil de force en newtons, la durée de mesure en temps simulé, la géométrie et la masse des pièces. Estimer un premier seuil à partir d'une charge de rupture documentée ou d'une hypothèse de flexion explicite, puis le régler sur deux impacts reproductibles encadrant la rupture.
- Le prompt 01 fixe les profils de départ et le protocole de mesure. Le prompt 06 mesure la charge admissible du pilote avant de fixer sa capacité finale.

### Format v1 et chargement

Le paquet peut fournir un fichier frère de `stage.json`, nommé `trackside_physics.json`. Le pilote livré est [le manifeste Sebring](../../../content/stages/sebring/trackside_physics.json). Le document comporte `schemaVersion: 1`, `stage`, `frame: "ISO8855"`, `sourcesSha256`, `profiles` et `objects`. Une seule définition de profil sert à toutes ses instances. Le nom de fichier conventionnel permet de garder les paquets existants sans migration.

- Les positions et demi-dimensions sont des triplets JSON `{x,y,z}` en mètres. `forward` est le +X local en coordonnées monde, `up` le +Z. Le +Y vaut `up × forward`. Axes unitaires orthogonaux, boîte locale centrée, dimensions strictement positives. Pour `tireBarrier`, l’origine est le centre de la **face extérieure déchargée**, avec +X vers la chaussée. `positionMeters − forward × strokeMeters` donne `backstopFaceMeters`. Pour les autres familles l’origine est le centre de la boîte. `stationMeters` est la station du repère de route le plus proche, destinée à retrouver le témoin.
- Un objet porte un `id` persistant, une `family` parmi `rigid`, `tireBarrier`, `mobile`, et la clé `profile`. Chaque pièce reçoit l’identité dérivée `<id du panneau>/<id local de pièce>`. Les indices de placement, d’obstacle, de nœud, de mesh, de primitive et de triangle sont à base zéro. Un intervalle `[premier, nombre]` couvre exactement `nombre` éléments.
- `visuals` associe des intervalles `indices` de `trackside.json` ou `dressing.json`, ou des intervalles `triangles` d’une primitive du GLB. `retain` garde le rendu, `replace` confie ces instances ou triangles au nouvel affichage. Pour `clip`, isoler les triangles cités **à l’intérieur** de la boîte orientée `clipCenterMeters` / `clipHalfSizeMeters`, en conservant les parties extérieures. Les indices concernent les triangles source, avant réorganisation à l’import Godot. Ne jamais masquer un nœud fusionné entier. Conserver pose, orientation, échelle, teinte et matériaux source lors de l’isolation au prompt 05.
- `retainObstacles` et `replaceObstacles` désignent les entrées de `obstacles.json`. Toutes les autres boîtes restent actives. Pour les pneus, remplacer la portion de la boîte frontale dans la hauteur du segment par la couche et sa butée continue. Garder la collision d’origine hors de cette hauteur ; garder également les boîtes voisines et arrière. Pour un mobile sans collision d’origine, les deux listes sont vides.
- Le chargeur prévu dans `StagePackage.Load` lit le fichier facultatif via son délégué `open`, avant de construire `ImportedTrack`. Il passe à `StageSetup` les définitions validées et garde distincts le décor source et la géométrie physique activée. La source des indices est identifiée par SHA-256 des octets de fichier. Vérifier les sources avant d’appliquer des substitutions, au chargement du contenu ou pendant l’import associé. Une source périmée invalide les substitutions qui en dépendent. L’absence de sidecar est normale. Un fichier invalide est signalé, et chaque entrée invalide, y compris toutes celles qui partagent une identité ou une référence exclusive, garde intégralement son ancien rendu et sa collision. Rejeter version inconnue, repère incompatible, nombres non finis, axes invalides, domaines physiques invalides, profils absents et indices hors bornes. Activer les remplacements d’un objet ensemble après ces contrôles.
- Les points d’intégration physiques sont `StageCollisionQuery` et `VehicleSimulator.AdvanceChassis` pour la face fixe, le balayage et la butée. `PhysicsSession` possède l’unique état dynamique par tentative. Sa composition installe le pilote pour le joueur et les adversaires. Son pas applique les impulsions réciproques via `IChassisCollisionBody`, avance une fois les états communs et publie le résultat dans l’ordre déterministe des voitures et identifiants. `PhysicsSession.Reset` restaure toutes les poses et reconstruit les panneaux. Aux prompts 04–05, la frontière hôte publie les états et les références visuelles nécessaires au client.

### Témoins de Sebring

| ID persistant | Station | Source vérifiée et intervention |
|---|---:|---|
| `sebring-concrete-4048` | 4 048 m | Boîte 658, 90 triangles témoins du béton du nœud 80. La surface verticale est vérifiée à plusieurs positions longitudinales. Conserver le mur. |
| `sebring-tires-5418` | 5 418 m | 175 placements couvrent les 10,397 m de la boîte 242. Deux rangées sont disposées entre la façade routière du nœud 69 et l’arrière des piles du nœud 417. Enveloppe mesurée 1,426 × 10,397 × 1,378 m. Isoler localement 140 et 2 498 triangles candidats au découpage, remplacer la face rigide 242 et conserver les volumes adjacents. |
| `sebring-board-590` | 590 m | Panneau de freinage 300 de `dressing.json[41]`, boîte orientée de son LOD0 de 0,087 × 1,040 × 2,070 m. Aucune collision sur le segment reliant la chaussée à ce panneau. Les neuf autres panneaux ont un obstacle interposé sur leur approche directe. Remplacer cette seule instance. |
| `sebring-cone-490` | 490 m | Le nœud 146 regroupe 14 cônes. Les 500 triangles connexes du cône centré en (−359,296, 5,070, −1,091) sont isolables. Son enveloppe mesure 0,345 × 0,346 × 0,638 m. Aucune boîte statique à remplacer. |

### Valeurs initiales et réglage

Les intervalles ci-dessous décrivent des essais possibles sur ce pilote. Les dimensions et les ancrages proviennent des sources, les constantes de réponse sont des estimations. Les domaines de validité du format sont distincts des plages d’essai.

| Profil et grandeur | Valeur de départ | Origine, plage d’essai et effet attendu |
|---|---|---|
| Mur, réponse `existing` | Solveur rigide existant | Le mur sert de témoin sur chaque vitesse. Sa boîte et ses coefficients de contact restent ceux du circuit. |
| Pneus, course | 1,069826 m | 75 % de la profondeur mesurée de 1,426436 m. Les 25 % de matière résiduelle sont une hypothèse. Essayer 55–85 % de l’épaisseur, dans les limites géométriques de la butée arrière. |
| Pneus, force élastique (N) | À 0, 50, 85 et 100 % de course : 0, 25 000, 85 000, 180 000 | Interpolation linéaire par tronçons. La première pente est proche du montage 104. La montée des deux derniers tronçons représente la densification jusqu’à la butée rigide. Essayer 15–40, 60–120 et 130–250 kN aux trois abscisses positives, maintenir une courbe croissante. |
| Pneus, amortissement | Compression 45 000 N·s/m, retour 10 000 N·s/m | Estimations inspirées du montage 104. Essayer 30 000–75 000 et 5 000–25 000 respectivement. Mesurer pic, durée de freinage, rebond et profondeur. La force normale reste unilatérale et dissipative. |
| Pneus, récupération libre | Constante de temps 0,25 s | Hypothèse de relaxation exponentielle, 0,10–0,60 s. Une constante plus longue retarde le retour à la forme initiale avant le second choc. |
| Plot, masse et inertie | 3,2 kg ; diagonale [0,14, 0,14, 0,064] kg·m² | Masse estimée 2–5 kg. Inertie de départ proche de la boîte uniforme mesurée, 0,6–1,4 fois cette estimation à masse choisie. Comparer translation et basculement après contact décentré. |
| Panneau entier, masse et inertie | 7 kg ; [3,13, 2,50, 0,64] kg·m² | Estimation par boîte équivalente. Essayer 5–10 kg et 0,6–1,4 fois les inerties de boîte recalculées. La géométrie de contact initiale est l’enveloppe du LOD0, y compris l’espace entre les montants. Vérifier en jeu la hauteur du premier choc. |
| Mobilité au sol | Frottement 0,55 (plot) ou 0,50 (panneau), restitution 0,08 ou 0,06 | Coefficients sans unité estimés pour un objet posé sur sol sec. Essayer 0,35–0,75 et 0,02–0,15. Mesurer la distance d’arrêt et la vitesse de séparation. |
| Sommeil des mobiles et pièces | 0,04 m/s, 0,12 rad/s, durée 0,30 s | Les deux vitesses doivent rester sous leur seuil sur toute la durée avant l’endormissement. Essayer 0,02–0,08 m/s, 0,06–0,25 rad/s, 0,15–0,60 s. Contrôler dérive et réveil par deuxième contact. |
| Rupture du panneau | Force normale moyenne ≥ 800 N sur 0,020 s simulée | Hypothèse de flexion de deux montants rectangulaires de 52 × 55 mm. Leur module de section cumulé vaut environ 5,24·10⁻⁵ m³. Avec 14 MPa et un bras de 0,9 m, la force estimée atteint 816 N. Essayer 500–1 200 N et 10–40 ms. Utiliser la somme des impulsions normales de contact sur la fenêtre glissante divisée par sa durée, avec historique vide à zéro. Cette hypothèse représente la tenue de l’assemblage libre en mouvement. |
| Pièces du panneau | Plaque 4 kg, deux montants de 1,5 kg | La somme égale 7 kg. Boîtes et centres locaux sont explicites dans `pieces`, mesurés ou estimés d’après le LOD0. La plaque mesure 1,00 × 0,70 m ; les montants mesurent 2,05 m. Essayer 45–65 % de la masse sur la plaque, répartir le solde également. Calculer chaque diagonale d’inertie comme celle d’une boîte homogène et hériter des coefficients de mobilité du profil. |

À 1 000 puis 2 000 Hz, lancer la même voiture face au mur puis aux pneus à 5 et 35 m/s. Compléter à 90 m/s pour la butée et avec un angle de 30° pour la continuité latérale. Enregistrer freinage 90–10 %, accélération maximale par pas, compression, temps de récupération et vitesse normale de séparation. Pour le plot, répéter un choc décentré, attendre son sommeil et le frapper avec la deuxième voiture. Pour le panneau, viser respectivement 12 et 20 N·s en 20 ms (600 et 1 000 N), mesurer le signal réellement reçu, puis vérifier un seul passage à la rupture et le retour à l’état intact après reset. Les manœuvres en jeu et le calibrage restent à effectuer.

### Inventaire et corrections persistantes

Depuis la racine, avec Python, NumPy et SciPy disponibles, la commande suivante écrit le manifeste et un inventaire de diagnostic. Sous Windows PowerShell, utiliser `$env:TEMP` pour conserver l’inventaire hors du paquet du jeu.

```powershell
python -I tools/content/trackside/build_physics_pilot.py --stage content/stages/sebring --corrections tools/content/trackside/lots/sebring_physics.json --output content/stages/sebring/trackside_physics.json --inventory "$env:TEMP/sebring-inventaire.json"
python -I tools/content/trackside/test_physics_pilot.py
```

Le lecteur GLB utilise le graphe actif, les matrices parent-enfant et les indices effectivement dessinés. Le détecteur parcourt nœuds, meshes et matériaux, puis rapproche les sommets ISO des placements de même famille à 0,75 m et des boîtes orientées. Une continuité longitudinale de 0,95 m propose des rangées de pneus. Chaque segment candidat a sa face, sa course et sa butée estimée. Les associations par nom ou distance restent des propositions jusqu’à une correction explicite vérifiée géométriquement. Exemple d’ambiguïté concrète, le matériau `MI_cone.001` apparaît aussi sur des tribunes.

L’inventaire détaille 311 primitives candidates (225 à plusieurs composantes), 56 529 placements, 2 587 boîtes et 523 hypothèses de segment. Parmi les placements retenus, 10 022 n’ont aucun sommet candidat de leur famille dans le rayon de recherche et 45 582 ont plusieurs correspondances GLB ou physiques. Les liens source y figurent dans les deux sens. La liste active comprend quatre objets.

Modifier les décisions d’auteur dans [sebring_physics.json](../../../tools/content/trackside/lots/sebring_physics.json). Le générateur lit ce fichier à chaque exécution. `add` crée un candidat nommé à partir d’une source vérifiable (y compris un placement précédemment ignoré, avec sa famille). `exclude` retire un candidat de l’activation. `reclassify` change sa famille. `link` fournit son ID persistant, son profil, l’empreinte de source attendue, les témoins GLB ou l’ancrage requis et la raison du choix. Les exclusions s’appliquent avant la matérialisation des liens. Les géométries incompatibles, les doublons et les revendications concurrentes sont écartés avec diagnostic.

Deux régénérations indépendantes ont produit les mêmes SHA-256, `2be3a4e54d2e05e0a3a74172f16298b3ca94fd387db32dfb9a8db6effc2b2c7b` pour l’inventaire et `f0b13d4016f151a0698e3a1bd10051f3362955039be3bf228e6d7580d41f93fe` pour le manifeste. Le fichier des corrections garde son empreinte `cb02226b65291d2b123654b5261c2890f2ab62b376583047fc974f587855e2b4`. Le contrôle ciblé rejoue aussi l’ajout, le reclassement, la liaison et l’exclusion d’un panneau et vérifie le repli en cas de signature périmée, profil invalide ou double revendication.
