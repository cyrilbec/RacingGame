# Contrat — Niagara sous Unreal

Lu par les prompts 01, 06, 07, 09. Le prompt 01 remplit « Verdict » ; les suivants suivent le verdict sans le rediscuter.

## Ressources attendues (quel que soit le verdict)

- Système `/Game/Generated/Niagara/NS_RgParticles` (verdict manuel : `/Game/RacingGame/Niagara/NS_RgParticles`) : espace monde, bornes fixes ±200 m autour du composant, simulation GPU si la voie d'alimentation le permet, sinon CPU. Un émetteur par genre publié, nommé `E_<Kind>` (`E_Smoke` … `E_SprayJet`, noms de `ParticleKind`) ; `E_Impact` facultatif (événement de collision des grains).
- Paramètres d'apparence par émetteur, posés une fois par le C++ depuis `rg_host_particle_looks` : `User.<Kind>_Life` (float), `_LifeRandom`, `_Gravity` (cm/s², +haut), `_Damping` (Vector2 min, max), `_Size` (float, cm), `_Scale` (Vector2), `_SizeCurve` (Vector4 start, midT, mid, end), `_Fade` (Vector2 pic, genre), `_Shade` (Vector2), `_Collision` (Vector2 rebond, frottement), `_Color` (LinearColor). Shape, Collision, Lit : figés dans l'émetteur (renderer sprite face caméra, sprite aligné vitesse, ou maillage `SM_RgQuad` / sphère), mode de collision : profondeur de scène.
- Matériaux : réutiliser `M_RgSpray`, `M_RgParticleDebug` ou en créer dans `rg_particles.py` (paramètres « Particle Color », « Dynamic Parameter ») ; texte seul.

## Voie d'alimentation (une image)

Interface C++ fixe, `Source/RacingGame/RacingNiagaraFeed.h/.cpp` :

```cpp
class FRacingNiagaraFeed
{
public:
    bool Init(AActor& Owner, TConstArrayView<rg_particle_look> Looks);   // charge le système ; absent : false et journal « RG_NIAGARA absent : <chemin> »
    void Push(TConstArrayView<rg_particle_spawn> Spawns);                 // positions cm, vitesses cm/s (repère Unreal, déjà converties par l'hôte)
    bool IsReady() const;
};
```

Deux voies, la sonde choisit la première qui marche : (1) Niagara Data Channel `NDC_RgParticles` (variables `Position`, `Velocity`, `Kind` int, `Scale`, `Seed` int), écrit par `UNiagaraDataChannelLibrary` ; chaque émetteur lit le canal et ne garde que son `Kind` ; (2) tableaux utilisateur `User.<Kind>_Positions`, `_Velocities`, `_Extra` (Vector2 Scale, graine/2^24) et `User.<Kind>_Count`, posés par `UNiagaraDataInterfaceArrayFunctionLibrary`, apparition par lot de `Count` à chaque image. Journal `RG_NIAGARA premier lot kind=<k> n=<n>` une fois.

## Production des ressources : ordre de préférence

1. **Python d'éditeur** (`tools/unreal/rg_niagara.py`, appelé par `build_materials.py`) : texte seul, rien d'autre à changer.
2. **Module éditeur C++** : module `RacingGameEditor` (Type Editor, dépend de `Niagara`, `NiagaraEditor`, `UnrealEd`), commandlet `URgBuildNiagaraCommandlet` qui construit le système par l'API C++ de NiagaraEditor (fonctions exportées `NIAGARAEDITOR_API`) ; lancé par `build-materials.ps1` (`-run=RgBuildNiagara`).
3. **Manuel** : recette pas à pas dans `src/clients/RacingGame.Client.Unreal/README.md` (« Niagara : création manuelle »), assets commités par exception `.gitignore` (`!Content/RacingGame/Niagara/`) ; tant que l'asset manque, les particules maison (`FRacingParticlePool`) restent le repli, choisi à `BeginPlay`.

## Verdict (prompt 01)

