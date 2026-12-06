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
#include "Materials/MaterialParameterCollection.h"
#include "Materials/MaterialParameterCollectionInstance.h"
#include "Engine/Texture2D.h"
#include "rg_host.h"

void RacingWeather::Step(FRacingWeatherState& S, const rg_weather_view& W, float CloudOverride, float RainOverride, float HeatOverride, float Dt)
{
	float Target = FMath::IsNaN(CloudOverride) ? W.cloud_cover01 : CloudOverride;
	if (FMath::IsNaN(Target)) Target = 0.3f;
	Target = FMath::Clamp(Target, 0.f, 1.f);
	if (!S.bInitialized) { S.Cover = Target; S.bInitialized = true; }
	else S.Cover += (Target - S.Cover) * (1.f - FMath::Exp(-Dt / 10.f));
	S.Excess = FMath::Clamp((S.Cover - 0.2f) / 0.8f, 0.f, 1.f);
	const float Rain = FMath::IsNaN(RainOverride) ? FMath::Clamp(W.rain01, 0.f, 1.f) : FMath::Clamp(RainOverride, 0.f, 1.f);
	float D = W.look.fog_density > 0.f ? W.look.fog_density : 0.00053f;
	if (!FMath::IsNaN(RainOverride)) D = 1.06f / FMath::Lerp(2000.f, 300.f, Rain);
	S.FogDensity = FMath::Clamp(10.f * D, 0.002f, 0.05f);
	const float Sat = W.look.adjustment_saturation > 0.f ? W.look.adjustment_saturation : 1.f;
	S.Saturation = 1.04f * FMath::Lerp(1.f, Sat, 0.5f);
	if (!FMath::IsNaN(HeatOverride)) S.Heat = FMath::Clamp(HeatOverride, 0.f, 1.f);
	else S.Heat = FMath::Clamp((W.air_temperature_c - 18.f) / 17.f, 0.f, 1.f) * (1.f - 0.8f * S.Excess)
		* (1.f - FMath::Clamp(W.look.off_road_wetness, 0.f, 1.f)) * (1.f - Rain);
}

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
	// Post-traitement fixe (contrat-post.md, section « Réglages fixes »). Saturation : Tick. Flou et grain : ApplyQuality.
	S.bOverride_BloomIntensity = true;
	S.BloomIntensity = 0.35f;
	S.bOverride_LocalExposureHighlightContrastScale = true;
	S.LocalExposureHighlightContrastScale = 0.8f;
	S.bOverride_LocalExposureShadowContrastScale = true;
	S.LocalExposureShadowContrastScale = 0.8f;
	S.bOverride_LocalExposureDetailStrength = true;
	S.LocalExposureDetailStrength = 1.f;
	S.bOverride_ColorContrast = true;
	S.ColorContrast = FVector4(1.06f, 1.06f, 1.06f, 1.f);
	S.bOverride_ColorGainShadows = true;
	S.ColorGainShadows = FVector4(0.98f, 1.00f, 1.03f, 1.f);
	S.bOverride_ColorGainHighlights = true;
	S.ColorGainHighlights = FVector4(1.03f, 1.00f, 0.97f, 1.f);
	S.bOverride_MotionBlurMax = true;
	S.MotionBlurMax = 1.7f;
	S.bOverride_MotionBlurTargetFPS = true;
	S.MotionBlurTargetFPS = 0;
	S.bOverride_SceneFringeIntensity = true;
	S.SceneFringeIntensity = 0.f;
	S.bOverride_LensFlareIntensity = true;
	S.LensFlareIntensity = 0.f;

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
	// Mirage de chaleur : instance dynamique de M_RgHeatHaze, poids pilote par Tick.
	if (UMaterialInterface* HazeBase = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgHeatHaze.M_RgHeatHaze")))
	{
		HazeMaterial = UMaterialInstanceDynamic::Create(HazeBase, this);
		Post->Settings.WeightedBlendables.Array.Add(FWeightedBlendable(0.f, HazeMaterial));
	}
	else UE_LOG(LogRacingRender, Error, TEXT("RG_ENV materiau absent : M_RgHeatHaze (tools/unreal/build-materials.ps1)"));
	// Humidite globale du sol : collection de parametres ecrite par Tick.
	if (UMaterialParameterCollection* Collection = LoadObject<UMaterialParameterCollection>(nullptr, TEXT("/Game/Generated/Materials/MPC_RgWeather.MPC_RgWeather")))
		WeatherCollection = Collection;
	else UE_LOG(LogRacingRender, Error, TEXT("RG_ENV materiau absent : MPC_RgWeather (tools/unreal/build-materials.ps1)"));
	if (UMaterialParameterCollection* Collection = LoadObject<UMaterialParameterCollection>(nullptr, TEXT("/Game/Generated/Materials/MPC_RgWind.MPC_RgWind")))
		WindCollection = Collection;
	else UE_LOG(LogRacingRender, Error, TEXT("RG_ENV materiau absent : MPC_RgWind (tools/unreal/build-materials.ps1)"));
	RacingRender::ApplyQuality(RacingRender::CurrentQuality(), this);
	UE_LOG(LogRacingRender, Log, TEXT("RG_ENV pret %s"), *Describe());
}

