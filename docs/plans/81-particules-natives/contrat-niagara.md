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

- Voie d'alimentation : <à remplir : 1 ou 2, et pourquoi l'autre échoue>.
- Production : <à remplir : 1, 2 ou 3, preuves : commande, journal, asset rechargé et paramètres listés>.
- Écarts à ce contrat : <à remplir, ou « aucun »>.
