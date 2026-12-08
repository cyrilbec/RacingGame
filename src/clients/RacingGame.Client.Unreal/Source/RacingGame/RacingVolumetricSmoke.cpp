#include "RacingGameStrict.h"
#include "RacingVolumetricSmoke.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSettings.h"
#include "NiagaraComponent.h"
#include "NiagaraEmitterHandle.h"
#include "NiagaraSystem.h"
#include "NiagaraVolumeRendererProperties.h"

namespace RacingRender
{
	int32 VolumetricSmoke()
	{
		const int32 Value = Setting(RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES);
		if (Value >= 0) return Value > 0 ? 1 : 0;
		static const int32 ByQuality[] = { 0, 0, 1, 1 };
		return ByQuality[FMath::Clamp(CurrentQuality(), 0, 3)];
	}

	void ApplyVolumetricSmoke(int32 Value)
	{
		const int32 V = Value >= 0 ? (Value > 0 ? 1 : 0) : VolumetricSmoke();
		// Sonde S2 : volumes hétérogènes actifs par défaut ; ombres propres du volume (profondeur de la fumée) seulement en mode volumes.
		SetCVar(TEXT("r.HeterogeneousVolumes"), float(V));
		SetCVar(TEXT("r.HeterogeneousVolumes.Shadows"), float(V));
	}

	int32 PrepareVolumetricSmoke(UNiagaraSystem& System)
	{
		int32 Count = 0;
		bool bChanged = false;
		for (const FNiagaraEmitterHandle& Handle : System.GetEmitterHandles())
		{
			const FVersionedNiagaraEmitterData* Data = Handle.GetEmitterData();
			if (!Data) continue;
			for (UNiagaraRendererProperties* Props : Data->GetRenderers())
			{
				UNiagaraVolumeRendererProperties* Volume = Cast<UNiagaraVolumeRendererProperties>(Props);
				if (!Volume) continue;
				++Count;
				if (Volume->SourceMode == ENiagaraRendererSourceDataMode::Particles) continue;
				Volume->SourceMode = ENiagaraRendererSourceDataMode::Particles;
				Volume->UpdateSourceModeDerivates(Volume->SourceMode);
				bChanged = true;
			}
		}
		// Accesseurs des attributs de particule (position, rotation, taille du volume) repris des données compilées ; système encore
		// en compilation (éditeur) : la fin de compilation s'en charge avec le mode déjà posé.
		if (bChanged && System.IsReadyToRun()) System.CacheFromCompiledData();
		return Count;
	}

	void ApplyVolumetricSmokeTo(UNiagaraComponent& Component)
	{
		const bool bVolumes = VolumetricSmoke() > 0;
		Component.SetVariableBool(FName(TEXT("User.VolumetricSmoke")), bVolumes);
		Component.SetVariableBool(FName(TEXT("User.SpriteSmoke")), !bVolumes);
	}
}
