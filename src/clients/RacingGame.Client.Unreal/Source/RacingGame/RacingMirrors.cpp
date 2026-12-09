#include "RacingGameStrict.h"
#include "RacingMirrors.h"
#include "RacingRenderSettings.h"
#include "RacingGrass.h"
#include "RacingHostSettings.h"
#include "RacingRenderQuality.h"
#include "Components/SceneCaptureComponent2D.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Engine/TextureRenderTarget2D.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/Actor.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/App.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "ShaderCompiler.h"
#include "StaticMeshResources.h"

namespace
{
	constexpr double CenterMargin = 1.06;          // marge du tronc autour de la glace
	constexpr double NearBiasCm = 0.2;             // plan proche juste au-delà de la glace
	constexpr double MinEyeDistanceCm = 2.0;
	constexpr double MaxCenterTotalDeg = 45.0;
	constexpr double ScreenVerticalFovDeg = 28.0;
	constexpr double ScreenBasePitchDeg = -6.0;    // PresentMirrors (Godot)
	constexpr double ScreenNearCm = 5.0;
	// Exposition manuelle des captures (sans caméra physique : 2^biais / 1,2) ; M_RgMirror remultiplie la cible (Luminance).
	constexpr float CaptureExposureBias = -10.f;
	constexpr float CaptureLuminancePerUnit = 1.2f * 1024.f;

	/** Préréglages (contrat-habitacle.md, « Rétroviseurs »). */
	struct FMirrorRow { bool bCenterOnly; int32 Width, Height; uint32 Period; bool bLumen; };
	const FMirrorRow Rows[4] = {
		{ true, 256, 128, 2, false },
		{ false, 384, 192, 1, false },
		{ false, 512, 256, 1, false },
		{ false, 768, 384, 1, true },
	};

	/** Projection Unreal (Z inversé, sans plan lointain) décentrée : bornes à la profondeur 1, plan proche en cm. */
	FMatrix OffAxis(double MinX, double MaxX, double MinY, double MaxY, double Near)
	{
		const double W = MaxX - MinX, H = MaxY - MinY;
		return FMatrix(
			FPlane(2.0 / W, 0.0, 0.0, 0.0),
			FPlane(0.0, 2.0 / H, 0.0, 0.0),
			FPlane(-(MaxX + MinX) / W, -(MaxY + MinY) / H, 0.0, 1.0),
			FPlane(0.0, 0.0, Near, 0.0));
	}

	FVector DominantAxis(const double (&C)[3][3], const FVector& Seed)
	{
		FVector V = Seed.GetSafeNormal();
		for (int32 i = 0; i < 40; ++i)
		{
			const FVector Next(C[0][0] * V.X + C[0][1] * V.Y + C[0][2] * V.Z, C[1][0] * V.X + C[1][1] * V.Y + C[1][2] * V.Z,
				C[2][0] * V.X + C[2][1] * V.Y + C[2][2] * V.Z);
			if (Next.SizeSquared() < 1e-20) break;
			V = Next.GetUnsafeNormal();
		}
		return V;
	}