- Voie d'alimentation : **2** (tableaux utilisateur + compte), sans module Niagara maison. Émetteur : `SpawnPerFrame` (entrée « Spawn Count » liée à `User.<Kind>_Count`), puis module SetParameters `Particles.Position` = dynamic input `SelectPositionFromArray` (« Array Sampling Mode » = Direct Set, « Direct Array Index » = dynamic input `ReturnExecIndex`, « Position Array » liée à `User.<Kind>_Positions`, tableau `NiagaraDataInterfaceArrayPosition`). Le C++ pose `UNiagaraDataInterfaceArrayFunctionLibrary::SetNiagaraArrayPosition` + `SetVariableInt` avant chaque pas. Preuve (journal `RG_NIAGARA image …`) : 5 images à vide → 0 vivante ; lot de 5 → 5 vivantes aux positions (100,0,50) … (500,40,50) ; image à vide → 5 ; lot de 3 → 8. Voie 1 (NDC) non retenue : aucun module ni dynamic input du moteur ne lit un canal (`/Niagara` ne contient aucun asset « DataChannel » ; le lecteur est le Data Interface interne `NiagaraDataInterfaceDataChannelRead`, sans nœud ni fabrique publics) : il faudrait écrire un graphe de module à la main, non essayé ; la voie 2 n'en a pas besoin. Simulation CPU prouvée ; GPU non essayée (les tableaux Data Interface le permettent en principe).
- Production : **2** (module éditeur C++), le Python (1) ne suffit pas. Python d'éditeur (UE 5.8) : crée, duplique, sauvegarde et recharge un système (`NiagaraSystemFactoryNew`, `AssetTools.duplicate_asset` sur `/Niagara/DefaultAssets/Templates/Systems/MinimalLightweight`), mais `NiagaraSystem` n'expose ni émetteur, ni paramètre utilisateur, ni module (`add_emitter_handle`, `add_user_parameter`, `get_exposed_parameters`… absents ; `NiagaraClipboardEditorScriptingUtilities` ne crée que des entrées à coller dans une pile non exposée). Module éditeur `RacingGameEditor` (Source/RacingGameEditor, Type Editor, dépend de `Niagara`, `NiagaraEditor`, `UnrealEd`, `JsonUtilities`) + `URgBuildNiagaraCommandlet` : `UnrealEditor-Cmd RacingGame.uproject -run=RgBuildNiagara -AllowCommandletRendering -unattended` construit `/Game/Generated/Niagara/NS_RgProbe` (journal `RG_NIAGARA …`) par `UNiagaraExternalEditUtilities` (`NiagaraExternalSystemEditorUtilities.h`, 5.8, marqué expérimental) : `CreateNiagaraSystem`, `AddUserVariable`, `AddEmitter` (modèle `/Niagara/DefaultAssets/Templates/Emitters/Minimal`, un renderer sprite fourni), `AddModule`, `AddSetParametersModule`, `SetStackInputData` (valeurs locales, `Linked`, `DynamicInput`, `Enum`), `Get/SetRendererData` (JSON, clé `Material`), puis `RequestCompile` (statut `UpToDate`, sans erreur) et sauvegarde. Rechargement (`-run=RgBuildNiagara -verify`, autre processus) : les trois paramètres `User.Probe_Life`, `_Count`, `_Positions` et l'émetteur `E_Probe` (CPUSim, 1 renderer) sont listés, la chaîne du dynamic input est relue intacte. Alimentation : test d'automatisation `RacingGame.Niagara.FeedProbe`, lancé sans `-nullrhi` (`UnrealEditor-Cmd RacingGame.uproject -ExecCmds="Automation RunTests RacingGame.Niagara; Quit" -unattended -nosplash`) après `-run=RgBuildNiagara` (appelle `URgBuildNiagaraCommandlet::Feed`, ignoré sans rendu ou sans la ressource ; ne tourne donc pas dans `tools/unreal/test.ps1`, qui passe `-nullrhi`).
- Écarts à ce contrat :
  - Un tableau Data Interface n'entre pas par `AddUserVariable` (« We do not support setting data interfaces… », ni avec valeur, ni sans) : ajout direct `System->GetExposedParameters().AddParameter(Var, true)` (instance du Data Interface créée), puis relu par l'API externe comme paramètre `User.*`. Le tableau est de type Position (`NiagaraDataInterfaceArrayPosition`) : `_Positions` en Position, `_Velocities` en Vector3 (`ArrayFloat3`), `_Extra` en Vector2 (`ArrayFloat2`), indexés pareil.
  - Les setters de `FNiagaraExt_StackItemReference` (`SetModule`, `SetRenderer`…) ne sont pas exportés : écrire les champs publics (`ModuleName`, `RendererIndex`, `InputNameStack`).
  - Noms d'entrées avec espaces (« Spawn Count », « Direct Array Index »). Après le changement d'un interrupteur statique (« Array Sampling Mode », « Position Mode »), l'entrée gardée cachée n'est modifiable qu'avec un **nouveau** `FNiagaraExternalEditContext(System)` ; l'entrée « Position » d'`InitializeParticle` reste cachée, d'où le module SetParameters.
  - Le rendu d'un test Niagara exige le rendu : `-nullrhi` laisse `IsReadyToRun()` faux et aucun composant ne s'active ; en commandlet (`-run=`) le composant ne s'active pas non plus. Le test d'alimentation tourne en test d'automatisation **sans** `-nullrhi`, et avance par `UNiagaraComponent::AdvanceSimulation(1, dt)` (le `UWorld::Tick` d'un monde de test ne fait avancer l'âge qu'une fois). Lecture des particules : `FNiagaraDataSetAccessor<FNiagaraPosition>` (pas `FVector3f`), après `WaitForConcurrentTickAndFinalize(true)`.
  - Le prompt 06 doit donc lancer son test d'alimentation par une commande dédiée (sans `-nullrhi`), comme `FeedProbe`, et non par `test.ps1`.
