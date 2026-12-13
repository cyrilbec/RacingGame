#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

class AActor;
class UNiagaraComponent;

/**
 * Alimente NS_RgParticles (plan 81, contrat-niagara.md, voie 2) : les particules de l'hôte (cm, cm/s) sont rangées par genre dans des tableaux
 * utilisateur (User.<Kind>_Positions, _Velocities, _Extra) et un compte (User.<Kind>_Count) ; l'émetteur E_<Kind> en fait naître un lot par image.
 * Aucun calcul de position ni de vitesse ici.
 */
class RACINGGAME_API FRacingNiagaraFeed
{
public:
	/** Genres alimentés : Smoke à SprayJet, puis Debris (11) ; Impact (10) est secondaire du client et n'a pas d'émetteur. */
	static constexpr int32 EmitterCount = 12;
	static constexpr const TCHAR* DefaultSystemPath = TEXT("/Game/Generated/Niagara/NS_RgParticles.NS_RgParticles");
	static constexpr const TCHAR* ManualSystemPath = TEXT("/Game/RacingGame/Niagara/NS_RgParticles.NS_RgParticles");

	/** Charge le système (SystemPath nul : chemin généré, puis manuel), l'attache à Owner et pose les apparences. Absent : false et « RG_NIAGARA absent : <chemin> ». */
	bool Init(AActor& Owner, TConstArrayView<rg_particle_look> Looks, const TCHAR* SystemPath = nullptr);
	/** Positions en cm, vitesses en cm/s (repère Unreal). Sans système prêt, seuls les comptes sont tenus. */
	void Push(TConstArrayView<rg_particle_spawn> Spawns);
	bool IsReady() const { return Component.IsValid(); }
	UNiagaraComponent* GetComponent() const { return Component.Get(); }
	/** Particules du dernier lot rangées pour ce genre (0 hors 0..EmitterCount-1). */
	int32 LastPushed(int32 Kind) const { return Kind >= 0 && Kind < EmitterCount ? Counts[Kind] : 0; }   // Impact : toujours 0

private:
	TWeakObjectPtr<UNiagaraComponent> Component;
	TArray<FVector> Positions[EmitterCount];
	TArray<FVector> Velocities[EmitterCount];
	TArray<FVector2D> Extras[EmitterCount];
	int32 Counts[EmitterCount] = {};
	bool bReported = false;
};
