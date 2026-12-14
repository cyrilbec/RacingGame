# Chantier « relief des surfaces Unreal » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. Cadrage (symptôme, réussi si, options, pré-mortem) : [cadrage-relief-surfaces-unreal.md](../../etudes/cadrage-relief-surfaces-unreal.md), option C retenue, Imola hors périmètre.

## Faits établis (2026-12-14)

- Profil physique des dents : `KerbTeethField.TrySample` (`src/RacingGame.Physics/Track/KerbTeeth.cs`), cosinus relevé filtré par l'empreinte du pneu (sinc), fondu `smoothstep` d'un pas aux extrémités, couverture latérale ; ajouté à la hauteur de chaussée dans `VehicleSimulator.SurfaceProfiles.cs`. Sebring : 7 bandes, H = 8 mm, λ = 0,3 m, φ = 0, demi-largeurs 0,21 à 0,365 m ; points XY ISO 8855 en mètres.
- `kerbs.json` est interdit aux clients (`FrontiereUnrealScenarios.ForbiddenFiles`) : le profil passe par le cœur.
- Repère : ISO (x, y, z) m → Unreal (100x, −100y, 100z) cm, composition de `rg_scene.godot_position` et `import_content.to_unreal`.
- Godot : relief POM codé en dur (`SoilGround.gdshader`, `relief` 0,03 m) ; Unreal : aucun relief (POM, tessellation, WPO absents des sols).
- Plan 86 : sonde S5 négative (aucun déplacement visible, cause non établie) ; rangs 37 et 38 réservés dans `HostRenderData.cs`.
- Projet Unreal : plugin `GeometryScripting` non activé ; `ProceduralMeshComponent` activé ; `RG_API_VERSION` 27.
- `capture-track-render.ps1` : `-Views track|car`, sorties `captures/rendu-unreal/<Tag>/` (recréé à chaque run), `gpu.txt` par vue ; `-Compare` ne compare qu'à Godot, sans chiffre.

## Décisions

- 2026-12-14, utilisateur : gravier publié à 15 mm (Godot passe de 30 à 15 mm) ; plafond de surcoût +1,0 ms GPU en Haut à Sebring.
- Vibreurs : la géométrie d'origine (UV et matériau AC conservés) est subdivisée à l'import et ses sommets relevés de la hauteur brute des dents, calculée par le cœur (`KerbTeethField.SurfaceHeight`, export `rg_content_kerb_heights`). Préféré à un ruban procédural superposé : pas de recouvrement de profondeur, peinture d'origine conservée. Jumeau `<SM>_Kerb` choisi au chargement, comme les jumeaux `_Scan`.
- Hauteur brute = profil sans filtre d'empreinte (k = 1) et couverture ponctuelle (|d| ≤ W) : c'est la surface que l'empreinte filtre ; la physique reste identique au bit (méthode ajoutée, `TrySample` inchangé).
- Sols et murs : déplacement Nanite si la sonde S5 rejouée (prompt 02) est positive, sinon parallaxe (POM) ; mêmes amplitudes publiées dans les deux cas. Murs : joints de `MF_RgWallBlocks` creusés de 10 mm (nouvelle valeur, visuelle seulement ; le contrat du plan 86 donnait 0).
- Chaussée : aucune géométrie (normales des jumeaux scannés, déjà en place).
- Réglages : rang 37 `UnrealSurfaceRelief` (sols et murs), rang 38 `UnrealKerbGeometry` (vibreurs) ; forçage pour la capture par `-rgrelief=` et `-rgkerbs=`, comme `-rgfg=`.
- Godot : seul le relief des sols meubles lit la valeur publiée ; les dents des vibreurs sous Godot restent hors chantier.
- Le plan touche `KerbTeeth.cs` (méthode ajoutée) : prompt de revue avant la finalisation.
- 2026-12-14, utilisateur : plan clos sans être lancé, absorbé par le chantier « réalisme du rendu des circuits » ([cadrage-realisme-rendu-circuits.md](../../etudes/cadrage-realisme-rendu-circuits.md)). Le relief des sols et des murs y est repris dans la tranche 2 « Matière de la piste et relief » ; la branche vibreurs (géométrie des dents) est abandonnée. Les dix prompts passent à « Abandonné ».