	/** Axes principaux de la glace (VehicleMirrors.FitPlane) : grand axe U, petit axe V, normale. Faux sans sommets lisibles. */
	bool FitPlane(const UStaticMesh* Mesh, FRacingMirror& Out)
	{
		const FStaticMeshRenderData* Data = Mesh->GetRenderData();
		if (!Data || Data->LODResources.Num() == 0 || (!Mesh->bAllowCPUAccess && FPlatformProperties::RequiresCookedData())) return false;
		const FPositionVertexBuffer& Buffer = Data->LODResources[0].VertexBuffers.PositionVertexBuffer;
		const int32 Num = static_cast<int32>(Buffer.GetNumVertices());
		if (Num < 3) return false;
		FVector Mean = FVector::ZeroVector;
		for (int32 i = 0; i < Num; ++i) Mean += FVector(Buffer.VertexPosition(i));
		Mean /= Num;
		double C[3][3] = {};
		for (int32 i = 0; i < Num; ++i)
		{
			const FVector D = FVector(Buffer.VertexPosition(i)) - Mean;
			for (int32 r = 0; r < 3; ++r)
				for (int32 c = 0; c < 3; ++c) C[r][c] += D[r] * D[c];
		}
		const FVector First = DominantAxis(C, FVector::ForwardVector + FVector(0.0, 0.01, 0.02));
		const double Lambda = First.X * (C[0][0] * First.X + C[0][1] * First.Y + C[0][2] * First.Z)
			+ First.Y * (C[1][0] * First.X + C[1][1] * First.Y + C[1][2] * First.Z)
			+ First.Z * (C[2][0] * First.X + C[2][1] * First.Y + C[2][2] * First.Z);
		for (int32 r = 0; r < 3; ++r)
			for (int32 c = 0; c < 3; ++c) C[r][c] -= Lambda * First[r] * First[c];
		// Graine quelconque : orthogonale au grand axe, elle pourrait tomber sur l'axe mince et ne jamais converger.
		FVector Seed(0.31, 0.79, 0.53);
		Seed -= First * (Seed | First);
		const FVector Second = DominantAxis(C, Seed);
		const FVector Normal = (First ^ Second).GetSafeNormal();
		if (Normal.IsNearlyZero()) return false;
		double MinU = MAX_dbl, MaxU = -MAX_dbl, MinV = MAX_dbl, MaxV = -MAX_dbl;
		for (int32 i = 0; i < Num; ++i)
		{
			const FVector D = FVector(Buffer.VertexPosition(i)) - Mean;
			MinU = FMath::Min(MinU, D | First); MaxU = FMath::Max(MaxU, D | First);
			MinV = FMath::Min(MinV, D | Second); MaxV = FMath::Max(MaxV, D | Second);
		}
		Out.Center = Mean + First * ((MinU + MaxU) * 0.5) + Second * ((MinV + MaxV) * 0.5);
		Out.U = First;
		Out.V = Second;
		Out.Normal = Normal;
		Out.HalfU = (MaxU - MinU) * 0.5;
		Out.HalfV = (MaxV - MinV) * 0.5;
		return true;
	}

	/** M^T Axis : axe monde exprimé pour un produit scalaire avec une position locale du maillage (échelle comprise). */
	FLinearColor LocalAxis(const FTransform& ToWorld, const FVector& Axis)
	{
		return FLinearColor(static_cast<float>(ToWorld.TransformVector(FVector::XAxisVector) | Axis),
			static_cast<float>(ToWorld.TransformVector(FVector::YAxisVector) | Axis),
			static_cast<float>(ToWorld.TransformVector(FVector::ZAxisVector) | Axis), 0.f);
	}

	void SetProjection(FRacingMirror& Mirror, const FTransform& ToWorld, const FVector& Origin, const FVector& Right, const FVector& Up,
		const FVector& Forward, const FLinearColor& Bounds, bool bScreen)
	{
		static const FName EyeName(TEXT("EyeLocal")), RightName(TEXT("AxisRight")), UpName(TEXT("AxisUp")), ForwardName(TEXT("AxisForward")),
			BoundsName(TEXT("Bounds")), ScreenName(TEXT("Screen"));
		Mirror.Material->SetVectorParameterValue(EyeName, FLinearColor(ToWorld.InverseTransformPosition(Origin)));
		Mirror.Material->SetVectorParameterValue(RightName, LocalAxis(ToWorld, Right));
		Mirror.Material->SetVectorParameterValue(UpName, LocalAxis(ToWorld, Up));
		Mirror.Material->SetVectorParameterValue(ForwardName, LocalAxis(ToWorld, Forward));
		Mirror.Material->SetVectorParameterValue(BoundsName, Bounds);
		Mirror.Material->SetScalarParameterValue(ScreenName, bScreen ? 1.f : 0.f);
	}
}

