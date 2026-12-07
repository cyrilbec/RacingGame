# Chantier « particules-natives » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Demande

Mots de l'utilisateur : « un premier qui permet de gérer la fumée avec Niagara, avec le système spécifique la Godot, tout en passant par l'interface, respecter la frontière commune avec les 2 moteurs, mais pouvoir utiliser le système spécifique pour gestion de la fumée et des particules ».

Besoin reformulé : l'hôte calcule seul quoi, où et combien émettre et le publie par le contrat commun (`RacingGame.Host.Contract`, API C) ; chaque client rend avec le système natif de son moteur (Niagara sous Unreal, `GpuParticles3D` sous Godot), configuré par une table d'apparences publiée elle aussi par l'hôte.

## Fiche de cadrage (étape A, tranchée sans l'utilisateur, à confirmer)

- **Symptôme** : Unreal dessine les émissions de pneus avec des particules maison (`ARacingTireEmissions`, `FRacingParticlePool` : instances et mouvement dans le matériau), sans Niagara ; il ne rend que fumée, vapeur, poussière et grains (ni nappes, ni mottes, ni herbe arrachée). Les deux clients recalculent chacun, à la main, où et à quelle vitesse lancer chaque particule (`VehicleTireEmissions.Emit` sous Godot, `ARacingTireEmissions::EmitWheel` sous Unreal, recopie avec des axes différents) : la frontière ne porte que des nombres par roue.
- **Réussi si** : (1) scénarios « particules : » verts : chaque particule publiée par l'hôte (`IHostBuffers.ParticleSpawns`, `rg_host_particle_spawns`) a un genre, une position et une vitesse dans l'enveloppe du contrat, identiques au bit d'une exécution à l'autre, et ses positions Unreal valent ses positions Godot converties (× 100, axes) ; (2) scénario « frontière : particules » vert (aucun client ne lit plus `EjectionVelocity`, `Spawns`, `SprayBowSpawns` pour placer des particules) ; (3) essai en jeu sur les deux moteurs : burnout sur bitume (fumée), sortie dans le gravier et dans l'herbe (grains, nappes, mottes, brins), passage dans une flaque sous la pluie (gerbes) : même quantité et même allure à l'œil sur Godot et Unreal, rendu Unreal par Niagara.
- **Priorité** : frontière commune d'abord, puis ressemblance entre moteurs, puis coût (le banc ne doit pas régresser), puis durée.
- **Hors périmètre** : interface du launcher (plan 82) ; pluie (`ARacingRain`, `RainParticles`) ; brume de traîne (`SprayPuffs`, déjà placée par l'hôte, rendue en instances) ; jets de fontaine (`ARacingFountain`, plan 80 : décor sans donnée de l'hôte) ; teinte des sols (`SoilPalette` de Godot, mesurée sur ses textures) ; physique des émissions (masses, `EmissionParticleBudget`, plafonds) inchangée.

### Gerbes d'eau et jets de fontaine (question de la demande)

- Gerbes de proue et de jet (`SprayBowSpawns`, `SprayJetSpawns`) : **dans le périmètre** (prompts 08-09). Même mécanisme que les pneus (nombres par roue, placement recalculé par chaque client) ; les laisser hors du plan garderait deux systèmes de particules dans Unreal.
- Jets de fontaine (`Emitter.WaterJet`, `ARacingFountain`) : **hors périmètre**. Décor statique sans donnée par image de l'hôte ; la frontière n'est pas en cause. Suite possible : système Niagara de fontaine produit par le même outillage (prompt 06), dans un plan ultérieur.

## Faits établis (2026-12-07)

