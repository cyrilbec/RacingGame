#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingNiagaraFeed.h"
#include "../RacingRender.h"
#include "../RacingRenderQuality.h"
#include "../RacingRenderSettings.h"
#include "../RacingVolumetricSmoke.h"
#include "NiagaraComponent.h"
#include "NiagaraEmitterHandle.h"
#include "NiagaraSystem.h"
#include "NiagaraVolumeRendererProperties.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRenderSmokeTest, "RacingGame.Render.Smoke",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

/** Fumée volumétrique (contrat-unreal.md, prompt 08) : v = 1 volumes, v = 0 sprites (paramètres utilisateur et variables console
 *  relus) ; Auto = sprites ; NS_RgParticles porte un rendu de volume sur E_Smoke et E_Dust, mis en mode particules. */
bool FRacingRenderSmokeTest::RunTest(const FString& Parameters)
{
	using namespace RacingRender;
	const int32 Quality = CurrentQuality();
	const int32 Saved = Setting(RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES);
	ApplyQuality(2, nullptr);
	UNiagaraComponent* Component = NewObject<UNiagaraComponent>();
	const FName VolumeOn(TEXT("User.VolumetricSmoke")), SpriteOn(TEXT("User.SpriteSmoke"));
	auto Read = [Component](FName Name)
	{
		const FNiagaraVariable Var(FNiagaraTypeDefinition::GetBoolDef(), Name);
		const uint8* Data = Component->GetOverrideParameters().GetParameterData(Var);
		return Data ? reinterpret_cast<const FNiagaraBool*>(Data)->GetValue() : false;
	};
	for (int32 V : { 0, 1 })
	{
		SetSetting(RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES, V);
		ApplyVolumetricSmoke(Setting(RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES));
		ApplyVolumetricSmokeTo(*Component);
		TestEqual(*FString::Printf(TEXT("v = %d : réglage effectif"), V), VolumetricSmoke(), V);
		TestEqual(*FString::Printf(TEXT("v = %d : User.VolumetricSmoke"), V), Read(VolumeOn), V == 1);
		TestEqual(*FString::Printf(TEXT("v = %d : User.SpriteSmoke"), V), Read(SpriteOn), V == 0);
		TestEqual(*FString::Printf(TEXT("v = %d : r.HeterogeneousVolumes"), V), GetCVar(TEXT("r.HeterogeneousVolumes"), -1.f), float(V));
		TestEqual(*FString::Printf(TEXT("v = %d : r.HeterogeneousVolumes.Shadows"), V), GetCVar(TEXT("r.HeterogeneousVolumes.Shadows"), -1.f), float(V));
		TestEqual(*FString::Printf(TEXT("v = %d : r.HeterogeneousVolumes.Allowed"), V), GetCVar(TEXT("r.HeterogeneousVolumes.Allowed"), -1.f), float(V));
	}
	SetSetting(RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES, -1);
	for (int32 Q = 0; Q < 4; ++Q)
	{
		ApplyQuality(Q, nullptr);
		TestEqual(*FString::Printf(TEXT("Auto, qualité %d"), Q), VolumetricSmoke(), 0);
	}

	// Système généré (build-materials.ps1) : absent, la partie système est ignorée.
	if (UNiagaraSystem* System = LoadObject<UNiagaraSystem>(nullptr, FRacingNiagaraFeed::DefaultSystemPath, nullptr, LOAD_Quiet | LOAD_NoWarn))
	{
		System->WaitForCompilationComplete(true, true);
		TestEqual(TEXT("deux rendus de volume (E_Smoke, E_Dust)"), PrepareVolumetricSmoke(*System), 2);
		for (const FNiagaraEmitterHandle& Handle : System->GetEmitterHandles())
			for (UNiagaraRendererProperties* Props : Handle.GetEmitterData()->GetRenderers())
				if (const UNiagaraVolumeRendererProperties* Volume = Cast<UNiagaraVolumeRendererProperties>(Props))
				{
					TestTrue(*FString::Printf(TEXT("%s : mode particules"), *Handle.GetName().ToString()), Volume->SourceMode == ENiagaraRendererSourceDataMode::Particles);
					TestEqual(*FString::Printf(TEXT("%s : volume activé par User.VolumetricSmoke"), *Handle.GetName().ToString()),
						Volume->RendererEnabledBinding.GetParamMapBindableVariable().GetName(), VolumeOn);
				}
		TestEqual(TEXT("idempotent"), PrepareVolumetricSmoke(*System), 2);
	}
	else
	{
		AddInfo(TEXT("NS_RgParticles absent : vérification du système ignorée"));
	}

	SetSetting(RG_HOST_RENDER_SETTING_UNREAL_VOLUMETRIC_PARTICLES, Saved);
	ApplyQuality(Quality, nullptr);
	ApplyVolumetricSmoke(Saved);
	return true;
}

#endif