int32 URacingMirrors::Build(const rg_vehicle_visual_info& Visual, TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	Mirrors.Reset();
	int32 Enabled = 1;
	FParse::Value(FCommandLine::Get(), TEXT("rgmirrors="), Enabled);
	bEnabled = Enabled != 0;
	if (!bEnabled || !FApp::CanEverRender())
	{
		UE_LOG(LogRacingHost, Log, TEXT("RG_MIRROR coupes (%s)"), bEnabled ? TEXT("sans rendu") : TEXT("-rgmirrors=0"));
		return 0;
	}
	Master = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgMirror.M_RgMirror"));
	if (!Master)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_MIRROR M_RgMirror absent (lancer tools/unreal/build-materials.ps1)"));
		return 0;
	}
	Master->EnsureIsComplete();
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();
	CenterYawDeg = Visual.center_mirror_yaw_deg;
	CenterPitchDeg = Visual.center_mirror_pitch_deg;
	auto Holder = [&FindNode](const char* Utf8) -> USceneComponent*
	{
		if (!Utf8 || !*Utf8) return nullptr;
		FString Path = UTF8_TO_TCHAR(Utf8);
		int32 Slash = INDEX_NONE;
		if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
		USceneComponent* Node = FindNode(Path);
		if (!Node) UE_LOG(LogRacingHost, Warning, TEXT("RG_MIRROR noeud '%s' absent de nodes.json"), *Path);
		return Node;
	};
	AddHolder(Holder(Visual.center_mirror), true, false, Visual.center_mirror_is_camera != 0);
	for (int32 i = 0; i < Visual.side_mirror_count; ++i) AddHolder(Holder(Visual.side_mirrors[i]), false, true, false);
	// Écran de bord alimenté par la caméra arrière ; le rétroviseur central reste ce que dit centerMirrorMode.
	AddHolder(Holder(Visual.rear_camera_screen), false, false, true);
	UE_LOG(LogRacingHost, Log, TEXT("RG_MIRROR %d miroir(s)"), Mirrors.Num());
	return Mirrors.Num();
}

void URacingMirrors::AimOf(const FRacingMirror& Mirror, double CenterBodyY, const FRacingMirrorFrame& Frame, double& Yaw, double& Pitch) const
{
	// Réglages publiés (view.view.mirrors) ; sans eux (test, hôte ancien), réglage du véhicule pour le central seulement.
	Yaw = Pitch = 0.0;
	if (Frame.bHasSettings && !Mirror.bScreen)
	{
		// Portière : le côté se lit sur la position du miroir (Y de la caisse, négatif à gauche).
		const int32 Index = Mirror.bCenter ? 2 : (CenterBodyY < 0.0 ? 0 : 1);
		const rg_mirror_setting_view& Setting = Frame.Settings.items[Index];
		if (FMath::IsFinite(Setting.yaw_degrees) && FMath::IsFinite(Setting.pitch_degrees))
		{
			Yaw = Setting.yaw_degrees;
			Pitch = Setting.pitch_degrees;
		}
	}
	else if (Mirror.bCenter)
	{
		Yaw = CenterYawDeg;
		Pitch = CenterPitchDeg;
	}
	Yaw = FMath::Clamp(Yaw, -MaxCenterTotalDeg, MaxCenterTotalDeg);
	Pitch = FMath::Clamp(Pitch, -MaxCenterTotalDeg, MaxCenterTotalDeg);
}

