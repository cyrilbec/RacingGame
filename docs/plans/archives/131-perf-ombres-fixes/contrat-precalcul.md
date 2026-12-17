# Contrat — précalcul des ombres des objets fixes (Godot) et équivalent Unreal

Lu par les prompts 02, 03, 04, 05, 06. Un prompt peut ajouter une ligne aux sections « Voie retenue » et « Mode d'éclairage retenu » ; il ne renomme rien d'autre.

## Données et outil

- Cache hors Git : `content/stages/<circuit>/cache/static-shadows/` (ressources Godot), ligne `content/stages/*/cache/` dans `.gitignore`. Aucun fichier de ce dossier n'est suivi (`git ls-files` vide).
- Outil : `./tools/godot/bake-static-shadows.ps1 -Stage <id> [-SkipBuild] [-GodotPath <console Godot>]` (+ `tools/godot/bake_static_shadows.gd`), Godot avec affichage, dossier utilisateur isolé (`APPDATA` temporaire), modèle : `bake-far-height.ps1`. Sans clic ni œil. Code de retour 1 sur erreur, code Godot non nul, ligne `ERROR`/`SCRIPT ERROR` du journal, ou cache incomplet.
- Dernière ligne imprimée : `STATICSHADOWS stage=<id> voie=<V1|V2|V3> duree_s=<n> octets=<n> fichiers=<n>`.
- Soleil de la cuisson : la scène de jeu en mode « Actuel » (`SkyView.Mode == 0`), donc le soleil posé par le code du client. Aucune direction ni constante de soleil recopiée dans l'outil.
- Limites de faisabilité (prompt 02) : durée au plus 1800 s, octets au plus 268435456 (256 Mo), Sebring.

## Voies à essayer, dans l'ordre (prompt 02)

- V1 : méthode de script de cuisson de `LightmapGI` (inventaire `--doctool` et `ClassDB`).
- V2 : éditeur lancé en ligne de commande (`--editor`) avec un `EditorPlugin` temporaire qui sélectionne le nœud, déclenche l'action « Bake Lightmaps » de l'éditeur par code, attend la fin, enregistre les données, quitte. Un fichier `.import` suivi ne change qu'en dernier recours (décision et coût écrits ici).
- V3 (dernier recours, borné) : masque d'ombre du décor fixe cuit pour le sol seul, lu par les matériaux de sol ; abandon (`Bloqué`) si plus de 3 shaders de sol sont à modifier.

## Règle de validité (client Godot, prompt 04)

