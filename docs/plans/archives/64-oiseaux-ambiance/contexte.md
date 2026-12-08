# Chantier « oiseaux-ambiance » — contexte

Conception du plan (rédigé le 2026-12-06). Jamais lu par un prompt.

## Fiche de cadrage

- **Symptôme** : l'environnement manque de vie.
- **Besoin** : des oiseaux crédibles (peur des voitures, se posent, repartent) à coût faible.
- **Réussi si** : scénarios `oiseaux :` verts ; 0 allocation ; hôte sous 0,2 ms CPU moyen par image (banc) ; option « Aucun » à coût nul ; essai en jeu sur Sebring : à chaque tour, des groupes visibles au bord de piste s'envolent devant la voiture puis reviennent, rapaces au loin.
- **Réponses de l'utilisateur** : solution B ; Sebring d'abord, généralisation après son essai ; Godot et Unreal ; modèles Blender par script ; densité « vivant mais crédible » (15 à 20 groupes, 200 à 300 oiseaux) ; performance d'abord ; réaction aux IA ; réglage au launcher ; même scène au rejeu ; **oiseaux totalement désactivables** ; plan parallélisé au maximum.
- **Hors périmètre** : son (aucune banque FMOD générable par script), choc oiseau/voiture, autre faune, public, déplacement d'autres traitements vers un thread.

## Faits établis

- Frontière (état du 2026-12-07, après les plans 68 à 83) : contrat dans `RacingGame.Host.Contract` seul (données sans logique, `RG1005` ; `[NativeExport]` sur chaque membre d'interface, `RG1003` ; en-têtes vérifiés, `RG1004`/`RG0004`) ; donnée par image dans `FrameView`, tableau variable par `IHostBuffers` ; `FrameView.CurrentVersion` = 15, `RG_API_VERSION` = 20 ; « champs consommés » vérifié pour Godot et pour Unreal (tables vides, exception transitoire seulement avec `[plan NN-…]`) ; client de référence : chaque feuille rattachée à un besoin.
- Présentation par publieurs `IFramePublisher` (plan 68/72), une boucle ordonnée dans `GameHost.Tick` ; données statiques par la description de scène (`StageSceneInfo`, JSON de `rg_content_describe_stage`), fichiers de contenu lus par `Frontend` seul ; constantes de règle des deux clients dans `PresentationConstants`.
- Vent publié par l'hôte (plan 63 fusionné) : `WindModel.Evaluate(t)`, fonction du temps simulé.
- Plans 81 (particules) et 82 (réglages graphiques) rédigés, non exécutés : ils incrémentent aussi les versions et touchent `GameHost.Tick`, `EffectsPublisher`, `OptionCatalog.Render.cs`.
- Sebring : `terrain.bin`, `route.json` (repère physique), `vegetation.json` (repère Godot), `trackside.json`, `obstacles.json`.
- Banques FMOD : FMOD Studio à la main seulement.
- Aucune instrumentation globale du temps du thread principal.

## Options

- A, décor en shader : coût nul, ni peur ni pose. Écartée.
- **B, groupes à états, trajectoires analytiques : retenue.**
- C, nuée individuelle (boids, C. Reynolds, SIGGRAPH 1987) : coûteuse, réglage long, thread dédié probable. Écartée.

## Choix de conception

- La session ne fait que prélever les voitures à 20 Hz de temps simulé (file SPSC) : mêmes entrées au rejeu, donc même scène, sans logique d'oiseaux dans le thread de simulation.
- Comportement sur le thread principal dans l'hôte (T1) ; pas de thread dédié : 20 groupes × 32 voitures par pas. La logique ne dépend que d'entrées en valeur, donc déplaçable.
- Pose = fonction pure (état du groupe, indice, temps) : pas d'intégration ni d'interpolation.
- Ailes et tête déformées d'après la géométrie (`rig.json`), sans attribut de sommet : rien à perdre à l'import Unreal.
- Détection par temps avant passage (analyse au plus proche approchement), plus un rayon proche.
- Pluie et densité fixées au début de l'essai : aucune apparition en cours de route.
- Même scène au rejeu à réglage d'oiseaux et circuit identiques.

## Pré-mortem

| « Décevant parce que… » | Parade |
|---|---|
| envol trop tôt ou trop tard pour être vu | scénario : envol entre 65 et 85 m à 55 m/s ; retouches au prompt 13 |
| on ne croise pas d'oiseaux | recette : groupes à 8–30 m de l'axe, côtés visibles ; liste par station au prompt 05 |
| oiseaux invisibles à 200 km/h | tailles réelles, espèces blanches (ibis, aigrette) à Sebring |
| peloton d'IA : oiseaux toujours en l'air | accoutumance, retour 25–45 s |
| synchronisme visible | délai, phase et trajectoire propres à chaque oiseau |
| flottants ou enterrés | contrôle de l'outil : écart au contact < 2 cm |
| le jeu rame | « Aucun » à coût nul, LOD, aucune ombre au-delà de 40 m, mesures au prompt 11 |
| axes faux sous Unreal | contrôle d'axes à l'import, prompt 08 |
| conflit avec les plans 81 et 82 | versions incrémentées depuis la valeur trouvée ; option dans son propre fichier, hors `render.` |
| règle recopiée dans un client | niveau de détail choisi par l'hôte, constantes dans `PresentationConstants`, revue de frontière au prompt 12 |

## Mise à jour du 2026-12-07 (architecture des plans 68 à 83)

Aucun prompt n'était fait ; le besoin, les options et le comportement sont inchangés. Seul le raccordement change :
- espèces, modèles et paramètres de forme publiés par la description de scène (`StageSceneInfo.Birds`, objet `birds` du JSON) au lieu de `SessionInfo.BirdSpecies` et de deux exports dédiés : l'import Unreal ne lit aucun fichier de contenu (G6) et Godot aucun nom de fichier (« client Godot sans fichier de contenu ») ;
- lecture de `species.json`, `rig.json`, `wildlife.json` dans `Frontend/Wildlife/` (seul lecteur des fichiers de scène), comportement inchangé dans `Host/Wildlife/` ;
- publication par `BirdPublisher` (`IFramePublisher`), au lieu d'un appel ajouté dans `GameHost.Tick` ;
- niveau de détail choisi par l'hôte (`BirdInstanceView.Lod`) et constantes des formules dans `PresentationConstants` : un client applique, il ne calcule pas ;
- vent branché dès le prompt 10 (plan 63 fusionné) ; scénario de vent ajouté au prompt 02 ;
- option : vue de réglage dans `Host.Contract.Launcher`, groupe `OptionCatalog.Wildlife.cs` ;
- fichiers proches de 500 lignes (`PhysicsSession.cs`, `Exports.cs`, `GameHost.cs`) : code nouveau dans des partiels.

## Suite possible

Son, choc oiseau/voiture, thread « ambiance » (seulement si les mesures du prompt 11 le justifient).