void URacingMirrors::AddHolder(USceneComponent* Holder, bool bCenter, bool bDoor, bool bScreen)
{
	if (!Holder) return;
	TArray<USceneComponent*> Parts;
	Holder->GetChildrenComponents(true, Parts);
	Parts.Insert(Holder, 0);
	AActor* Owner = GetOwner();
	for (USceneComponent* Part : Parts)
	{
		UStaticMeshComponent* Mesh = Cast<UStaticMeshComponent>(Part);
		if (!Mesh || !Mesh->GetStaticMesh()) continue;
		const FBox Box = Mesh->GetStaticMesh()->GetBoundingBox();
		FRacingMirror Mirror;
		if (!Box.IsValid || !FitPlane(Mesh->GetStaticMesh(), Mirror))
		{
			UE_LOG(LogRacingHost, Warning, TEXT("RG_MIRROR maillage '%s' sans sommets lisibles"), *Mesh->GetName());
			continue;
		}
		Mirror.Mesh = Mesh;
		Mirror.bCenter = bCenter;
		Mirror.bDoor = bDoor;
		Mirror.bScreen = bScreen;
		for (int32 i = 0; i < 8; ++i)
			Mirror.Corners[i] = FVector(i & 1 ? Box.Max.X : Box.Min.X, i & 2 ? Box.Max.Y : Box.Min.Y, i & 4 ? Box.Max.Z : Box.Min.Z);
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot) Mirror.Originals.Add(Mesh->GetMaterial(Slot));

		Mirror.Target = NewObject<UTextureRenderTarget2D>(Owner);
		Mirror.Target->RenderTargetFormat = RTF_RGBA16f;
		Mirror.Target->ClearColor = FLinearColor::Black;
		Mirror.Target->AddressX = TA_Clamp;
		Mirror.Target->AddressY = TA_Clamp;
		Mirror.Target->bAutoGenerateMips = false;
		Mirror.Target->InitAutoFormat(Rows[2].Width, Rows[2].Height);

		USceneCaptureComponent2D* Capture = NewObject<USceneCaptureComponent2D>(Owner);
		Capture->SetupAttachment(Mesh);
		Capture->SetUsingAbsoluteLocation(true);
		Capture->SetUsingAbsoluteRotation(true);
		Capture->SetUsingAbsoluteScale(true);
		Capture->bCaptureEveryFrame = false;
		Capture->bCaptureOnMovement = false;
		Capture->bAlwaysPersistRenderingState = true;
		// Couleur finale linéaire (SceneColorHDR rend le sol et les tribunes noirs ici), sans effet de post-traitement : la
		// vue principale applique les siens.
		Capture->CaptureSource = ESceneCaptureSource::SCS_FinalColorHDR;
		Capture->TextureTarget = Mirror.Target;
		Capture->bUseCustomProjectionMatrix = true;
		Capture->ShowFlags.SetMotionBlur(false);
		Capture->ShowFlags.SetBloom(false);
		Capture->ShowFlags.SetColorGrading(false);
		Capture->ShowFlags.SetLocalExposure(false);
		Capture->ShowFlags.SetVignette(false);
		Capture->ShowFlags.SetGrain(false);
		Capture->ShowFlags.SetPostProcessMaterial(false);
		Capture->PostProcessBlendWeight = 1.f;
		FPostProcessSettings& Exposure = Capture->PostProcessSettings;
		Exposure.bOverride_AutoExposureMethod = true;
		Exposure.AutoExposureMethod = AEM_Manual;
		Exposure.bOverride_AutoExposureApplyPhysicalCameraExposure = true;
		Exposure.AutoExposureApplyPhysicalCameraExposure = false;
		Exposure.bOverride_AutoExposureBias = true;
		Exposure.AutoExposureBias = CaptureExposureBias;
		Capture->RegisterComponent();
		Mirror.Capture = Capture;

		Mirror.Material = UMaterialInstanceDynamic::Create(Master, Owner);
		Mirror.Material->SetTextureParameterValue(TEXT("MirrorTex"), Mirror.Target);
		Mirror.Material->SetScalarParameterValue(TEXT("Luminance"), CaptureLuminancePerUnit);
		Mesh->SetCastShadow(false);
		Mirrors.Add(Mirror);
	}
}

