# Expérience sur les objets de bord de piste

Sur le montage frontal de Sebring à 35 m/s, la couche amortissante porte le temps de freinage de 90 à 10 % de la vitesse initiale à 37 ms. Le mur rigide franchit les deux seuils dans le même pas de 1 ms. À 90 m/s, la couche atteint sa butée et le pic de décélération remonte à 45 288 m/s². Un plot partagé reçoit les impulsions de deux voitures dans le même pas, puis peut s’endormir et être réveillé. Les résultats portent sur des géométries et des coefficients synthétiques.

## Inventaire en lecture seule

Depuis la racine, `python -I docs/plans/104-objets-bord-piste/inventaire.py` donne tous les comptes par fichier et par type, les champs présents et les absences. Il parcourt uniquement les répertoires immédiats de `content/stages` et leurs JSON. Les nombres de pneus comptent des instances visuelles individuelles. Le nombre de barrières formées par ces pneus reste inconnu.

| Instance ou source | Daytona | Long Beach | Road Atlanta | Sebring |
|---|---:|---:|---:|---:|
| Pneus `tyre` | 3 824 | 20 260 | 28 093 | 45 388 |
| Plots ou cônes identifiés | 0 | 0 | 0 | 0 |
| Panneaux de freinage 100 / 200 / 300 | 0 / 0 / 0 | 0 / 0 / 0 | 2 / 2 / 2 | 4 / 3 / 3 |
| Rails / poteaux Armco / poteaux de clôture | 336 / 431 / 1 675 | 0 / 0 / 0 | 0 / 0 / 0 | 8 660 / 1 258 / 1 183 |
| Poteaux urbains / feux / lampadaires / bornes incendie | 0 / 0 / 0 / 0 | 3 087 / 75 / 59 / 36 | 0 / 0 / 0 / 0 | 0 / 0 / 0 / 0 |
| Chaises / tables / barbecues | 276 / 89 / 55 | 142 / 50 / 22 | 194 / 64 / 22 | 143 / 41 / 32 |
| Total `trackside.json` / `dressing.json` | 6 266 / 4 189 | 23 517 / 3 823 | 28 093 / 1 686 | 56 489 / 934 |
| Boîtes orientées dans `obstacles.json` | 1 558 | 21 979 | 1 308 | 2 587 |

Le dossier `imola_2024` n’a ni manifeste de circuit ni fichiers JSON de placement ou de collision. Pour les quatre circuits chargeables, chaque boîte fournit son centre, trois axes et ses demi-dimensions en repère physique. Les quatre manifestes omettent `scenery`. Les instances de décor portent un nom d’asset, une pose, une échelle et une teinte. Aucun de ces fichiers ne relie une instance visuelle à une boîte par identifiant ni ne décrit une masse ou un matériau de contact. L’association entre les 97 565 pneus et les 27 432 boîtes reste non résolue sur les quatre circuits. Un panneau de freinage ou une chaise comptés ici auraient également besoin d’une décision de conception avant de devenir mobiles.

## Montage et reproduction

La Porsche `2024_porsche_992_gt3_r` utilise le terrain importé de Sebring. Toute la simulation expérimentale réside dans le projet headless, en coordonnées monde ISO 8855 et en unités SI. Le drapeau `RG_TRACKSIDE_STUDY` doit être activé pour inscrire les contrôles.

```powershell
$env:RG_ONLY = 'étude bord de piste'
$env:RG_TRACKSIDE_STUDY = 'reference'
dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles
$env:RG_TRACKSIDE_STUDY = '1'
dotnet run --no-build --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles
dotnet run --no-build --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles --bench
Remove-Item Env:RG_TRACKSIDE_STUDY, Env:RG_ONLY
```

Le premier appel reproduit le témoin négatif. Les six scénarios ont échoué avant l’implémentation et échouent de nouveau en mode `reference`. Seule la butée répond, les freinages durent un pas et le plot ne reçoit aucune impulsion. Les six passent en mode `1`. Le sélecteur de diff propose `complet` pour `Program.cs` et ne fournit aucun fragment plus précis. La validation complète relève du prompt 02.

### Barrière fixe

