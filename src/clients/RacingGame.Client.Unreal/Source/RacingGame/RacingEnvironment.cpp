#include "RacingGameStrict.h"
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
#include "RacingSky.h"
#include "RacingNightLights.h"
#include "RacingRenderQuality.h"
#include "RacingRenderSettings.h"
#include "RacingTireSmoke.h"
#include "RacingCloudField.h"
#include "ShaderCompiler.h"
#include "Components/VolumetricCloudComponent.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/MaterialParameterCollection.h"
#include "Materials/MaterialParameterCollectionInstance.h"
#include "Engine/Texture2D.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Kismet/GameplayStatics.h"
#include "GameFramework/PlayerController.h"
#include "Camera/PlayerCameraManager.h"
#include "rg_host.h"

void RacingWeather::Apply(FRacingWeatherState& S, const rg_weather_view& W, const rg_weather_fx_view& Fx, float CloudOverride, float RainOverride, float HeatOverride)
{
	// Couverture lissée et mirage : publiés par l'hôte (view.weather_fx) ; seuls les forçages de capture les remplacent.
	S.Cover = FMath::Clamp(FMath::IsNaN(CloudOverride) ? Fx.cloud_cover01 : CloudOverride, 0.f, 1.f);
	const float Rain = FMath::IsNaN(RainOverride) ? FMath::Clamp(W.rain01, 0.f, 1.f) : FMath::Clamp(RainOverride, 0.f, 1.f);
	float D = W.look.fog_density > 0.f ? W.look.fog_density : 0.00053f;
	if (!FMath::IsNaN(RainOverride)) D = 1.06f / FMath::Lerp(2000.f, 300.f, Rain);
	S.FogDensity = FMath::Clamp(10.f * D, 0.002f, 0.05f);
	// Facteurs publiés par l'hôte ; une vue absente (zéros) laisse la base sèche.
	S.SunFactor = W.look.sun_factor > 0.f ? W.look.sun_factor : 1.f;
	S.AmbientEnergyFactor = W.look.ambient_energy_factor > 0.f ? W.look.ambient_energy_factor : 1.f;
	S.BackgroundFactor = W.look.background_factor > 0.f ? W.look.background_factor : 1.f;
	S.AmbientColorWeight = FMath::Clamp(W.look.ambient_color_weight, 0.f, 1.f);
	S.CloudWeight = FMath::Clamp(W.look.cloud_weight, 0.f, 1.f);
	const float Sat = W.look.adjustment_enabled != 0 && W.look.adjustment_saturation > 0.f ? W.look.adjustment_saturation : 1.f;
	S.Saturation = 1.04f * FMath::Lerp(1.f, Sat, 0.5f);
	S.Heat = FMath::Clamp(FMath::IsNaN(HeatOverride) ? Fx.heat_haze01 : HeatOverride, 0.f, 1.f);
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
	// Pas de transmittance par pixel : la planète de l'atmosphère affleure à l'altitude 0, et tout ce qui est plus bas (Long Beach,
	// jusqu'à -2 m) ne recevait plus le soleil, avec un bord qui se déplaçait avec la caméra.
	Sun->bPerPixelAtmosphereTransmittance = false;
	Sun->SetCastShadows(true);
		Sun->ForwardShadingPriority = 1;   // lumière retenue pour le forward shading (plusieurs directionnelles en concurrence)

	// Lune : seconde lumière d'atmosphère. Intensité, couleur et direction viennent de view.sky (Tick) ; mode 0 : invisible.
	Moon = CreateDefaultSubobject<UDirectionalLightComponent>(TEXT("Moon"));
	Moon->SetupAttachment(Sun);
	Moon->SetMobility(EComponentMobility::Movable);
	Moon->Intensity = 0.f;
	Moon->LightSourceAngle = 0.f;
	Moon->SetAtmosphereSunLight(true);
	Moon->SetAtmosphereSunLightIndex(1);
	Moon->AtmosphereSunDiskColorScale = FLinearColor::Black;   // le disque est celui de M_RgNightSky (phase)
	Moon->bPerPixelAtmosphereTransmittance = false;   // même raison que le soleil
	Moon->SetCastShadows(false);
	Moon->SetVisibility(false);

	Atmosphere = CreateDefaultSubobject<USkyAtmosphereComponent>(TEXT("Atmosphere"));
	Atmosphere->SetupAttachment(Sun);
	// Facteur de luminance du ciel (RenderLook.SkyLuminance), posé par ApplyRenderLook.
	Atmosphere->SkyAndAerialPerspectiveLuminanceFactor = FLinearColor(RenderLook.SkyLuminance, RenderLook.SkyLuminance, RenderLook.SkyLuminance);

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
	S.AutoExposureBias = RenderLook.ExposureEv;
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
	S.LocalExposureShadowContrastScale = RenderLook.ShadowContrast;
	S.bOverride_LocalExposureDetailStrength = true;
	S.LocalExposureDetailStrength = 1.f;
	S.bOverride_ColorContrast = true;
	S.ColorContrast = FVector4(RenderLook.Contrast, RenderLook.Contrast, RenderLook.Contrast, 1.f);
	// Courbe de tons plus douce que celle du moteur (pente 0,88, pied 0,55) : tons sombres relevés, clairs moins poussés.
	S.bOverride_FilmSlope = true;
	S.FilmSlope = RenderLook.ToneSlope;
	S.bOverride_FilmToe = true;
	S.FilmToe = RenderLook.ToneToe;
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
	Clouds->SetLayerBottomAltitude(static_cast<float>(RG_CLOUD_BASE_ALTITUDE_METERS / 1000.0)); // km
	Clouds->SetLayerHeight(static_cast<float>(RG_CLOUD_THICKNESS_METERS / 1000.0)); // km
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
	// Etoiles et disque lunaire : sphere inversee centree sur la camera, materiau additif sans eclairage (rg_night_sky.py).
	{
		UStaticMesh* Sphere = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Sphere.Sphere"));
		UMaterialInterface* NightBase = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/M_RgNightSky.M_RgNightSky"));
		if (Sphere && NightBase)
		{
			NightDome = NewObject<UStaticMeshComponent>(this, TEXT("NightDome"));
			NightDome->SetStaticMesh(Sphere);
			NightDome->SetMobility(EComponentMobility::Movable);
			NightDome->SetCollisionEnabled(ECollisionEnabled::NoCollision);
			NightDome->SetCastShadow(false);
			NightDome->bAffectDistanceFieldLighting = false;
			NightDome->bAffectDynamicIndirectLighting = false;
			NightDome->SetWorldScale3D(FVector(NightDomeRadiusCm / 50.f));
			NightDome->SetVisibility(false);
			NightDome->RegisterComponent();
			NightMaterial = UMaterialInstanceDynamic::Create(NightBase, this);
			NightDome->SetMaterial(0, NightMaterial);
		}
		else UE_LOG(LogRacingRender, Error, TEXT("RG_ENV materiau absent : M_RgNightSky (tools/unreal/build-materials.ps1)"));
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
	// Base sèche : valeurs des composants créés, avant toute météo.
	DrySunIntensity = Sun->Intensity;
	DrySkyIntensity = SkyLight->Intensity;
	DrySkyColor = FLinearColor(SkyLight->LightColor);
	DryBackground = Atmosphere->SkyLuminanceFactor;
	DryFogColor = Fog->FogInscatteringLuminance;
	DryFogSkyAffect = Fog->SkyAtmosphereAmbientContributionColorScale.R;
	DryDirectionalInscattering = Fog->DirectionalInscatteringLuminance;
	// Description de la spéciale publiée par l'hôte (une seule lecture) : réglages d'image look.render.unreal, appliqués avant le préréglage
	// (le contraste et le vignettage en dépendent), et éclairage de nuit (plan 89), éteint de jour et en mode 0 du ciel.
	FString NightStageId;
	RacingStageScene::FNightLights Night;
	bool bNight = false;
	if (UGameInstance* GI = World->GetGameInstance())
		if (const URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>())
			if (const rg_session_info* Session = Host->GetSessionInfo())
			{
				NightStageId = UTF8_TO_TCHAR(Session->stage.id ? Session->stage.id : "");
				bNight = !NightStageId.IsEmpty() && Host->DescribeNightLights(NightStageId, Night, &RenderLook);
			}
	ApplyRenderLook();
	RacingRender::ApplyQuality(RacingRender::CurrentQuality(), this);
	if (bNight) NightLights.Create(this, World, NightStageId, Night);
	UE_LOG(LogRacingRender, Log, TEXT("RG_ENV pret %s"), *Describe());
}

void ARacingEnvironment::ApplyRenderLook()
{
	Atmosphere->SkyAndAerialPerspectiveLuminanceFactor = FLinearColor(RenderLook.SkyLuminance, RenderLook.SkyLuminance, RenderLook.SkyLuminance);
	FPostProcessSettings& S = Post->Settings;
	S.bOverride_AutoExposureBias = true;
	S.AutoExposureBias = RenderLook.ExposureEv;
	S.bOverride_FilmSlope = true;
	S.FilmSlope = RenderLook.ToneSlope;
	S.bOverride_FilmToe = true;
	S.FilmToe = RenderLook.ToneToe;
	S.bOverride_LocalExposureShadowContrastScale = true;
	S.LocalExposureShadowContrastScale = RenderLook.ShadowContrast;
}

void ARacingEnvironment::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	rg_weather_view W = {};
	rg_weather_fx_view Fx = {};
	rg_sky_view SkyView = {};
	float GrassGreen = 1.f;   // vue de saison (plan 91) : 1 = herbe d'origine (mode 0, F+22 coupé)
	Fx.cloud_cover01 = 0.3f;
	if (UWorld* World = GetWorld())
	{
		if (UGameInstance* GI = World->GetGameInstance())
		{
			if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>())
			{
				if (const rg_frame_view* View = Host->GetLastView()) { W = View->weather; Fx = View->weather_fx; SkyView = View->sky; if (View->season.mode != 0) GrassGreen = FMath::Clamp(View->season.grass_green01, 0.f, 1.f); }
			}
		}
	}
	RacingWeather::Apply(Weather, W, Fx, OverrideCover, OverrideRain, OverrideHeat);
	Rain = FMath::IsNaN(OverrideRain) ? FMath::Clamp(W.rain01, 0.f, 1.f) : FMath::Clamp(OverrideRain, 0.f, 1.f);
	// Pluie forcée (capture) : intensité = valeur forcée ; sinon quantité publiée par l'hôte.
	if (!FMath::IsNaN(OverrideRain)) Fx.rain_amount01 = Rain;
	RainFx = Fx;
	// Humidite globale : look.off_road_wetness, 0 sec a 1 detrempe. Journal RG_ENV a chaque variation >= 0,05.
	const float Wetness = FMath::Clamp(W.look.off_road_wetness, 0.f, 1.f);
	if (WeatherCollection && GetWorld())
		if (UMaterialParameterCollectionInstance* Instance = GetWorld()->GetParameterCollectionInstance(WeatherCollection))
		{
			Instance->SetScalarParameterValue(TEXT("OffRoadWetness"), Wetness);
			// Herbe selon la saison : lue par les brins, les sols d'herbe simples et les multicouches d'herbe (GrassSurface).
			Instance->SetScalarParameterValue(TEXT("GrassGreen"), GrassGreen);
			// MinQuality des calques de surface (vocabulaire de la spéciale) : comparé par leurs matériaux.
			Instance->SetScalarParameterValue(TEXT("RenderQuality"), static_cast<float>(RacingRender::PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_MATERIAL_QUALITY, RacingRender::CurrentQuality())));
			// Fondu de proximité des particules (DepthFade des matériaux de particules, tools/unreal/rg_particles.py).
			Instance->SetScalarParameterValue(TEXT("ParticleSoftFade"), RacingRender::ParticleSoftFade());
			const RacingRender::FTireSmokeOptions Smoke = RacingRender::TireSmokeOptions();
			Instance->SetScalarParameterValue(TEXT("SmokeDetail"), static_cast<float>(Smoke.Detail));
			Instance->SetScalarParameterValue(TEXT("SmokeShading"), static_cast<float>(Smoke.Shading));
		}
	if (FMath::Abs(Wetness - LoggedWetness) >= 0.05f)
	{
		LoggedWetness = Wetness;
		UE_LOG(LogRacingRender, Log, TEXT("RG_ENV mouille=%.3f"), Wetness);
	}
	const float Cover = Weather.Cover;
	Fog->SetFogDensity(Weather.FogDensity);
	// Météo en facteurs (view.weather.look) : soleil, ambiance, fond de ciel, couleur du brouillard et part du ciel dans le brouillard.
	const FLinearColor CloudAmbient(RG_CLOUD_AMBIENT_COLOR_R, RG_CLOUD_AMBIENT_COLOR_G, RG_CLOUD_AMBIENT_COLOR_B, 1.f);
	const FLinearColor CloudFog(RG_CLOUD_FOG_COLOR_R, RG_CLOUD_FOG_COLOR_G, RG_CLOUD_FOG_COLOR_B, 1.f);
	// Heure choisie (view.sky) : mode 0 = état inactif, aucun chemin pris. Les facteurs se multiplient à ceux de la météo.
	FRacingSkyState Sky = RacingSky::Evaluate(SkyView);
	// « Ciel en temps réel » (F+21, Auto = actif) : capture continue ; coupé, recapture à chaque pas d'heure puis toutes les 30 s.
	const bool bRealtime = RacingRender::Setting(RG_HOST_RENDER_SETTING_SKY_REALTIME) != 0;
	if (bRealtime != bSkyRealtimeApplied)
	{
		bSkyRealtimeApplied = bRealtime;
		SkyLight->bRealTimeCapture = bRealtime;
		SkyLight->MarkRenderStateDirty();
		SkySinceCapture = 0.f;
		if (!bRealtime) SkyLight->RecaptureSky();
	}
	if (Sky.bActive)
	{
		// Pas publie : direction (instantanee, le cache des ombres virtuelles ne s'invalide qu'ici) ; energie et exposition interpolees sur 0,5 s.
		const float Target[5] = { Sky.SunScale, Sky.SkyIlluminance, Sky.MoonIlluminanceRel, Sky.ExposureOffsetEv, Sky.ExposureGain };
		const bool bEntering = !bSkyWasActive;
		const bool bStepped = bEntering || !LastSunDirection.Equals(Sky.ToSun, 1e-6) || (Sky.bMoonUp && !LastMoonDirection.Equals(Sky.ToMoon, 1e-6));
		if (bEntering)
		{
			for (int32 I = 0; I < 5; ++I) SkyFrom[I] = SkyTarget[I] = SkyCurrent[I] = Target[I];
			SkyTransition = 1.f;
		}
		else if (bStepped || FMemory::Memcmp(Target, SkyTarget, sizeof(Target)) != 0)
		{
			for (int32 I = 0; I < 5; ++I) { SkyFrom[I] = SkyCurrent[I]; SkyTarget[I] = Target[I]; }
			SkyTransition = 0.f;
		}
		if (SkyTransition < 1.f)
		{
			SkyTransition = FMath::Min(1.f, SkyTransition + DeltaSeconds / 0.5f);
			const float K = SkyTransition * SkyTransition * (3.f - 2.f * SkyTransition);
			for (int32 I = 0; I < 5; ++I) SkyCurrent[I] = FMath::Lerp(SkyFrom[I], SkyTarget[I], K);
		}
		Sky.SunScale = SkyCurrent[0]; Sky.SkyIlluminance = SkyCurrent[1]; Sky.MoonIlluminanceRel = SkyCurrent[2];
		Sky.ExposureOffsetEv = SkyCurrent[3]; Sky.ExposureGain = SkyCurrent[4];
		if (bStepped)
		{
			Sun->SetWorldRotation(Sky.SunRotation);
			LastSunDirection = Sky.ToSun;
			if (Sky.bMoonUp) LastMoonDirection = Sky.ToMoon;
			SkySinceCapture = 0.f;
			if (!bRealtime) SkyLight->RecaptureSky();
		}
	}
	else if (bSkyWasActive)
	{
		Sun->SetWorldRotation(FRotator(-48.f, 214.2f, 0.f));
		SkyLight->RecaptureSky();
		SkySinceCapture = 0.f;
		SkyTransition = 1.f;
	}
	if (!bRealtime)
	{
		SkySinceCapture += DeltaSeconds;
		if (SkySinceCapture >= 30.f)
		{
			SkySinceCapture = 0.f;
			SkyLight->RecaptureSky();
		}
	}
	Sun->SetIntensity(DrySunIntensity * Weather.SunFactor * Sky.SunScale);
	TickNight(Sky);
	NightLights.Present(Sky.bActive, SkyView.track_lights_on != 0, SkyView.emissive_scale);
	SkyLight->SetIntensity(DrySkyIntensity * Weather.AmbientEnergyFactor);
	SkyLight->SetLightColor(FMath::Lerp(DrySkyColor, CloudAmbient, Weather.AmbientColorWeight));
	Atmosphere->SetSkyLuminanceFactor(DryBackground * Weather.BackgroundFactor);
	Fog->SetFogInscatteringColor(FMath::Lerp(DryFogColor, CloudFog, Weather.CloudWeight) * Sky.SkyIlluminance);
	if (Sky.bActive || bSkyWasActive)
	{
		Fog->SetDirectionalInscatteringColor(DryDirectionalInscattering * Sky.DirectionalTint * Sky.SunScale);
		float MinEv = 0.f, MaxEv = 0.f;
		if (Sky.bActive && RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_AUTO_EXPOSURE)) RacingSky::ExposureRange(Sky.ExposureOffsetEv, MinEv, MaxEv);
		else if (Sky.bActive) MinEv = MaxEv = 12.75f + Sky.ExposureOffsetEv;
		else { MinEv = RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_AUTO_EXPOSURE) ? 10.f : 12.75f; MaxEv = RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_AUTO_EXPOSURE) ? 15.5f : 12.75f; }
		Post->Settings.AutoExposureMinBrightness = MinEv;
		Post->Settings.AutoExposureMaxBrightness = MaxEv;
	}
	bSkyWasActive = Sky.bActive;
	const float SkyAffect = FMath::Lerp(DryFogSkyAffect, static_cast<float>(RG_CLOUD_SKY_AFFECT), Weather.CloudWeight);
	if (!FMath::IsNearlyEqual(Fog->SkyAtmosphereAmbientContributionColorScale.R, SkyAffect, 1e-4f))
	{
		Fog->SkyAtmosphereAmbientContributionColorScale = FLinearColor(SkyAffect, SkyAffect, SkyAffect, 1.f);
		Fog->MarkRenderStateDirty();
	}
	Post->Settings.bOverride_ColorSaturation = true;
	const float Saturation = RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_COLOR_GRADE) ? Weather.Saturation : 1.f;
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
			Instance->SetScalarParameterValue(TEXT("WindTrees"), RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_WIND_TREES) ? 1.f : 0.f);
			Instance->SetScalarParameterValue(TEXT("WindGrass"), RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_WIND_GRASS) ? 1.f : 0.f);
			Instance->SetScalarParameterValue(TEXT("WindBranches"), RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_WIND_BRANCHES) ? 1.f : 0.f);
			WriteWake(*Instance);
		}
	}
	// Nuages : décalage et couverture publiés par l'hôte.
	if (CloudMaterial) CloudMaterial->SetVectorParameterValue(TEXT("CloudParams"), FLinearColor(Fx.cloud_offset_meters.x, Fx.cloud_offset_meters.y, Cover, 0.f));
}

