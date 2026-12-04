#include "RacingEnvironment.h"
#include "RacingHostSubsystem.h"
#include "Components/DirectionalLightComponent.h"
#include "Components/SkyAtmosphereComponent.h"
#include "Components/SkyLightComponent.h"
#include "Components/ExponentialHeightFogComponent.h"
#include "Components/PostProcessComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/SkyLight.h"
#include "Atmosphere/AtmosphericFog.h"
#include "Engine/ExponentialHeightFog.h"
#include "Engine/GameInstance.h"
#include "EngineUtils.h"
#include "RacingRender.h"
#include "RacingRenderQuality.h"
#include "rg_host.h"

ARacingEnvironment::ARacingEnvironment()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PostPhysics;

	Sun = CreateDefaultSubobject<UDirectionalLightComponent>(TEXT("Sun"));
	SetRootComponent(Sun);
	Sun->SetMobility(EComponentMobility::Movable);
	Sun->Intensity = 100000.f;
	Sun->LightSourceAngle = 0.5357f;
	Sun->SetWorldRotation(FRotator(-48.f, 214.2f, 0.f));
	Sun->SetAtmosphereSunLight(true);
	Sun->bPerPixelAtmosphereTransmittance = true;
	Sun->SetCastShadows(true);

	Atmosphere = CreateDefaultSubobject<USkyAtmosphereComponent>(TEXT("Atmosphere"));
	Atmosphere->SetupAttachment(Sun);

	SkyLight = CreateDefaultSubobject<USkyLightComponent>(TEXT("SkyLight"));
	SkyLight->SetupAttachment(Sun);
	SkyLight->SetMobility(EComponentMobility::Movable);
	SkyLight->bRealTimeCapture = true;
	SkyLight->Intensity = 1.f;
	SkyLight->bLowerHemisphereIsBlack = false;

	Fog = CreateDefaultSubobject<UExponentialHeightFogComponent>(TEXT("Fog"));
	Fog->SetupAttachment(Sun);
	Fog->SetMobility(EComponentMobility::Movable);
	Fog->FogDensity = 0.0053f;
	Fog->FogHeightFalloff = 0.02f;
	Fog->FogInscatteringLuminance = FLinearColor::Black;
	Fog->bEnableVolumetricFog = true;
	Fog->VolumetricFogScatteringDistribution = 0.6f;
	Fog->VolumetricFogDistance = 25000.f;

	Post = CreateDefaultSubobject<UPostProcessComponent>(TEXT("Post"));
	Post->SetupAttachment(Sun);
	Post->bUnbound = true;
	FPostProcessSettings& S = Post->Settings;
	S.bOverride_DynamicGlobalIlluminationMethod = true;
	S.DynamicGlobalIlluminationMethod = EDynamicGlobalIlluminationMethod::Lumen;
	S.bOverride_ReflectionMethod = true;
	S.ReflectionMethod = EReflectionMethod::Lumen;
	S.bOverride_AutoExposureMethod = true;
	S.AutoExposureMethod = AEM_Histogram;
	S.bOverride_AutoExposureMinBrightness = true;
	S.AutoExposureMinBrightness = 10.f;
	S.bOverride_AutoExposureMaxBrightness = true;
	S.AutoExposureMaxBrightness = 15.5f;
	S.bOverride_AutoExposureBias = true;
	S.AutoExposureBias = 0.f;
	S.bOverride_AutoExposureSpeedUp = true;
	S.AutoExposureSpeedUp = 3.f;
	S.bOverride_AutoExposureSpeedDown = true;
	S.AutoExposureSpeedDown = 1.5f;
}

void ARacingEnvironment::BeginPlay()
{
	Super::BeginPlay();
	UWorld* World = GetWorld();
	if (!World) return;
	// Un seul eclairage : on retire ceux du niveau.
	TArray<AActor*> ToDestroy;
	for (TActorIterator<ADirectionalLight> It(World); It; ++It) ToDestroy.Add(*It);
	for (TActorIterator<ASkyLight> It(World); It; ++It) ToDestroy.Add(*It);
	for (TActorIterator<AExponentialHeightFog> It(World); It; ++It) ToDestroy.Add(*It);
	for (TActorIterator<AActor> It(World); It; ++It)
	{
		const FString ClassName = It->GetClass()->GetName();
		if (*It != this && (ClassName == TEXT("SkyAtmosphere") || ClassName == TEXT("VolumetricCloud"))) ToDestroy.AddUnique(*It);
	}
	for (AActor* A : ToDestroy) if (A != this) A->Destroy();

	// Z du depart : repere du moteur (y haut, m) -> Unreal cm.
	if (UGameInstance* GI = World->GetGameInstance())
	{
		if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>())
		{
			if (const rg_session_info* Info = Host->GetSessionInfo())
			{
				Fog->SetWorldLocation(FVector(0.f, 0.f, 100.f * Info->vehicle.spawn_position.y));
			}
		}
	}
	RacingRender::ApplyQuality(RacingRender::CurrentQuality(), this);
	UE_LOG(LogRacingRender, Log, TEXT("RG_ENV pret %s"), *Describe());
}

void ARacingEnvironment::SetOverrides(float CloudCover01, float Rain01, float Heat01)
{
	OverrideCover = CloudCover01;
	OverrideRain = Rain01;
	OverrideHeat = Heat01;
}

FString ARacingEnvironment::Describe() const
{
	return FString::Printf(TEXT("couverture=%.3f pluie=%.3f brouillard=%.3f chaleur=%.3f"), Cover, Rain, FogDensity, Heat);
}