`Track/StaticShadows.cs` : `Create(Node3D visual)` (chemin commun à l'outil et au jeu : même nœud `LightmapGI` nommé `StaticShadows`, même parent), `TryAttach(Node3D visual, string packageDirectory)` appelé par `StageVisualLoader.Load` après `StageLook.Load` (circuit du paquet seulement), `Present(in SkyView sky)` appelé à chaque image avec la vue du ciel, sans allocation et sans travail si l'état ne change pas.

- Actif ⇔ `RenderSettingsApply.Decided(HostRenderSetting.StaticShadows) == 1` ∧ `sky.Mode == 0` ∧ données chargées et valides. Sinon le rendu est celui d'aujourd'hui (soleil temps réel, `LightmapGI` masqué).
- Données périmées (un utilisateur du `LightmapGIData` ne pointe vers aucun nœud, ou fichier illisible) : nœud retiré, une ligne `INFO ombres précalculées : données périmées`, temps réel, aucune erreur.
- Aucun nom de fichier de contenu de `ForbiddenFiles`, aucun JSON lu par le client.

## Mesures d'image (valeurs de départ, jamais élargies) — outil du prompt 03

Sebring, Haut, état sec, mêmes vues, mode « Actuel » : `static_shadows=0` (référence) contre `static_shadows=1`. Métriques de `tools/godot/compare_static_shadows.py`, vue par vue :
- `ecart_luminance` (moyenne de |ΔL|, L sur 0 à 255) au plus 12.
- `iou_ombres` (intersection sur union des masques L < 0,6 × P90 de L de leur image) au moins 0,5 ; `rapport_surface_ombres` (surface précalculée / surface référence) entre 0,65 et 1,35.
- Voiture (vue où elle est visible) : `rapport_voiture` (luminance moyenne du rectangle projeté de la voiture, précalculé / référence) entre 0,85 et 1,15 ; `rapport_sous_voiture` (même rectangle décalé vers le bas de 25 % de sa hauteur) entre 0,7 et 1,4 ; **`rapport_ombre_voiture` au moins 0,6 (borne bloquante)** : part de l'assombrissement de la bande de sol d'ombre de la voiture que la capture précalculée garde (prompt 08), sur la vue `poursuite`. Bande d'ombre : sol du flanc opposé au soleil, moitié de flanc proche de la caméra, hors dessous du châssis, largeur = hauteur de la voiture × composante latérale / verticale du soleil ; bande témoin de même largeur juste au-delà (quadrilatères `<vue>:ombre` et `<vue>:lumiere` de `rects.json`). Profondeur = luminance moyenne du témoin moins celle de la bande d'ombre (pixels de carrosserie écartés) ; rapport = (profondeur test − profondeur sans) / (profondeur référence − profondeur sans), où « sans » est une capture des réglages de la référence avec la voiture sans ombre du soleil (`-NoCarShadow`), qui retire l'occlusion ambiante et le dégradé du sol. Mesuré à 0,98-1,04 avec l'ombre de la voiture, −0,01 sans (3e dossier de `compare_static_shadows.py` obligatoire, sinon n/a). L'ombre portée dynamique des voitures au sol doit subsister ; hors borne : la voie ne passe pas, aucune perte n'est acceptée.

## Gain (prompt 06, `exclusif machine`)

`perf-ablation.ps1 -MainThread -Seconds 30` seul, Sebring, cockpit, 3440x1440, Haut, `-Set "static_shadows=0"` puis `-Set "static_shadows=1"` (cache présent) : médiane de l'image au plus celle de `static_shadows=0` moins 0,5 ms. Sinon `Bloqué (échec : gain insuffisant)`, chiffres consignés.

## Unreal (prompt 05)

`StaticShadows` décidé 1 : `r.Shadow.Virtual.Cache.StaticSeparate` = 1 (cache statique séparé des ombres virtuelles) ; 0 : valeur 0. Décor de spéciale en mobilité `Static` à l'import si le script d'import ne le fait pas déjà. Test `-nullrhi` : valeur posée dans la variable console. Mesure avant/après : essai final.

## Voie retenue (écrite par le prompt 02)

- Voie : V2 (V1 impossible : ni `LightmapGI` ni `LightmapGIData` n'exposent de méthode de cuisson, `--doctool` et `ClassDB` ; V3 non essayée). Éditeur Godot fenêtré (`--editor`), plugin temporaire `tools/godot/editor_plugin/` qui appuie par code sur le bouton « Bake Lightmaps » ; il est activé le temps de la cuisson par une ligne temporaire de `project.godot` (restauré octet pour octet, copie du plugin sous `addons/_bake_static_shadows` supprimée) : aucun `.import` suivi modifié. Session de mesure : Bureau à distance (`>rdp-tcp#0`), GPU utilisé.
- Commande : `./tools/godot/bake-static-shadows.ps1 -Stage <id> [-SkipBuild] [-TexelSize 1.0]` (phase 1 dans le jeu, `bake_static_shadows.gd` ; phase 2 éditeur). Sebring : `STATICSHADOWS stage=sebring voie=V2 duree_s=100 octets=254093601 fichiers=4` (cuisson seule 22 à 50 s selon la charge), aucun `ERROR`, cache non suivi.
- UV de lumière : `ArrayMesh.lightmap_unwrap(échelle du nœud, 1.0 m)` à la cuisson (513 maillages sans UV2, 3,6 M triangles, 32 à 45 s), sans toucher `sebring.glb.import`. Les 287 maillages qui portent déjà des UV2 (route, bordures : coordonnées de route lues par les shaders) ne sont pas cuits ni dans le cache : ils ne reçoivent pas les ombres précalculées. Matériaux retirés des surfaces du cache (le jeu garde les siens).
- Soleil : copie du `Sun` du jeu (mode « Actuel »), `light_bake_mode` DYNAMIC (le masque d'ombre l'exige ; STATIC ignore le masque). `StaticShadows.Create(visual)` : `LightmapGI` `StaticShadows`, enfant direct du décor, qualité basse, 1 rebond, sans ciel ni sonde, `shadowmask_mode` Overlay, texture 4096 max.
- Fichiers de `content/stages/<id>/cache/static-shadows/` : `scene.scn` (253 Mo : décor aplati `Stage` > maillages à UV2 sans matériaux, `Sun`, `Stage/StaticShadows`), `lightmap.lmbake` (40 Ko : 513 utilisateurs, chemins relatifs `../<maillage>` sous le décor), `lightmap.exr` (0,75 Mo, 3 couches) et son `.import`. Marge sous 256 Mo : 14 Mo ; un circuit plus dense dépasse la borne (texel plus grand ou moins de maillages).
- Chargement (prompt 04) : instancier `scene.scn` (ou en lire les maillages) ; pour chaque `MeshInstance3D` de `Stage`, affecter son maillage au nœud de même chemin du décor du jeu en recopiant les matériaux de surface de l'ancien maillage (`SurfaceSetMaterial`) ; `StaticShadows.Create(visual)` puis `LightData = ResourceLoader.Load<LightmapGIData>(…/lightmap.lmbake)`. Mesuré : `scene.scn` s'instancie avec 513/513 chemins résolus sous `Stage`. Le dossier est lu à travers la jonction `res://stages/<id>/cache/…`.
- Piège relevé : fermer la scène (`close_scene`) avant de quitter l'éditeur, sinon une `ERROR` (`get_node` en chemin absolu) est journalisée à l'arrêt ; `--audio-driver Dummy` évite une `ERROR` WASAPI intermittente.

## Mode d'éclairage retenu (écrit par le prompt 04)

Retenu : D2 (D1 non essayé). Objets fixes cuits en ombres précalculées (`LightmapGI` + masque d'ombre en superposition) ; soleil dynamique conservé, `shadow_caster_mask` = tous les calques sauf `StaticShadows.DecorLayer` (calque 14, que prennent les maillages cuits à la place du calque 1) et `GroundLayer` (que porte tout le décor) : voitures, végétation, bord de piste, route et drapeaux continuent de projeter en temps réel. Un maillage vidé ou remplacé par le chargeur quitte les données (134 sur 513 à Sebring : 81 % des triangles projetant l'ombre sont les piles de pneus dynamiques `TracksideField/DynamicTyres`, non cuites).

Rapports mesurés (Sebring, sec, Haut, `static_shadows=1` contre `=0`, 1920x1080, session RDP) : toutes vues (`static-d2a` contre `static-ref`) dans les bornes sauf `poursuite`, dont la pose varie d'une capture à l'autre (écart 23,7 entre deux captures à `static_shadows=0`) ; `poursuite` contre une référence de la même série (`static-ref2` contre `static-d2b`) : `ecart_luminance` 8,36, `iou_ombres` 0,88, `rapport_surface_ombres` 0,99, `rapport_voiture` 1,02, `rapport_sous_voiture` 1,02, `rapport_ombre_voiture` 0,98 ; autres vues voiture : `rapport_voiture` 0,89 à 0,97, `rapport_sous_voiture` 0,82 à 0,97. Pire vue : `vitesse` 11,6 (borne 12), `aerien` IoU 0,75. Sans ombre dynamique de voiture (voitures retirées du masque du soleil) : `rapport_ombre_voiture` 0,96, soit non discriminant (l'ombre de la voiture est visible à l'œil mais faible : la mesure ne la sépare pas). Gain mesuré à 1920x1080 (`perf-ablation.ps1 -MainThread`, 20 s) : 10,37 ms contre 10,40 ms, aucun gain.

Correctif de mesure (prompt 08) : « 81 % des triangles qui projettent l'ombre sont les piles de pneus » comptait les maillages complets de tous les nœuds à portée de visibilité, sans masque de projection ni distance d'ombre (150 m au préréglage Haut) ; en vue cockpit, les projeteurs réels du soleil sont 1 708 k triangles dont 87 k de piles de pneus (5 %), le reste étant le décor non cuit (803 k), la voiture (475 k) et des objets divers. Couper les ombres des pneus change 0 à 20 k triangles et 0,0 ms ; le soleil entier coûte 0,87 ms de GPU, et les calques cuits en retirent 1 750 k triangles pour 0,06 ms.
