# Contrat — nuages volumétriques

Lu par les prompts 08 et 09. `P` = `src/clients/RacingGame.Client.Unreal`, `G` = `src/clients/RacingGame.Client.Godot`. Valeurs initiales, réglables sur planche.

## Matériaux générés (prompt 08)

- `tools/unreal/build_materials.py`, lancé par `tools/unreal/build-materials.ps1` (même forme que `import-content.ps1` : `UnrealEditor-Cmd -run=pythonscript`, lignes `RG_MATERIAL` filtrées, code de retour transmis). Il recrée chaque matériau à chaque lancement sous `/Game/Generated/Materials/`.
- Module `tools/unreal/rg_materials.py` : `create_material(name, domain)`, `add(material, cls, x, y)`, `connect(a, sortie, b, entrée)`, `connect_property(a, sortie, propriété)`, `custom(material, code, type_de_sortie, entrées)`, `finish(material)` (recompile, sauvegarde, journal `RG_MATERIAL <nom> ok` ou `RG_MATERIAL <nom> erreur : …`). Bâti sur `unreal.MaterialEditingLibrary`.
- Logique en HLSL dans `P/Shaders/*.ush`, incluse par un nœud Custom : `#include "/Project/<fichier>.ush"` puis un `return` qui appelle la fonction. Si le moteur ne résout pas `/Project`, ajouter un module `RacingGameShaders` (phase `PostConfigInit`, dépendances `Core`, `RenderCore`, `Projects`) dont `StartupModule` appelle `AddShaderSourceDirectoryMapping(TEXT("/Project"), <P>/Shaders)`.

## `M_RgCloud` (domaine Volume)

Paramètres : texture `Coverage` ; vecteur `CloudParams` = (décalage X en m, décalage Z en m, couverture 0..1, 0) ; scalaire `ExtinctionScale` = 0,04 ; vecteur `Albedo` = (1, 1, 1).

Fonction `RgCloudDensity` de `P/Shaders/RgCloud.ush`, portée de `cloud_density` (`G/Assembly/SkyShader.gdshader`, l.~86-140, constantes `DOME_*` l.~37-41), avec `P` la position monde absolue en cm et `u` l'altitude normalisée dans la couche (nœud `CloudSampleAttribute`) :

- `pg = float2(P.y, −P.x) · 0,01` (plan horizontal de Godot, en m) ;
- `profil = smoothstep(0, 0,15, u) · smoothstep(1, 0,6, u)` ;
- `cov = Coverage(uv = (pg + CloudParams.xy) / 12000)`, mip 0, adressage répété ;
- `d = saturate((cov − (1 − couverture)) / max(couverture, 0,05))` ;
- détail : le bruit `noise3` de Godot est remplacé par la texture de volume du moteur `/Engine/EngineSky/VolumetricClouds/T_NoiseShape64`, lue à `q / 600` puis à `q.zyx / 220 + (7,3 ; 2,1 ; 5,9)`, mêmes poids 0,65 et 0,35, avec `q = (pg.x + CloudParams.x, altitude en m, pg.y + CloudParams.y)` ;
- dôme et pondération finale : comme la référence.

Sorties : albédo = `Albedo` ; extinction = `densité · ExtinctionScale`.

## `FRacingCloudField` (`P/Source/RacingGame/RacingCloudField.h` et `.cpp`, prompt 09)

Portage de `G/Gameplay/CloudField.cs` (génération l.~83-115, constantes en tête de classe).

```cpp
struct FRacingCloudField
{
	static constexpr int32 Size = 1024;
	/** Perlin 5 octaves, périodique sur 1024, graine 37, fréquence 1/130, puis égalisé par rang : Size*Size octets. */
	static void Generate(TArray<uint8>& Out);
	/** Texture transitoire PF_G8, linéaire (sRGB faux), adressage répété, filtrage bilinéaire. */
	static UTexture2D* CreateTexture();
};
```

- Vent : 6 m/s, azimut 45°. Décalage `(X, Z) += (−4,24 ; +4,24) · dt` m, ramené dans `[0, 12000[`.
- Couverture : `Cover` de [contrat-environnement.md](contrat-environnement.md) (égale à `cloud_cover01` avant le prompt 10).

Test `RacingGame.Clouds.Coverage` (`P/Source/RacingGame/Tests/CloudFieldTest.cpp`, sans rendu) :

- pour `c` dans {0,2 ; 0,5 ; 0,8}, la part des octets `v` tels que `v / 255 > 1 − c` vaut `c` à 0,005 près ;
- deux appels de `Generate` rendent les mêmes octets.

## Composant et soleil (prompt 09)

| Objet | Réglages |
|---|---|
| `ARacingEnvironment::Clouds` (`UVolumetricCloudComponent`) | base de couche 1,2 km ; épaisseur 1,0 km ; distance de tracé maximale 50 km ; matériau = instance dynamique de `M_RgCloud` ; transmittance de l'atmosphère par échantillon ; `ViewSampleCountScale` et `ShadowViewSampleCountScale` selon contrat-qualite.md |
| `Sun` | ombres des nuages actives, force 1 sur les surfaces et sur l'atmosphère, étendue 20 km, échelle de résolution 2 ; ombres sur les nuages et sur l'atmosphère actives |

Par image : `CloudParams` = (décalage X, décalage Z, `Cover`, 0). Matériau introuvable : `Error` « RG_CLOUD materiau absent : lancer tools/unreal/build-materials.ps1 », composant masqué, pas de plantage.
