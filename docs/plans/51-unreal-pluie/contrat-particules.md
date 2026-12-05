# Contrat — particules sans état

## Bassin (`Source/RacingGame/RacingParticlePool.h/.cpp`)

```cpp
struct FRacingParticle            // 8 flottants de données par instance
{
	FVector3f Origin;             // cm, monde
	FVector3f Velocity;           // cm/s
	float BirthTime;              // s, temps du monde (même horloge que le nœud Time du matériau : GetWorld()->GetTimeSeconds())
	float Life;                   // s
};

class FRacingParticlePool
{
public:
	void Init(UInstancedStaticMeshComponent* Ism, int32 Capacity);  // Capacity instances créées une fois, invisibles (Life = 0)
	void Emit(const FRacingParticle& P);                             // écrit l'emplacement suivant (anneau), SetCustomData sur 8 valeurs
	void Flush();                                                     // MarkRenderStateDirty une fois par image s'il y a eu des émissions
};
```

- Maillage : quad 1×1 m généré par script (`/Game/Generated/Meshes/SM_RgQuad`, `unreal.StaticMeshDescription` ou équivalent 5.8). Composant : `NumCustomDataFloats` = 8, pas de collision, pas d'ombre portée, bornes fixes de 200 m autour de l'origine du composant.
- Matériau de base `MF_RgParticle` (fonction de matériau générée) : `age = Time − BirthTime` ; visible si `0 ≤ age < Life` (sinon WPO repousse l'instance à l'origine, échelle 0) ; position `p = Origin + Velocity·age + 0,5·g·age²` avec `g = (0, 0, −980)` cm/s², amortie par la traînée `k` : `p = Origin + Velocity·(1 − e^(−k·age))/k + g·(age/k − (1 − e^(−k·age))/k²)` quand `k` > 0 ; quad orienté face caméra.
- Test `RacingGame.Particles.Ballistic` (miroir C++ `RacingParticles::Position`) : `Origin` 0, `Velocity` (1000, 0, 500), `k` = 0, `age` 0,5 s → (500, 0, 127,5) ; `k` = 2, `age` 0,5 → x = 1000·(1 − e^(−1))/2 = 316,06 à 0,01 ; z = 500·0,31606 − 980·(0,25 − 0,31606/2) = 158,03 − 90,13 = 67,90 à 0,05.

## Préréglages (nombres maximaux)

| Préréglage | Gouttes | Gerbes (toutes roues) | Brume | Émissions |
|---|---|---|---|---|
| Bas | 4 000 | 2 000 | 128 | 300 |
| Moyen | 8 000 | 4 000 | 256 | 600 |
| Haut | 16 000 | 7 000 | 512 | 1 200 |
| Ultra | 32 000 | 14 000 | 512 | 2 400 |

Posés par `RacingRender::ApplyQuality` ; relevés de `gpu_ms` au prompt 08.
