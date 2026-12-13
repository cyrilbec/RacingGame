#include "RacingGameStrict.h"
#include "RacingNiagaraFeed.h"
#include "RacingRender.h"
#include "RacingRenderSettings.h"
#include "RacingTireSmoke.h"
#include "RacingVolumetricSmoke.h"
#include "GameFramework/Actor.h"
#include "NiagaraComponent.h"
#include "NiagaraDataInterfaceArrayFunctionLibrary.h"
#include "NiagaraFunctionLibrary.h"
#include "NiagaraSystem.h"

namespace
{
	const TCHAR* const KindNames[FRacingNiagaraFeed::EmitterCount] = {
		TEXT("Smoke"), TEXT("Steam"), TEXT("Dust"), TEXT("Grain"), TEXT("Sheet"), TEXT("Clod"), TEXT("Turf"), TEXT("Shred"), TEXT("SprayBow"), TEXT("SprayJet"),
		TEXT("Impact"), TEXT("Debris") };

	FName Param(int32 Kind, const TCHAR* Suffix) { return FName(*FString::Printf(TEXT("User.%s_%s"), KindNames[Kind], Suffix)); }
	/** Impact (10) n'a pas d'émetteur : ses particules sont ignorées. Les autres genres (y compris Debris) sont alimentés. */
	constexpr int32 ImpactKind = 10;
	bool Fed(int32 Kind) { return Kind >= 0 && Kind < FRacingNiagaraFeed::EmitterCount && Kind != ImpactKind; }
	constexpr float CmPerM = 100.f;
}

bool FRacingNiagaraFeed::Init(AActor& Owner, TConstArrayView<rg_particle_look> Looks, const TCHAR* SystemPath)
{
	Component.Reset();
	const TCHAR* Paths[2] = { SystemPath ? SystemPath : DefaultSystemPath, SystemPath ? nullptr : ManualSystemPath };
	UNiagaraSystem* System = nullptr;
	for (const TCHAR* Path : Paths)
		if (Path && !System) System = LoadObject<UNiagaraSystem>(nullptr, Path, nullptr, LOAD_Quiet | LOAD_NoWarn);
	if (!System || !Owner.GetRootComponent())
	{
		UE_LOG(LogRacingRender, Log, TEXT("RG_NIAGARA absent : %s"), Paths[0]);
		return false;
	}
	RacingRender::PrepareVolumetricSmoke(*System);   // rendus de volume en mode particules, avant la création du composant
	UNiagaraComponent* Spawned = UNiagaraFunctionLibrary::SpawnSystemAttached(System, Owner.GetRootComponent(), NAME_None, FVector::ZeroVector,
		FRotator::ZeroRotator, EAttachLocation::KeepRelativeOffset, false, true, ENCPoolMethod::None, false);
	if (!Spawned)
	{
		UE_LOG(LogRacingRender, Log, TEXT("RG_NIAGARA absent : %s (composant non créé)"), Paths[0]);
		return false;
	}
	// Apparences : table de l'hôte (mètres), longueurs et vitesses en cm.
	for (int32 K = 0; K < EmitterCount && K < Looks.Num(); ++K)
	{
		if (!Fed(K)) continue;
		const rg_particle_look& L = Looks[K];
		Spawned->SetVariableFloat(Param(K, TEXT("Life")), L.lifetime_s);
		Spawned->SetVariableFloat(Param(K, TEXT("LifeRandom")), L.lifetime_randomness);
		Spawned->SetVariableFloat(Param(K, TEXT("Gravity")), L.gravity_mps2 * CmPerM);
		Spawned->SetVariableVec2(Param(K, TEXT("Damping")), FVector2D(L.damping_min, L.damping_max));
		Spawned->SetVariableFloat(Param(K, TEXT("Size")), L.base_size_m * CmPerM);
		Spawned->SetVariableVec2(Param(K, TEXT("Scale")), FVector2D(L.scale_min, L.scale_max));
		Spawned->SetVariableVec4(Param(K, TEXT("SizeCurve")), FVector4(L.size_start, L.size_mid_t, L.size_mid, L.size_end));
		Spawned->SetVariableVec2(Param(K, TEXT("Fade")), FVector2D(L.opacity_peak, L.fade));
		Spawned->SetVariableVec2(Param(K, TEXT("Shade")), FVector2D(L.shade_min, L.shade_max));
		Spawned->SetVariableVec2(Param(K, TEXT("Collision")), FVector2D(L.bounce, L.friction));
		Spawned->SetVariableLinearColor(Param(K, TEXT("Color")), FLinearColor(L.color_linear.x, L.color_linear.y, L.color_linear.z, 1.f));
		Spawned->SetVariableInt(Param(K, TEXT("Count")), 0);
	}
	// Collision en profondeur de scène des grains, plaques et mottes (0 coupée, 1 et 2 active) : réglage ParticleCollision.
	Spawned->SetVariableInt(FName(TEXT("User.ParticleCollision")), RacingRender::ParticleCollision());
	Spawned->SetVariableBool(FName(TEXT("User.ParticleCollisionOn")), RacingRender::ParticleCollision() > 0);
	RacingRender::ApplyVolumetricSmokeTo(*Spawned);   // UnrealVolumetricParticles : volumes ou sprites pour la fumée et la poussière
	if (Looks.Num() > 0) RacingRender::ApplyTireSmokeLook(*Spawned, Looks[0], RacingRender::TireSmokeOptions());
	Component = Spawned;
	bReported = false;
	return true;
}

void FRacingNiagaraFeed::Push(TConstArrayView<rg_particle_spawn> Spawns)
{
	int32 Previous[EmitterCount];
	for (int32 K = 0; K < EmitterCount; ++K)
	{
		Previous[K] = Counts[K];
		Counts[K] = 0;
		Positions[K].Reset();
		Velocities[K].Reset();
		Extras[K].Reset();
	}
	for (const rg_particle_spawn& S : Spawns)
	{
		if (!Fed(S.kind)) continue;   // car ni genre sans émetteur : aucun filtre par voiture ici
		const int32 K = S.kind;
		++Counts[K];
		Positions[K].Add(FVector(S.position.x, S.position.y, S.position.z));
		Velocities[K].Add(FVector(S.velocity.x, S.velocity.y, S.velocity.z));
		Extras[K].Add(FVector2D(S.scale, static_cast<double>(S.seed & 0xFFFFFFu) / 16777216.0));
	}
	UNiagaraComponent* Target = Component.Get();
	if (!Target) return;
	for (int32 K = 0; K < EmitterCount; ++K)
	{
		if (Counts[K] == 0)
		{
			if (Previous[K] != 0) Target->SetVariableInt(Param(K, TEXT("Count")), 0);
			continue;
		}
		UNiagaraDataInterfaceArrayFunctionLibrary::SetNiagaraArrayPosition(Target, Param(K, TEXT("Positions")), Positions[K]);
		UNiagaraDataInterfaceArrayFunctionLibrary::SetNiagaraArrayVector(Target, Param(K, TEXT("Velocities")), Velocities[K]);
		UNiagaraDataInterfaceArrayFunctionLibrary::SetNiagaraArrayVector2D(Target, Param(K, TEXT("Extra")), Extras[K]);
		Target->SetVariableInt(Param(K, TEXT("Count")), Counts[K]);
		if (!bReported)
		{
			bReported = true;
			UE_LOG(LogRacingRender, Log, TEXT("RG_NIAGARA premier lot kind=%d n=%d"), K, Counts[K]);
		}
	}
}