void URacingMirrors::ApplyQuality(int32 Quality)
{
	AppliedQuality = Quality;
	const FMirrorRow& Row = Rows[Quality];
	for (FRacingMirror& Mirror : Mirrors)
	{
		Mirror.Target->ResizeTarget(Row.Width, Row.Height);
		FPostProcessSettings& S = Mirror.Capture->PostProcessSettings;
		S.bOverride_DynamicGlobalIlluminationMethod = true;
		S.DynamicGlobalIlluminationMethod = Row.bLumen ? EDynamicGlobalIlluminationMethod::Lumen : EDynamicGlobalIlluminationMethod::None;
		S.bOverride_ReflectionMethod = true;
		S.ReflectionMethod = Row.bLumen ? EReflectionMethod::Lumen : EReflectionMethod::None;
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_MIRROR qualite=%d cible=%dx%d periode=%u %s lumen=%d"), Quality, Row.Width, Row.Height, Row.Period,
		Row.bCenterOnly ? TEXT("central seul") : TEXT("tous"), Row.bLumen ? 1 : 0);
}

void URacingMirrors::HideInCaptures()
{
	for (FRacingMirror& Mirror : Mirrors)
	{
		// Comme le calque exclu de Godot : aucune capture ne voit les glaces ; un reflet voit le reste de la voiture.
		for (const FRacingMirror& Other : Mirrors) Mirror.Capture->HideComponent(Other.Mesh);
		// Écran de caméra : la voiture du joueur est entièrement cachée.
		if (Mirror.bScreen) Mirror.Capture->HiddenActors.AddUnique(GetOwner());
		// Brins d'herbe : invisibles à l'échelle d'un rétroviseur.
		for (TActorIterator<ARacingGrass> It(GetWorld()); It; ++It) Mirror.Capture->HiddenActors.AddUnique(*It);
	}
}

void URacingMirrors::Show(FRacingMirror& Mirror, bool bOn)
{
	if (Mirror.bShown == bOn) return;
	Mirror.bShown = bOn;
	for (int32 Slot = 0; Slot < Mirror.Originals.Num(); ++Slot)
		Mirror.Mesh->SetMaterial(Slot, bOn ? static_cast<UMaterialInterface*>(Mirror.Material.Get()) : Mirror.Originals[Slot].Get());
}

void URacingMirrors::Present(const FRacingMirrorFrame& Frame)
{
	if (Mirrors.Num() == 0) return;
	const int32 Quality = FMath::Clamp(RacingRender::PresetOrSetting(RG_HOST_RENDER_SETTING_UNREAL_MIRROR_QUALITY, RacingRender::CurrentQuality()), 0, 3);
	if (Quality != AppliedQuality) ApplyQuality(Quality);
	const FMirrorRow& Row = Rows[Quality];
	if (Frame.bActive && !bHidden)
	{
		HideInCaptures();
		bHidden = true;
	}
	const bool bCapture = (Images++ % Row.Period) == 0;
	for (FRacingMirror& Mirror : Mirrors)
	{
		const bool bWanted = Frame.bActive && (!Row.bCenterOnly || Mirror.bCenter);
		if (!bWanted)
		{
			Show(Mirror, false);
			continue;
		}
		// Image sautée : la précédente reste, avec la projection (repère du maillage) qui l'a produite.
		if (!bCapture && Mirror.bShown) continue;
		const bool bOk = Mirror.bScreen ? UpdateScreen(Mirror, Frame) : UpdateReflection(Mirror, Frame);
		if (bOk) Mirror.Capture->CaptureSceneDeferred();
		Show(Mirror, bOk);
	}
}