void ARacingEnvironment::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	rg_weather_view W = {};
	W.cloud_cover01 = 0.3f;
	if (UWorld* World = GetWorld())
	{
		if (UGameInstance* GI = World->GetGameInstance())
		{
			if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>())
			{
				if (const rg_frame_view* View = Host->GetLastView()) W = View->weather;
			}
		}
	}
	RacingWeather::Step(Weather, W, OverrideCover, OverrideRain, OverrideHeat, DeltaSeconds);
	Rain = FMath::IsNaN(OverrideRain) ? FMath::Clamp(W.rain01, 0.f, 1.f) : FMath::Clamp(OverrideRain, 0.f, 1.f);
	RainRate = FMath::IsNaN(OverrideRain) ? FMath::Max(0.f, W.rain_rate_mm_per_hour) : Rain * 50.f;
	// Humidite globale : look.off_road_wetness, 0 sec a 1 detrempe. Journal RG_ENV a chaque variation >= 0,05.
	const float Wetness = FMath::Clamp(W.look.off_road_wetness, 0.f, 1.f);
	if (WeatherCollection && GetWorld())
		if (UMaterialParameterCollectionInstance* Instance = GetWorld()->GetParameterCollectionInstance(WeatherCollection))
			Instance->SetScalarParameterValue(TEXT("OffRoadWetness"), Wetness);
	if (FMath::Abs(Wetness - LoggedWetness) >= 0.05f)
	{
		LoggedWetness = Wetness;
		UE_LOG(LogRacingRender, Log, TEXT("RG_ENV mouille=%.3f"), Wetness);
	}
	const float Cover = Weather.Cover;
	Fog->SetFogDensity(Weather.FogDensity);
	Post->Settings.bOverride_ColorSaturation = true;
	const float Saturation = RacingRender::EffectActive(RacingRender::FxColorGrade) ? Weather.Saturation : 1.f;
	Post->Settings.ColorSaturation = FVector4(Saturation, Saturation, Saturation, 1.f);

	if (HazeMaterial && Post->Settings.WeightedBlendables.Array.Num() > 0)
	{
		float RoadZ = 0.f;
		if (UWorld* World = GetWorld())
			if (UGameInstance* GI = World->GetGameInstance())
				if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>())
				{
					if (const rg_frame_view* View = Host->GetLastView())
					{
						const rg_session_info* Info = Host->GetSessionInfo();
						// Route sous la voiture : Z du corps moins le rayon de roue (cm).
						RoadZ = View->body.position.z - (Info ? Info->vehicle.wheel_radius_m * 100.f : 0.f);
					}
				}
		const bool bOn = Weather.Heat > 0.001f && RacingRender::MirageAllowed();
		Post->Settings.WeightedBlendables.Array[0].Weight = bOn ? 1.f : 0.f;
		HazeMaterial->SetScalarParameterValue(TEXT("Heat"), Weather.Heat);
		HazeMaterial->SetScalarParameterValue(TEXT("RoadZ"), RoadZ);
	}

	// Vent publie (contrat-publication.md) : plan (x, y), metres ; repli sans vent = direction 45 deg des nuages.
	const FVector2D Horizontal(W.wind_velocity.x, W.wind_velocity.y);
	const float WindSpeed = (float)Horizontal.Size();
	if (WindSpeed > 1e-4f) WindDirection = Horizontal / WindSpeed;
	if (WindCollection && GetWorld())
	{
		if (UMaterialParameterCollectionInstance* Instance = GetWorld()->GetParameterCollectionInstance(WindCollection))
		{
			Instance->SetScalarParameterValue(TEXT("WindDirX"), (float)WindDirection.X);
			Instance->SetScalarParameterValue(TEXT("WindDirY"), (float)WindDirection.Y);
			Instance->SetScalarParameterValue(TEXT("WindU"), WindSpeed);
			Instance->SetScalarParameterValue(TEXT("WindUm"), W.wind_mean_mps);
			Instance->SetScalarParameterValue(TEXT("WindScrollX"), W.wind_scroll_meters.x * 100.f);
			Instance->SetScalarParameterValue(TEXT("WindScrollY"), W.wind_scroll_meters.y * 100.f);
			Instance->SetScalarParameterValue(TEXT("WindTrees"), RacingRender::EffectActive(RacingRender::FxWindTrees) ? 1.f : 0.f);
			Instance->SetScalarParameterValue(TEXT("WindGrass"), RacingRender::EffectActive(RacingRender::FxWindGrass) ? 1.f : 0.f);
			Instance->SetScalarParameterValue(TEXT("WindBranches"), RacingRender::EffectActive(RacingRender::FxWindBranches) ? 1.f : 0.f);
			WriteWake(*Instance);
		}
	}
	// Nuages : direction du vent publie, vitesse max(3 ; 1,5 Um). Le champ de couverture est lu en axes Godot (x, z) = (y, -x) du plan Unreal.
	const FVector2D CloudDir(WindDirection.Y, -WindDirection.X);
	const float CloudSpeed = FMath::Max(FRacingCloudField::MinimumWindSpeed, FRacingCloudField::WindSpeedFactor * W.wind_mean_mps);
	CloudOffset -= CloudDir * (CloudSpeed * DeltaSeconds);
	CloudOffset.X = FMath::Fmod(FMath::Fmod(CloudOffset.X, FRacingCloudField::PeriodMeters) + FRacingCloudField::PeriodMeters, FRacingCloudField::PeriodMeters);
	CloudOffset.Y = FMath::Fmod(FMath::Fmod(CloudOffset.Y, FRacingCloudField::PeriodMeters) + FRacingCloudField::PeriodMeters, FRacingCloudField::PeriodMeters);
	if (CloudMaterial) CloudMaterial->SetVectorParameterValue(TEXT("CloudParams"), FLinearColor((float)CloudOffset.X, (float)CloudOffset.Y, Cover, 0.f));
}

