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
#include "RacingCloudField.h"
#include "ShaderCompiler.h"
#include "Components/VolumetricCloudComponent.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Engine/Texture2D.h"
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

	Clouds = CreateDefaultSubobject<UVolumetricCloudComponent>(TEXT("Clouds"));
	Clouds->SetupAttachment(Sun);
	Clouds->SetLayerBottomAltitude(1.2f);
	Clouds->SetLayerHeight(1.0f);
	Clouds->TracingMaxDistanceMode = EVolumetricCloudTracingMaxDistanceMode::DistanceFromPointOfView;
	Clouds->SetTracingMaxDistance(50.f);
	Clouds->SetbUsePerSampleAtmosphericLightTransmittance(true);

	Sun->bCastCloudShadows = true;
	Sun->CloudShadowStrength = 1.f;
	Sun->CloudShadowOnSurfaceStrength = 1.f;
	Sun->CloudShadowOnAtmosphereStrength = 1.f;
	Sun->CloudShadowExtent = 20.f;
	Sun->CloudShadowMapResolutionScale = 2.f;
	Sun->bCastShadowsOnClouds = true;
	Sun->bCastShadowsOnAtmosphere = true;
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

	// Z du depart : spawn_position est deja dans le repere du moteur (Unreal : cm, z haut). Une hauteur de reference fausse
	// (25 km au-dessus de la piste avec 100 * y) rend le brouillard opaque vers le ciel et masque les nuages.
	if (UGameInstance* GI = World->GetGameInstance())
	{
		if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>())
		{
			if (const rg_session_info* Info = Host->GetSessionInfo())
			{
				Fog->SetWorldLocation(FVector(0.f, 0.f, Info->vehicle.spawn_position.z));
			}
		}
	}
	// Nuages : matiere dynamique de M_RgCloud et texture de couverture transitoire.
	UMaterialInterface* Base = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgCloud.M_RgCloud"));
	if (!Base)
	{
		UE_LOG(LogRacingRender, Error, TEXT("RG_CLOUD materiau absent : lancer tools/unreal/build-materials.ps1"));
		Clouds->SetVisibility(false);
	}
	else
	{
		Base->EnsureIsComplete();
		if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();   // le rendu des nuages exige un materiau Volume compile (sinon repli sur le materiau par defaut)
		CoverageTexture = FRacingCloudField::CreateTexture();
		CloudMaterial = UMaterialInstanceDynamic::Create(Base, this);
		CloudMaterial->SetTextureParameterValue(TEXT("Coverage"), CoverageTexture);
		CloudMaterial->SetVectorParameterValue(TEXT("CloudParams"), FLinearColor(0.f, 0.f, 0.3f, 0.f));
		CloudMaterial->SetScalarParameterValue(TEXT("ExtinctionScale"), FRacingCloudField::ExtinctionScale);
		Clouds->SetMaterial(CloudMaterial);
		UE_LOG(LogRacingRender, Log, TEXT("RG_CLOUD pret domaine=%d blend=%d"), (int32)Base->GetMaterial()->MaterialDomain, (int32)Base->GetBlendMode());
	}
	RacingRender::ApplyQuality(RacingRender::CurrentQuality(), this);
	UE_LOG(LogRacingRender, Log, TEXT("RG_ENV pret %s"), *Describe());
}

void ARacingEnvironment::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	// Couverture : valeur forcee, sinon cloud_cover01 brut de l'hote, sinon 0,3 (lissage au prompt 10).
	float Target = 0.3f;
	if (!FMath::IsNaN(OverrideCover)) Target = OverrideCover;
	else if (UWorld* World = GetWorld())
	{
		if (UGameInstance* GI = World->GetGameInstance())
		{
			if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>())
			{
				if (const rg_frame_view* View = Host->GetLastView())
				{
					if (!FMath::IsNaN(View->weather.cloud_cover01)) Target = View->weather.cloud_cover01;
				}
			}
		}
	}
	Cover = FMath::Clamp(Target, 0.f, 1.f);

	// Vent : 6 m/s, azimut 45 deg ; decalage ramene dans [0, 12000[.
	const float Az = FMath::DegreesToRadians(FRacingCloudField::WindAzimuthDegrees);
	CloudOffset += FVector2D(-FMath::Sin(Az), FMath::Cos(Az)) * (FRacingCloudField::WindSpeed * DeltaSeconds);
	CloudOffset.X = FMath::Fmod(FMath::Fmod(CloudOffset.X, FRacingCloudField::PeriodMeters) + FRacingCloudField::PeriodMeters, FRacingCloudField::PeriodMeters);
	CloudOffset.Y = FMath::Fmod(FMath::Fmod(CloudOffset.Y, FRacingCloudField::PeriodMeters) + FRacingCloudField::PeriodMeters, FRacingCloudField::PeriodMeters);
	if (CloudMaterial) CloudMaterial->SetVectorParameterValue(TEXT("CloudParams"), FLinearColor((float)CloudOffset.X, (float)CloudOffset.Y, Cover, 0.f));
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

