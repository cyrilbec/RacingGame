# Chantier « particules-natives » — index

Orchestrateur : Haiku, thinking low

Objectif : l'hôte publie chaque particule (genre, position, vitesse) et leurs apparences par le contrat commun ; Godot les émet par `GpuParticles3D`, Unreal par Niagara. Fumée, vapeur, poussière, grains, nappes, mottes, herbe arrachée, gerbes de proue et de jet.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 81-particules-natives

## Règles communes

- Branche `feature/particules-natives`, partie de `campagne/clients-68-72` ; le plan 82 (réglages graphiques) s'exécute après : aucune interface du launcher, ne pas toucher `RacingRenderQuality.cpp`.
- Placement des particules : dans l'hôte seul (`ParticlePublisher`) ; un client n'en calcule ni position ni vitesse. Teinte des sols et tirages purement visuels (rotation, nuance, à partir de `Seed`) : au client.
- Unreal : rien sous `Content/` n'est commité, sauf verdict « manuel » du prompt 01 (`contrat-niagara.md`) ; ne pas lancer la suite headless pendant un import Unreal.
- Validation : exception à `AGENTS.md` ; ce plan : `RG_ONLY` à chaque prompt (et scripts Unreal ou Godot nommés), suite headless complète aux prompts 04, 08, 10 ; Godot, Unreal et banc au dernier.

## Contrats figés

- [contrat-particules.md](contrat-particules.md) : types `ParticleSpawnView`, `ParticleLookView`, membres d'interface, API C.
- [contrat-placement.md](contrat-placement.md) : `ParticlePublisher`, repère, générateur, formules de placement (pneus, gerbes).
- [contrat-apparences.md](contrat-apparences.md) : table initiale des apparences par genre.
- [contrat-niagara.md](contrat-niagara.md) : ressources Niagara, voie d'alimentation, voies de production, verdict de la sonde.
- [contrat-reglages-82.md](contrat-reglages-82.md) : réglages de particules que le plan 82 exposera.

## Acquis