bool URacingMirrors::UpdateReflection(FRacingMirror& Mirror, const FRacingMirrorFrame& Frame)
{
	const FTransform ToWorld = Mirror.Mesh->GetComponentTransform();
	const FTransform Body = GetOwner()->GetActorTransform();
	const FVector Center = ToWorld.TransformPosition(Mirror.Center);
	const FVector MeshNormal = ToWorld.ToMatrixWithScale().Inverse().GetTransposed().TransformVector(Mirror.Normal).GetSafeNormal();
	FVector EyeBody = Body.InverseTransformPositionNoScale(Frame.EyeWorld);
	FVector AimEyeBody = Frame.bHasRestingEye ? Frame.RestingEyeBody : EyeBody;
	const FVector CenterBody = Body.InverseTransformPositionNoScale(Center);
	if (Mirror.bCenter)
	{
		// Rétroviseur intérieur : vue prise du milieu de la voiture (l'œil est déplacé latéralement sur l'axe du miroir).
		const double Shift = CenterBody.Y - AimEyeBody.Y;
		EyeBody.Y += Shift;
		AimEyeBody.Y += Shift;
	}
	// Visée de Godot (AimNormal) : la glace renvoie le rayon de l'œil au repos droit vers l'arrière, puis tourne du réglage du véhicule.
	FVector Normal = MeshNormal;
	const FVector ToMirror = CenterBody - AimEyeBody;
	const FVector Aimed = (FVector::BackwardVector - ToMirror.GetSafeNormal()).GetSafeNormal();
	if (!ToMirror.IsNearlyZero() && !Aimed.IsNearlyZero())
	{
		double Yaw = 0.0, Pitch = 0.0;
		AimOf(Mirror, CenterBody.Y, Frame, Yaw, Pitch);
		const FQuat Turn = FQuat(FVector::UpVector, -FMath::DegreesToRadians(Yaw)) * FQuat(FVector::RightVector, FMath::DegreesToRadians(Pitch));
		Normal = Body.TransformVectorNoScale(Turn.RotateVector(Aimed)).GetSafeNormal();
	}
	const FVector Eye = Body.TransformPositionNoScale(EyeBody);
	double Distance = Normal | (Eye - Center);
	if (Distance < 0.0)
	{
		Normal = -Normal;
		Distance = -Distance;
	}
	if (Normal.IsNearlyZero() || !(Distance >= MinEyeDistanceCm)) return false;

	// L'œil réfléchi est derrière la glace et la regarde : son image, reprojetée sur le maillage, est le reflet.
	const FVector Reflected = Eye - Normal * (2.0 * Distance);
	const FRotationMatrix Basis(FRotationMatrix::MakeFromXZ(Normal, FVector::UpVector).Rotator());
	const FVector Right = Basis.GetUnitAxis(EAxis::Y), Up = Basis.GetUnitAxis(EAxis::Z);
	double MinX = MAX_dbl, MaxX = -MAX_dbl, MinY = MAX_dbl, MaxY = -MAX_dbl;
	for (const FVector& Corner : Mirror.Corners)
	{
		const FVector View = ToWorld.TransformPosition(Corner) - Reflected;
		const double Depth = View | Normal;
		if (Depth <= 1.0) return false;
		const double X = (View | Right) / Depth, Y = (View | Up) / Depth;
		MinX = FMath::Min(MinX, X); MaxX = FMath::Max(MaxX, X);
		MinY = FMath::Min(MinY, Y); MaxY = FMath::Max(MaxY, Y);
	}
	const double HalfW = (MaxX - MinX) * 0.5 * CenterMargin, HalfH = (MaxY - MinY) * 0.5 * CenterMargin;
	if (!(HalfW > 1e-5 && HalfH > 1e-5)) return false;
	const double MidX = (MinX + MaxX) * 0.5, MidY = (MinY + MaxY) * 0.5;
	MinX = MidX - HalfW; MaxX = MidX + HalfW; MinY = MidY - HalfH; MaxY = MidY + HalfH;

	Mirror.Capture->SetWorldLocationAndRotation(Reflected, Basis.Rotator());
	Mirror.Capture->FOVAngle = static_cast<float>(FMath::RadiansToDegrees(2.0 * FMath::Atan(HalfW)));
	Mirror.Capture->CustomProjectionMatrix = OffAxis(MinX, MaxX, MinY, MaxY, Distance + NearBiasCm);
	SetProjection(Mirror, ToWorld, Reflected, Right, Up, Normal,
		FLinearColor(static_cast<float>(MinX), static_cast<float>(MaxX), static_cast<float>(MinY), static_cast<float>(MaxY)), false);
	if (!Mirror.bLogged)
	{
		Mirror.bLogged = true;
		const FVector MeshFacing = (MeshNormal | Normal) < 0.0 ? -MeshNormal : MeshNormal;
		UE_LOG(LogRacingHost, Log, TEXT("RG_MIRROR reflet '%s' %s distance=%.1f cm champ=%.1f x %.1f deg ecart_normale_maillage=%.1f deg"),
			*Mirror.Mesh->GetName(), Mirror.bCenter ? TEXT("central") : TEXT("portiere"), Distance,
			FMath::RadiansToDegrees(2.0 * FMath::Atan(HalfW)), FMath::RadiansToDegrees(2.0 * FMath::Atan(HalfH)),
			FMath::RadiansToDegrees(FMath::Acos(FMath::Clamp(MeshFacing | Normal, -1.0, 1.0))));
	}
	return true;
}