// Souffle des voitures (contrat-souffle.md) : voitures choisies et publiées par l'hôte (view.wake).
// Effet WindWake coupe ou aucune voiture retenue : compte nul (les materiaux ne bouclent pas).
void ARacingEnvironment::WriteWake(UMaterialParameterCollectionInstance& Instance) const
{
	const bool bOn = RacingRender::EffectActive(RG_HOST_RENDER_EFFECT_WIND_WAKE);
	Instance.SetScalarParameterValue(TEXT("WindWake"), bOn ? 1.f : 0.f);
	int32 Count = 0;
	const rg_frame_view* View = nullptr;
	if (bOn && GetWorld())
		if (UGameInstance* GI = GetWorld()->GetGameInstance())
			if (URacingHostSubsystem* Host = GI->GetSubsystem<URacingHostSubsystem>()) View = Host->GetLastView();
	if (View && View->version != 0)
	{
		const rg_wake_view& Wake = View->wake;
		Count = Wake.count;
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
			const rg_wake_car& Car = Wake.cars.items[I];
			Instance.SetVectorParameterValue(PositionNames[I], FLinearColor(Car.position.x, Car.position.y, Car.position.z, 0.f));
			// Plan (x, y) du client : normalise par le shader, V en m/s dans la troisieme composante.
			Instance.SetVectorParameterValue(DirectionNames[I], FLinearColor(Car.direction.x, Car.direction.y, Car.speed, 0.f));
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


void ARacingEnvironment::TickNight(const FRacingSkyState& Sky)
{
	// Mode 0 : lune et dome caches, aucun parametre ecrit.
	const bool bMoon = Sky.bActive && Sky.bMoonUp;
	if (Moon)
	{
		if (bMoon)
		{
			Moon->SetWorldRotation(Sky.MoonRotation);
			Moon->SetLightColor(Sky.MoonColor);
			Moon->SetIntensity(DrySunIntensity * Sky.MoonIlluminanceRel * Weather.SunFactor);
			// Ombres de la lune seulement quand le soleil est sous l'horizon (une seule lumiere projette de jour).
			Moon->SetCastShadows(Sky.ToSun.Z < 0.f && Sun->CastShadows);
		}
		if (Moon->IsVisible() != bMoon) Moon->SetVisibility(bMoon);
	}
	if (!NightDome || !NightMaterial) return;
	const float Veil = RacingSky::CloudVeil(Weather.Cover);
	const float StarScale = Sky.bActive ? Sky.StarVisibility * RacingSky::StarNits * Sky.ExposureGain * Veil : 0.f;
	const float MoonScale = bMoon ? Sky.MoonDisc * Sky.MoonSurface * RacingSky::MoonDiscNits * Sky.ExposureGain * Veil : 0.f;
	const bool bShow = StarScale > 0.f || MoonScale > 0.f;
	if (NightDome->IsVisible() != bShow) NightDome->SetVisibility(bShow);
	if (!bShow) return;
	const UWorld* World = GetWorld();
	const APlayerCameraManager* Camera = World ? UGameplayStatics::GetPlayerCameraManager(World, 0) : nullptr;
	if (Camera) NightDome->SetWorldLocation(Camera->GetCameraLocation());
	const auto Vec = [](const FVector& V) { return FLinearColor(static_cast<float>(V.X), static_cast<float>(V.Y), static_cast<float>(V.Z), 0.f); };
	NightMaterial->SetVectorParameterValue(TEXT("CelX"), Vec(Sky.CelX));
	NightMaterial->SetVectorParameterValue(TEXT("CelY"), Vec(Sky.CelY));
	NightMaterial->SetVectorParameterValue(TEXT("CelZ"), Vec(Sky.CelZ));
	NightMaterial->SetVectorParameterValue(TEXT("MoonDir"), bMoon ? Vec(Sky.ToMoon) : FLinearColor(0, 0, 1, 0));
	NightMaterial->SetVectorParameterValue(TEXT("SunDir"), Vec(Sky.ToSun));
	NightMaterial->SetVectorParameterValue(TEXT("MoonColor"), Sky.MoonColor);
	NightMaterial->SetScalarParameterValue(TEXT("StarScale"), StarScale);
	NightMaterial->SetScalarParameterValue(TEXT("MoonScale"), MoonScale);
}