- Prompt 01 : verdict = alimentation voie 2 (tableaux utilisateur + compte) et production voie 2 (module éditeur C++ `RacingGameEditor` + commandlet `RgBuildNiagara`) ; le Python d'éditeur ne peut ni ajouter émetteur, module ni paramètre utilisateur.
- Prompt 01 : émetteur `SpawnPerFrame` (Spawn Count lié à `User.*_Count`) + module SetParameters `Particles.Position` = `SelectPositionFromArray` ; avancer par `AdvanceSimulation` et tester sans `-nullrhi` (pas par `test.ps1`).
- Prompt 01 : pièges — tableau Data Interface par `GetExposedParameters().AddParameter` ; nouveau `FNiagaraExternalEditContext` après interrupteur statique ; setters de `FNiagaraExt_StackItemReference` non exportés.
- Prompt 02 : API 21, `Particles.cs`, `rg_host_particle_spawns` et `rg_host_particle_looks` ; l'hôte rend 0 tant que les prompts 03 et 04 n'ont pas branché le catalogue et le remplissage.
- Prompt 02 : tampon `HostBuffers.ParticleSpawns` (capacité 4096) avec `ParticleWriteArea` et `CommitParticles(count, dropped)` pour le prompt 04.
- Prompt 03 : 4 scénarios `particules :` (`Pneus`, `Reperes`, `Etat`, `Apparences`) échouent par contenu jusqu'au prompt 04 ; squelettes `ParticlePublisher` et `ParticleLooks.All` vides ; `HostBuffers` prend `particleCapacity` en 4e paramètre facultatif.
- Prompt 03 : mottes et nappes : élévation et cap vérifiés sur la vitesse publiée (non bruitée) ; grains : seuls boîte, nombres et ordre sont vérifiés (bruit ajouté).
- Prompt 04 : `ParticlePublisher` publie les pneus du joueur (SplitMix64 en champ, 0 allocation) ; `ParticleLooks.All` = 11 lignes ; `GameHost` appelle `Publish` après `CopyTextures`. `GameHost.Tick.cs` touché : banc à faire (dernier prompt).
- Prompt 04 : suite headless complète verte (527) ; les 4 échecs du prompt 02 (exports) corrigés ici. Exports particules dans `Exports.Particles.cs`.
- Prompt 05 : émetteurs de pneus construits depuis `IGameSession.ParticleLooks` ; `Advance` émet les particules de `Car == 0`. Écart : les angles des bouffées sont tirés par le matériau GPU (±180°), pas par `Seed` ; la boue vient du bit 1 de `Flags` (plus de seuil de mouillage client).
- Prompt 05 : `verify_tire_emissions.gd` et essai en jeu (burnout bitume, gravier, herbe ; Porsche 992, Imola) à faire au dernier prompt / par l'utilisateur.
- Prompt 06 : `NS_RgParticles` (10 émetteurs `E_<Kind>`, 15 paramètres chacun) construit par `RgBuildNiagara` ; aucun module maison ; HLSL posé sur Collision plante l'éditeur (passer par attribut `Particles.*`). Écarts : collision CPU en lancer de rayon ; `Clod` et `Turf` en sprites alignés vitesse ; spin = angle initial aléatoire. Alimentation et rendu non essayés (prompts 07, 09, sans `-nullrhi`).
- Prompt 07 : `FRacingNiagaraFeed` pousse les particules `car == 0`, genres ≤ 7, vers `User.<Kind>_*` ; bassins et `MaxTireEmissions` retirés de `ARacingTireEmissions`. Écart : `PushCabinBox` supprimé (matériaux `M_RgNiagaraPuff`/`Grain` sans masque d'habitacle : à rajouter si la fumée gêne en cockpit). `RG_NIAGARA premier lot` jamais vu avec de vraies particules.
- Prompt 07 : essai en jeu (burnout, gravier, herbe ; Porsche 992, Imola ; comparaison Godot) à faire par l'utilisateur.
- Prompt 06 : `build-materials.ps1` affiche « Failed to compile Material » sur d'anciens matériaux (`M_RgRain`, `M_RgSpray`, `M_RgTire*`) : préexistant, non traité.
- Prompt 08 : `ParticlePublisher` publie SprayBow et SprayJet pour toutes les voitures (portée 80 m) ; roues des adversaires placées par `ConfigureWheelOffsets` (formules de `VehicleSpecs.GetWheelOffset`). Scénario `Gerbes` ajouté ; suite complète 528 verte. Essai en jeu des gerbes à faire par l'utilisateur.
- Prompt 09 : Godot dessine SprayBow/SprayJet depuis `host.Buffers.ParticleSpawns` ; Unreal alimente `ARacingSpray` par `FRacingNiagaraFeed` (repli sur `BowPool`/`JetPool` si `Feed.Init` faux, non testé). Essai en jeu (pluie, flaque à 100 km/h, adversaire devant, Imola) et `verify_tire_emissions.gd` à faire ; alimentation Niagara sans `-nullrhi` à vérifier.
- Prompt 10 : garde-fou « frontière : particules » verrouillé ; repli CPU de `ARacingSpray` retiré ; `SprayView.cs` renommé `ParticleSpawns` / `ParticleLooks`. Écart : la suite headless complète n'a pas été lancée à ce prompt (requise par le plan) ; compilation Unreal et build Godot non vérifiés. Reporté au prompt 11.
- Prompt 10 : ajout de deux journaux d'échec nommant l'export `rg_host_particle_*` dans `RacingSpray.cpp`, pour que le scénario trouve le jeton (à confirmer acceptable). Restes : `RacingRender::MaxSprayParticles` mort (plan 82) ; composants Bow/Jet ISM d'`ARacingSpray` sans instances.
- Prompt 11 : finalisation sans tests (demande de l'utilisateur) ; suite headless complète, `verify-quick`, banc, build Godot et compilation Unreal non lancés. Essais en jeu et `verify_tire_emissions.gd` restent à faire.

## Prompts

- [Prompt 01 — Sonde : Niagara est-il productible par script ?](prompt-01.md) — Fait
- [Prompt 02 — Contrat et API C des particules](prompt-02.md) — Fait
- [Prompt 03 — Scénarios des particules (tests d'abord)](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — L'hôte place les particules des pneus](prompt-04.md) — Fait — dépend de 03
- [Prompt 05 — Godot : émissions des pneus depuis les particules de l'hôte](prompt-05.md) — Fait — dépend de 04 — essai en jeu
- [Prompt 06 — Unreal : production de NS_RgParticles](prompt-06.md) — Fait — dépend de 01
- [Prompt 07 — Unreal : émissions des pneus par Niagara](prompt-07.md) — Fait — dépend de 04, 06 — essai en jeu
- [Prompt 08 — L'hôte place les gerbes de proue et de jet](prompt-08.md) — Fait — dépend de 04
- [Prompt 09 — Clients : gerbes par les systèmes natifs](prompt-09.md) — Fait — dépend de 05, 07, 08 — essai en jeu
- [Prompt 10 — Garde-fou : frontière des particules](prompt-10.md) — Fait — dépend de 09
- [Prompt 11 — Finalisation](prompt-11.md) — Fait — dépend de 10