- Unreal 5.8 (`RacingGame.uproject`) ; plugins : PythonScriptPlugin, EditorScriptingUtilities, Interchange, ProceduralMeshComponent ; **Niagara non activé**, absent de `RacingGame.Build.cs` ; pas de module éditeur ni de commandlet (outillage en Python, `UnrealEditor-Cmd -run=pythonscript`). `Content/` est ignoré par git : tout asset est produit par `tools/unreal/*.py` (`build-materials.ps1`, `prepare.ps1`).
- Plan 51 (archivé, `contexte.md`) : Niagara écarté car « les systèmes Niagara ne se créent pas par script texte de façon fiable (modules non éditables en Python) » ; constat non mesuré dans ce dépôt (aucune sonde). D'où le prompt 01.
- Particules Unreal : `RacingTireEmissions.cpp` (`EmitWheel` l.118, recopie de `Throw`/`Gauss` de Godot), `RacingSpray.cpp` (gerbes et brume), `RacingRain.cpp`, `RacingParticlePool.*` (anneau d'instances, 8 flottants, mouvement dans `MF_RgParticle`), `RacingFountain.cpp` (décor). Matériaux : `tools/unreal/rg_particles.py`. Plafonds par préréglage dans `RacingRenderQuality.cpp` l.40-45.
- Godot : `Vehicle/VehicleTireEmissions.cs` (`GpuParticles3D`, `ParticleProcessMaterial`, sous-émetteur d'impacts, champ de hauteur de collision), `.Grass.cs` (mottes d'herbe, brins), `Gameplay/SprayView.cs` (proue, jet, brume). Nombres de particules fixes, non liés aux préréglages.
- Hôte : `RacingGame.Host/Presentation/EffectsPublisher.cs` (`EmitWheel` l.136 : nombres par roue ; `PublishSpray` l.203), `EmissionParticleBudget.cs`. Repère : `EngineCoordinates` (`RacingGame.Frontend`), positions moteur (Unreal en cm), `EjectionVelocity` en m/s dans les axes du moteur.
- Contrat : `EffectsView` (`FrameView.Presentation.cs` l.189), tampons `IHostBuffers` (`IGameSession.cs` l.107 ; modèle `SkidPoints` / `rg_host_skid_points`, `Exports.cs` l.392), `RG_API_VERSION 20`, `FrameView.CurrentVersion 15`. Le plan n'ajoute pas de champ à `FrameView` (pas de changement de version de la vue).
- Scénarios voisins : « frontière : équivalence émissions » (`FrontierePresentationScenarios.Emissions` l.606), « émissions : … » (`TireEmissionScenarios`), `tools/godot/verify_tire_emissions.gd`, test Unreal `RacingGame.Particles.Ballistic`.

## Options

| Option | Verdict |
|---|---|
| A. Plus simple : Unreal passe à Niagara, chaque client garde son placement (nombres par roue seulement) | Écartée : la recopie du placement dans deux moteurs reste (déjà divergente : axes, nappes et mottes absentes d'Unreal) ; contraire à « passer par l'interface » |
| **B. Demande telle quelle, frontière élargie** : l'hôte publie chaque particule (genre, position, vitesse, échelle, graine) et une table d'apparences ; Godot garde `GpuParticles3D`, Unreal passe à Niagara, tous deux configurés par la table | **Retenue** |
| C. Référence du domaine (moteurs de jeu : simulation des particules côté GPU, gameplay qui n'écrit que des événements d'apparition, ex. Niagara Data Channels, doc Epic « Niagara Data Channels ») | Intégrée à B : l'hôte écrit des événements d'apparition, le moteur simule ; la voie d'alimentation exacte (Data Channel ou tableaux) est tranchée par la sonde |
| D. Hôte qui simule les particules (positions à chaque image) | Écartée : coût CPU (milliers de particules à chaque image), perd l'intérêt des systèmes natifs |

Critères éliminatoires : B respecte « Règles » (contrat sans logique : seulement des structures ; client sans calcul de présentation), ne touche ni la physique ni le FFB, identique au bit côté solveur (présentation seule).

## Pré-mortem

- Niagara non scriptable (plan 51) → prompt 01 de sonde, trois verdicts écrits dans `contrat-niagara.md` ; verdict « manuel » : recette pour l'utilisateur et repli des particules maison tant que l'asset manque (aucune régression d'affichage).
- Allure différente après le déplacement du placement dans l'hôte → algorithmes recopiés tels quels de Godot (contrat-placement), essai en jeu Godot dès le prompt 05.
- Particules invisibles sous Unreal (bornes Niagara, unités cm) → bornes fixes et journal `RG_NIAGARA` au premier lot, essai en jeu au prompt 07.
- Coût hôte (allocation, tri) → scénario sans allocation, banc au dernier prompt (hôte modifié : banc obligatoire, `AGENTS.md`).
- Dépassement de capacité les jours de grosse gerbe → capacité fixe, excédent abandonné et compté (scénario).

## Décisions (à confirmer par l'utilisateur)

1. Placement de chaque particule déplacé dans l'hôte (option B), au lieu de laisser chaque client le recalculer.
2. Gerbes de proue et de jet incluses ; fontaine, pluie, brume hors périmètre.
3. Production des assets Niagara : ordre de préférence Python d'éditeur, puis module éditeur C++ (commandlet), puis recette manuelle ; seul le verdict « manuel » demande une action de l'utilisateur et commit des `.uasset` (exception à « rien sous `Content/` n'est commité », à valider).
4. Verdict « manuel » : les particules maison restent en repli tant que l'asset manque ; verdicts scriptés : elles sont retirées pour les pneus et les gerbes (la pluie les garde).
5. Teinte des sols laissée au client (Godot `SoilPalette`) ; l'enregistrement porte la surface et les drapeaux herbe et boue.
6. Les plafonds par préréglage d'Unreal (`MaxTireEmissions`, `MaxSpray`) ne sont plus lus par les pneus et gerbes ; leur remplacement par une densité commune est confié au plan 82 (`contrat-reglages-82.md`).
7. `EffectsView.Spawns`, `Styles`, `SprayBowSpawns`, `SprayJetSpawns` et `TireEmissionView.EjectionVelocity` restent dans `FrameView` : l'hôte s'en sert lui-même (chaîne `FrameViewBuilder` → `EffectsPublisher`) et la règle « chaque champ de la vue est lu par les deux clients » (« frontière : champs consommés », sans exception hors plan) est tenue par les panneaux de diagnostic (Godot `FfbTelemetryHud`, Unreal `RacingViewReadout`) qui les affichent. Alternative écartée pour ce plan : les retirer de la vue (version 16), plus invasif (chaîne interne de l'hôte, scénario « équivalence émissions » à réécrire) ; à reprendre si l'utilisateur préfère une vue plus étroite.
8. Aucun prompt de revue (pas de physique ni de FFB) ; le banc est lancé au dernier prompt.