// Souffle des voitures (contrat-souffle.md), choix de WakeSelector.cs : les 8 plus proches de la camera au-dessus de 10 m/s.
// Effet WindWake coupe ou aucune voiture retenue : compte nul (les materiaux ne bouclent pas).
void ARacingEnvironment::WriteWake(UMaterialParameterCollectionInstance& Instance) const
{
	const bool bOn = RacingRender::EffectActive(RacingRender::FxWindWake);
	Instance.SetScalarParameterValue(TEXT("WindWake"), bOn ? 1.f : 0.f);
	int32 Count = 0;
	const rg_frame_view* View = nullptr;
	if (bOn && GetWorld())
		if (UGameInstance* GI = GetWorld()->GetGameInstance())
			if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>()) View = Host->GetLastView();
	if (View && View->version != 0)
	{
		const FVector Camera(View->camera.pose.position.x, View->camera.pose.position.y, View->camera.pose.position.z);
		const int32 Cars = FMath::Min(1 + static_cast<int32>(View->opponent_count), 32);
		FVector Position[8], Direction[8];
		double Distance[8] = {};
		for (int32 Car = 0; Car < Cars; ++Car)
		{
			const rg_vec3& V = View->spray_cars.items[Car].velocity;
			const FVector Velocity(V.x, V.y, V.z);
			const double Speed = Velocity.Size();
			if (!(Speed > 10.0)) continue;
			const rg_vec3& P = Car == 0 ? View->body.position : View->opponents.items[Car - 1].body.position;
			const FVector Pos(P.x, P.y, P.z);
			const double D = FVector::DistSquared(Pos, Camera);
			int32 Slot = Count < 8 ? Count : 7;
			if (Count == 8 && D >= Distance[Slot]) continue;
			while (Slot > 0 && Distance[Slot - 1] > D)
			{
				Distance[Slot] = Distance[Slot - 1];
				Position[Slot] = Position[Slot - 1];
				Direction[Slot] = Direction[Slot - 1];
				--Slot;
			}
			Distance[Slot] = D;
			Position[Slot] = Pos;
			Direction[Slot] = FVector(Velocity.X / Speed, Velocity.Y / Speed, Speed);  // plan (x, y) du client : normalise par le shader, V en m/s
			if (Count < 8) ++Count;
		}
		// Noms construits une fois : aucune FString par image.
		static FName PositionNames[8], DirectionNames[8];
		static bool bNamesReady = false;
		if (!bNamesReady)
		{
			for (int32 I = 0; I < 8; ++I)
			{
				PositionNames[I] = FName(*FString::Printf(TEXT("WakeP%d"), I));
				DirectionNames[I] = FName(*FString::Printf(TEXT("WakeD%d"), I));
			}
			bNamesReady = true;
		}
		for (int32 I = 0; I < Count; ++I)
		{
			Instance.SetVectorParameterValue(PositionNames[I], FLinearColor(Position[I].X, Position[I].Y, Position[I].Z, 0.f));
			Instance.SetVectorParameterValue(DirectionNames[I], FLinearColor(Direction[I].X, Direction[I].Y, Direction[I].Z, 0.f));
		}
	}
	Instance.SetScalarParameterValue(TEXT("WakeCount"), (float)Count);
}

void ARacingEnvironment::SetOverrides(float CloudCover01, float Rain01, float Heat01)
{
	OverrideCover = CloudCover01;
	OverrideRain = Rain01;
	OverrideHeat = Heat01;
}

FString ARacingEnvironment::Describe() const
{
	return FString::Printf(TEXT("couverture=%.3f pluie=%.3f brouillard=%.3f chaleur=%.3f"), Weather.Cover, Rain, Weather.FogDensity, Weather.Heat);
}