Une sphère de châssis de rayon 0,10 m centrée au centre de masse sert de sonde. À chaque essai, la voiture part 2 m au-dessus du départ, à 0,12 m de la face avant et à la vitesse indiquée vers +X. Les roues restent en l’air pendant les 300 ms mesurées à 1 000 Hz. Le mur est une boîte de 4 cm d’épaisseur traitée par `StageCollisionQuery` et le balayage de `AdvanceChassis`. Le prototype conserve ce solveur pour une butée reculée de 0,85 m. Devant elle, une couche fixe de 6 m de large sur 4 m de haut applique la force normale de compression `max(0, k × enfoncement + c × vitesse entrante)`. L’intégration du premier pas de contact tient compte de la fraction de pas passée dans la couche. Les valeurs d’essai sont 50 000 N/m et 72 000 N·s/m.

| Entrée et contact | Pic par pas (m/s²) | 90–10 % (ms) | Rebond max (m/s) | Enfoncement max (m) | Perte d’énergie axiale (J) |
|---|---:|---:|---:|---:|---:|
| 5 m/s, mur | 5 599 | 0 | 0,600 | 0,0000 | 15 807 |
| 5 m/s, pneus | 280 | 37 | 0,054 | 0,0806 | 16 036 |
| 35 m/s, mur | 39 196 | 0 | 4,200 | 0,0000 | 774 522 |
| 35 m/s, pneus | 1 902 | 37 | 0,375 | 0,5640 | 785 747 |
| 90 m/s, mur | 100 792 | 0 | 10,801 | 0,0000 | 5 121 309 |
| 90 m/s, pneus | 45 288 | 12 | 4,604 | 0,8484 | 5 182 550 |

Chaque paire d’essais exige une pose identique en fin d’essai, une perte d’énergie axiale positive, un pic et un rebond inférieurs au mur, un freinage 90–10 % plus long et une profondeur au plus égale à la course augmentée de 2 mm. À 90 m/s, le test exige aussi d’approcher la butée à 1 cm et d’avoir perdu au moins 10 % de la vitesse d’entrée. La vitesse maximale échantillonnée à l’approche de la butée atteint 43,14 m/s. La perte d’énergie est calculée par `m × (v₀² − v_rebond²) / 2` et inclut les autres efforts longitudinaux du véhicule. Les pics dépendent du pas et de la sonde.

### Plot commun

Le plot de masse 5 kg et de rayon 0,12 m glisse horizontalement, avec une décélération constante de 4 m/s² et une restitution de 0,08. Sa position initiale est celle du départ. Le joueur, puis l’adversaire éventuel, soumettent leurs sphères au test de proximité et de balayage relatif. L’impulsion utilise la masse effective de la voiture au point de contact et la masse du plot. Le corps de la voiture reçoit l’impulsion opposée via `IChassisCollisionBody`. Une seule intégration de la position du plot suit ces contacts. L’index du plot reste stable au repos et après réveil. Un plot endormi conserve sa géométrie accessible à la détection et saute l’intégration du mouvement.

| Essai à 1 000 Hz | Entrée et critère | Mesure |
|---|---|---|
| Repos et réveil | Une voiture entre à 5 m/s. Après trois pas, on l’écarte, on attend le repos en moins de 2,5 s puis on contrôle 100 pas sans dérive. Replacer la voiture à 2 mm de la surface déplacée et frapper à nouveau doit augmenter le compteur de contacts du même plot. | 5,367 m/s après chacun des deux chocs. Arrêt à 3,617 m après 1 342 ms d’attente. Écart maximal des impulsions opposées 0,00002 N·s, pour un critère inférieur à 0,01 N·s. |
| Deux voitures | Une voiture de chaque côté à 2 mm, vitesses +5 et −5 m/s. Dès le premier pas d’impact, les deux voitures doivent toucher sans contact entre elles. La seconde doit lire la vitesse positive produite par la première et l’inverser. | Un contact par voiture. La seconde lit +5,379 m/s et le plot finit à −5,783 m/s. Écart maximal 0,00016 N·s. |
| Réinitialisation | Après un choc, `PhysicsSession.Reset` rétablit position initiale, vitesse nulle, compteur nul et sommeil. Un pas sans commande prépare la masse effective. Trois pas après la même frappe, position, vitesse et compteur doivent être identiques au premier essai. | Tentatives 1 et 2 identiques au bit pour ces grandeurs. |

Le montage utilise une source de commandes dédiée pour appeler le modèle une fois, sur le thread de session, juste avant le pas des voitures. Les impulsions en attente participent à la vitesse relative lue par la voiture suivante. L’ordre joueur puis adversaire est donc observable. Le banc de réalisation devra décider comment traiter plusieurs impacts simultanés. Le prototype limite le mouvement du plot au plan horizontal et ignore rotation, basculement, collisions entre plots et contact avec les autres solides. La prise de contact prédite pendant le pas produit une impulsion avant l’avancement complet de la voiture.

