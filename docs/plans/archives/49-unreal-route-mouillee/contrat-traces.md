# Contrat — traces de pneus

## Rubans (`Source/RacingGame/RacingSkidMarks.h/.cpp`)

```cpp
struct FRacingSkidQuad { FVector P[4]; float Alpha[2]; float U[2]; };   // P : a-gauche, a-droite, b-gauche, b-droite

namespace RacingSkid
{
	// Quad entre deux points consécutifs d'un même ruban ; faux si rubans différents ou |b − a| < 0,1 cm.
	bool MakeQuad(const rg_skid_point& A, const rg_skid_point& B, FRacingSkidQuad& Out);
}
```

`MakeQuad` : `d = B.position − A.position` ; `lat = normalize(cross(A.normal, d))` ; sommets `A.position ± lat · A.width / 2 + A.normal · 1`, puis `B.position ± lat · B.width / 2 + B.normal · 1` (cm). `Alpha` = intensités de A et B. `U` vaut 0 à gauche et 1 à droite (coordonnée en travers, comme `UV.x` de Godot).

Test `RacingGame.Road.Skid` : A = (0, 0, 0), B = (100, 0, 0), normales (0, 0, 1), largeurs 30, même ruban → sommets de A en y = ±15, z = 1, et de B en x = 100, y = ±15. Rubans différents → faux. B = A + (0,05, 0, 0) → faux.

## Acteur `ARacingSkidMarks`

- Créé à côté de `ARacingRoadSurface` (`ARacingGameMode::StartPlay`). `Tick` : `Host->TakeSkidPoints(Points)`, puis, pour chaque point, quad avec le dernier point connu de son `ribbon_id` (`TMap<uint32, rg_skid_point>`), et mise à jour du dernier point.
- Anneau de 16 blocs de 2 048 quads (comme `SkidMarkRenderer.cs` l.10) : un `UProceduralMeshComponent` à 16 sections. Le bloc courant se reconstruit (`CreateMeshSection`) au plus toutes les 0,1 s ; plein, on passe au suivant, qui est vidé.
- Couleur de sommet : alpha = intensité (0-255). UV0 = (`U`, 0).
- Journal `RG_ROAD traces …` (contrat-capture-route.md).

## Matériau `M_RgSkid` (décalque, généré par `build_materials.py`)

Portage de `src/clients/RacingGame.Client.Godot/Track/SkidMark.gdshader` : `stries = pow(abs(sin(U · 3 · π)), 12)`, `bord = smoothstep(0 ; 0,08 ; U) · (1 − smoothstep(0,92 ; 1 ; U))`, distance caméra `dist` en m (`length(WorldPosition − CameraPosition) / 100`). Opacité = `alpha_sommet · (1 − 0,18 · stries) · bord · (1 − smoothstep(150 ; 200 ; dist))`. Couleur de base 0,025, rugosité 0,7. Domaine décalque, même mode et même `TwoSided` que les matériaux de route (contrat-calque.md). Ordre de tri au-dessus des décalques de route.