bool URacingMirrors::UpdateScreen(FRacingMirror& Mirror, const FRacingMirrorFrame& Frame)
{
	const FTransform ToWorld = Mirror.Mesh->GetComponentTransform();
	const FTransform Body = GetOwner()->GetActorTransform();
	const FVector Center = ToWorld.TransformPosition(Mirror.Center);
	FVector U = ToWorld.TransformVector(Mirror.U), V = ToWorld.TransformVector(Mirror.V);
	const double HalfU = U.Size() * Mirror.HalfU, HalfV = V.Size() * Mirror.HalfV;
	const FVector ToScreen = Center - Frame.EyeWorld;
	if (!(HalfU > 0.01 && HalfV > 0.01) || ToScreen.SizeSquared() < 0.01) return false;
	U.Normalize();
	V.Normalize();
	if ((U | (FVector::UpVector ^ ToScreen)) < 0.0) U = -U;   // vers la droite du spectateur
	if ((V | FVector::UpVector) < 0.0) V = -V;

	// Caméra arrière : visée vers l'arrière, 6 deg vers le bas ; lacet positif vers la droite, tangage positif vers le haut.
	double ScreenYaw = CenterYawDeg, ScreenPitch = CenterPitchDeg;
	if (Frame.bHasSettings)
	{
		const rg_mirror_setting_view& Setting = Frame.Settings.items[3];
		if (FMath::IsFinite(Setting.yaw_degrees) && FMath::IsFinite(Setting.pitch_degrees)) { ScreenYaw = Setting.yaw_degrees; ScreenPitch = Setting.pitch_degrees; }
	}
	const FRotator Local(ScreenBasePitchDeg + ScreenPitch, 180.0 - ScreenYaw, 0.0);
	Mirror.Capture->SetWorldLocationAndRotation(Body.TransformPositionNoScale(Frame.RearCameraBody), Body.GetRotation() * Local.Quaternion());
	const double HalfH = FMath::Tan(FMath::DegreesToRadians(ScreenVerticalFovDeg) * 0.5), HalfW = HalfH * HalfU / HalfV;
	Mirror.Capture->FOVAngle = static_cast<float>(FMath::RadiansToDegrees(2.0 * FMath::Atan(HalfW)));
	Mirror.Capture->CustomProjectionMatrix = OffAxis(-HalfW, HalfW, -HalfH, HalfH, ScreenNearCm);
	SetProjection(Mirror, ToWorld, Center, U / HalfU, V / HalfV, FVector::ZeroVector, FLinearColor(0.f, 0.f, 0.f, 0.f), true);
	if (!Mirror.bLogged)
	{
		Mirror.bLogged = true;
		UE_LOG(LogRacingHost, Log, TEXT("RG_MIRROR ecran '%s' %.1f x %.1f cm"), *Mirror.Mesh->GetName(), HalfU * 2.0, HalfV * 2.0);
	}
	return true;
}