## Banc de cadence et de coût

Windows NT 10.0.26300, AMD Ryzen 7 5700X (8 cœurs, 16 processeurs logiques), SDK .NET 10.0.405, Release. La machine était disponible pour le banc. Aucun autre travail lancé pendant la mesure séquentielle. Trois sondes CPU machine juste avant la série finale ont donné 1,33 %, 0,51 %, 3,02 %. Chaque contrôle utilise son propre processus. Les six mesures de référence sur la boucle existante ont aussi été exécutées avant l’écriture du modèle (24,45 à 35,52 µs/pas, aucun avertissement).

La boucle temps réel du dépôt pilote une Porsche avec ses sphères de série, les commandes au neutre et les obstacles ordinaires de Sebring. Pour 1 ou 32 plots les positions initiales sont décalées de `(3 + 0,4 × index ; 2 ; 0)` m de la voiture. La référence garde ces placements sans simulation. Dans le prototype, tous ces plots partent à 25 m/s vers +X et sont encore actifs à la fin de la fenêtre. La dernière fenêtre complète après 3,2 s inclut intégration et recherche des contacts de proximité pendant que les plots s’éloignent de la voiture immobile. Pour 0, la scène ne contient aucun plot. Le temps par pas est le temps moyen du lot divisé par son nombre de pas (deux à 2 000 Hz).

| Hz | Plots | Référence (µs/pas) | Prototype (µs/pas) | Max du lot réf. / proto. (ms) |
|---:|---:|---:|---:|---:|
| 1 000 | 0 | 27,49 | 32,64 | 0,070 / 0,071 |
| 1 000 | 1 | 29,16 | 27,76 | 0,070 / 0,070 |
| 1 000 | 32 | 31,61 | 30,27 | 0,069 / 0,059 |
| 2 000 | 0 | 26,40 | 25,75 | 0,109 / 0,130 |
| 2 000 | 1 | 25,00 | 26,27 | 0,105 / 0,103 |
| 2 000 | 32 | 25,29 | 26,38 | 0,122 / 0,104 |

Dans les douze fenêtres, la fréquence affichée vaut respectivement 1 000,0 ou 2 000,0 Hz, le p99 du retard 0,1 ms, les abandons et allocations 0. À 1 000 Hz, le banc exige un p99 ≤ 1 ms et zéro allocation. À 2 000 Hz, il exige entre 1 990 et 2 010 pas/s. Chaque taux doit tenir sans abandon de lot. Les résultats varient entre fenêtres. Ces mesures n’établissent pas de plafond de plots actifs.

Deux contrôles du même banc chronomètrent séparément le choc frontal à 35 m/s, montage à une sphère. Chaque lecture couvre uniquement `PhysicsSession.Advance` sur les 50 premières millisecondes simulées. Après deux fenêtres d’échauffement par variante, on prend la médiane de neuf essais mur/pneus d’ordre alterné. À 1 000 Hz, le mur a pris 76,84 µs/pas et les pneus 78,33. À 2 000 Hz, ces valeurs atteignent 26,72 et 24,48 µs/pas. Ces mesures incluent le solveur entier et la durée d’impact diffère entre modèles. Le banc de coût n’a pas de seuil propre à cette expérience. Les quatorze contrôles de la série finale passent sans AVERT ni FAIL.

## Décision de conception à prendre

Faut-il décrire dans chaque circuit des segments de barrière avec une face d’entrée, une butée et une course mesurée, ainsi que des objets mobiles à identifiant persistant ? Le prototype montre un gain mesurable sur le freinage frontal et l’intérêt d’un état commun. Avant de choisir la loi de contact, il manque des mesures de force/course et de rebond sur une barrière identifiée, des essais de biais et à plusieurs appuis, et une correspondance vérifiée avec les solides importés. La course de 0,85 m atteint déjà sa limite à 90 m/s sur ce montage.

Pour les objets mobiles, il manque les formes, masses, hauteurs, coefficients au sol et charges de contact observées sur un vrai circuit. La conservation de la géométrie au repos impose une recherche des objets réveillables. L’essai utilise un parcours linéaire et des identités locales. Il reste à mesurer une indexation spatiale sous impacts rapprochés, l’effet de l’ordre des voitures, la sauvegarde/relecture et la publication des poses aux clients. `TracksideInfo` ne publie actuellement ni identifiant mobile ni pose dynamique. Le rendu Godot et Unreal utilise les placements statiques et Unreal désactive la collision des instances.
