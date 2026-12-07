#include "RacingGameStrict.h"
#include "RacingWindscreen.h"
#include "RacingCarWipers.h"
#include "RacingHostSettings.h"
#include "CanvasItem.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/Canvas.h"
#include "Engine/StaticMesh.h"
#include "Engine/Texture2D.h"
#include "Engine/TextureRenderTarget2D.h"
#include "Kismet/KismetRenderingLibrary.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/App.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "ShaderCompiler.h"

namespace
{
	constexpr int32 TargetWidth = 2048;   // WindscreenRain.TexW
	const FLinearColor DryTarget(0.5f, 0.5f, 0.f, 0.f);   // pente nulle, aucun masque

	FTransform ToModel(const USceneComponent* Component, const USceneComponent* Model)
	{
		FTransform Result = FTransform::Identity;
		for (const USceneComponent* C = Component; C && C != Model; C = C->GetAttachParent()) Result = Result * C->GetRelativeTransform();
		return Result;
	}

	UMaterialInterface* LoadCarMaterial(const TCHAR* Name)
	{
		UMaterialInterface* Material = LoadObject<UMaterialInterface>(nullptr, *FString::Printf(TEXT("/Game/Generated/Materials/Car/%s.%s"), Name, Name));
		if (!Material)
		{
			UE_LOG(LogRacingHost, Warning, TEXT("RG_WINDSCREEN %s absent (lancer tools/unreal/build-materials.ps1)"), Name);
			return nullptr;
		}
		Material->EnsureIsComplete();
		return Material;
	}
}

bool FRacingWindscreen::Create(UObject* Owner, const TArray<UStaticMeshComponent*>& InPanes, const USceneComponent* Model, double Factor,
	const FVector& OriginCm, const FRacingCarWipers& Wipers)
{
	Panes.Reset();
	Overlays.Reset();
	bPending = false;
	bOverlayOn = false;
	FBox Bounds(ForceInit);
	for (const UStaticMeshComponent* Pane : InPanes)
		if (Pane && Pane->GetStaticMesh()) Bounds += Pane->GetStaticMesh()->GetBoundingBox().TransformBy(ToModel(Pane, Model));
	if (!Bounds.IsValid || !(Factor > 0.0)) return false;

	// Repère de la vitre (WindscreenRain.Create), repère du modèle importé : origine au coin bas avant gauche, x vers la droite,
	// y le long de la pente, du bord bas (avant) au bord haut (arrière). Mètres : cm importés * facteur / 100.
	const FVector Size = Bounds.GetSize();
	const FVector Origin(Bounds.Max.X, Bounds.Min.Y, Bounds.Min.Z);
	const double Slope = FMath::Sqrt(Size.X * Size.X + Size.Z * Size.Z);
	const double Meters = Factor / 100.0;
	const double Width = Size.Y * Meters, Height = Slope * Meters;
	if (!(Width > 1e-4 && Height > 1e-4)) return false;
	const FVector AxisX(0.0, 1.0, 0.0), AxisY(-Size.X / Slope, 0.0, Size.Z / Slope);
	auto ToGlass = [&](const FVector& Point) { return FVector2D((Point - Origin) | AxisX, (Point - Origin) | AxisY) * Meters; };

	Frame = {};
	Frame.struct_size = sizeof(rg_windscreen_frame);
	Frame.width_m = static_cast<float>(Width);
	Frame.height_m = static_cast<float>(Height);
	Frame.inclination_rad = static_cast<float>(FMath::Atan2(Size.Z, Size.X));
	Frame.blade_count = FMath::Min(Wipers.Num(), RG_MAX_WIPER_BLADES);
	for (int32 i = 0; i < Frame.blade_count; ++i)
	{
		FVector Pivot, Arm0, Arm1;
		if (!Wipers.BladeInModel(i, Model, Pivot, Arm0, Arm1)) { Frame.blade_count = 0; break; }
		// Angle 0 = pose modélisée du bras ; le sens des angles croissants se lit sur une seconde direction.
		const FVector2D P = ToGlass(Pivot), Zero = (ToGlass(Pivot + Arm0) - P).GetSafeNormal(), Turned = ToGlass(Pivot + Arm1) - P;
		rg_windscreen_blade& Blade = Frame.blades[i];
		Blade.pivot_x_m = static_cast<float>(P.X);
		Blade.pivot_y_m = static_cast<float>(P.Y);
		Blade.zero_x = static_cast<float>(Zero.X);
		Blade.zero_y = static_cast<float>(Zero.Y);
		Blade.sense = (Zero ^ Turned) >= 0.0 ? 1.f : -1.f;
		UE_LOG(LogRacingHost, Log, TEXT("RG_WINDSCREEN balai %d pivot=(%.2f, %.2f) m zero=(%.2f, %.2f) sens=%.0f"), i,
			Blade.pivot_x_m, Blade.pivot_y_m, Blade.zero_x, Blade.zero_y, Blade.sense);
	}
	bPending = true;
	UE_LOG(LogRacingHost, Log, TEXT("RG_WINDSCREEN vitre %.3f x %.3f m inclinaison=%.1f deg balais=%d maillages=%d"), Width, Height,
		FMath::RadiansToDegrees(Frame.inclination_rad), Frame.blade_count, InPanes.Num());
	if (!FApp::CanEverRender()) return true;

	UMaterialInterface* Overlay = LoadCarMaterial(TEXT("M_RgWindscreen"));
	UMaterialInterface* Drop = LoadCarMaterial(TEXT("M_RgWindscreenDrop"));
	if (!Overlay || !Drop) return true;
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();

	const int32 TargetHeight = FMath::Clamp(FMath::RoundToInt(TargetWidth * Height / Width), 64, 2048);
	DropTarget = NewObject<UTextureRenderTarget2D>(Owner);
	DropTarget->RenderTargetFormat = RTF_RGBA16f;
	DropTarget->ClearColor = DryTarget;
	DropTarget->AddressX = TA_Clamp;
	DropTarget->AddressY = TA_Clamp;
	DropTarget->bAutoGenerateMips = false;
	DropTarget->InitAutoFormat(TargetWidth, TargetHeight);
	DropTarget->UpdateResourceImmediate(true);
	DropMaterial = UMaterialInstanceDynamic::Create(Drop, Owner);
	int32 Debug = 0;
	FParse::Value(FCommandLine::Get(), TEXT("rgwindscreendebug="), Debug);
	bDebug = Debug != 0;   // 1 : damier UV ; 2 : masque des gouttes

	for (UStaticMeshComponent* Pane : InPanes)
	{
		if (!Pane || !Pane->GetStaticMesh()) continue;
		// u et v sont affines dans la position locale du maillage : gradient et valeur à l'origine.
		const FTransform Local = ToModel(Pane, Model);
		auto Uv = [&](const FVector& Point)
		{
			const FVector2D G = ToGlass(Local.TransformPosition(Point));
			return FVector2D(G.X / Width, 1.0 - G.Y / Height);
		};
		const FVector2D At0 = Uv(FVector::ZeroVector), Dx = (Uv(FVector(100, 0, 0)) - At0) / 100.0, Dy = (Uv(FVector(0, 100, 0)) - At0) / 100.0,
			Dz = (Uv(FVector(0, 0, 100)) - At0) / 100.0;
		UMaterialInstanceDynamic* Instance = UMaterialInstanceDynamic::Create(Overlay, Owner);
		Instance->SetVectorParameterValue(TEXT("UPlane"), FLinearColor(Dx.X, Dy.X, Dz.X, At0.X));
		Instance->SetVectorParameterValue(TEXT("VPlane"), FLinearColor(Dx.Y, Dy.Y, Dz.Y, At0.Y));
		Instance->SetVectorParameterValue(TEXT("GlassSize"), FLinearColor(Width, Height, 0.0));
		Instance->SetScalarParameterValue(TEXT("Debug"), static_cast<float>(Debug));
		Instance->SetTextureParameterValue(TEXT("DropTex"), DropTarget);
		Panes.Add(Pane);
		Overlays.Add(Instance);
	}
	UKismetRenderingLibrary::ClearRenderTarget2D(Owner, DropTarget, DryTarget);
	if (bDebug) SetOverlay(true);
	return true;
}

void FRacingWindscreen::SetOverlay(bool bOn)
{
	if (bOn == bOverlayOn) return;
	bOverlayOn = bOn;
	for (int32 i = 0; i < Panes.Num(); ++i)
		if (Panes[i]) Panes[i]->SetOverlayMaterial(bOn ? Overlays[i].Get() : nullptr);
}

void FRacingWindscreen::Present(UObject* WorldContext, const rg_windscreen_water* Water)
{
	if (Overlays.IsEmpty()) return;
	const bool bWet = Water && Water->wet != 0;
	if (bWet)
	{
		DrawDrops(WorldContext, *Water);
		UploadFilm(*Water);
		// Preuve que l'eau de l'hôte arrive en jeu : première image mouillée, puis toutes les 300.
		if (WetImages++ % 300 == 0)
			UE_LOG(LogRacingHost, Log, TEXT("RG_WINDSCREEN eau gouttes=%d image=%d"), Water->drop_count, WetImages);
	}
	// Superposition retirée tant que la vitre est sèche : une séance sèche ne paie rien.
	SetOverlay(bWet || bDebug);
}

void FRacingWindscreen::DrawDrops(UObject* WorldContext, const rg_windscreen_water& Water)
{
	UKismetRenderingLibrary::ClearRenderTarget2D(WorldContext, DropTarget, DryTarget);
	if (Water.drop_count <= 0 || !Water.drops) return;
	const float PixelsPerMeter = DropTarget->SizeX / Frame.width_m;
	TArray<FCanvasUVTri> Triangles;
	Triangles.SetNum(Water.drop_count * 2);
	for (int32 i = 0; i < Water.drop_count; ++i)
	{
		const rg_windscreen_drop& Drop = Water.drops[i];
		const float Half = Drop.radius_m * PixelsPerMeter;
		const FVector2D Center(Drop.x_m * PixelsPerMeter, (1.f - Drop.y_m / Frame.height_m) * DropTarget->SizeY);
		const FVector2D A = Center + FVector2D(-Half, -Half), B = Center + FVector2D(Half, -Half), C = Center + FVector2D(Half, Half),
			D = Center + FVector2D(-Half, Half);
		FCanvasUVTri& First = Triangles[2 * i];
		First.V0_Pos = A; First.V1_Pos = B; First.V2_Pos = C;
		First.V0_UV = FVector2D(0, 0); First.V1_UV = FVector2D(1, 0); First.V2_UV = FVector2D(1, 1);
		FCanvasUVTri& Second = Triangles[2 * i + 1];
		Second.V0_Pos = A; Second.V1_Pos = C; Second.V2_Pos = D;
		Second.V0_UV = FVector2D(0, 0); Second.V1_UV = FVector2D(1, 1); Second.V2_UV = FVector2D(0, 1);
		for (FCanvasUVTri* Tri : { &First, &Second }) Tri->V0_Color = Tri->V1_Color = Tri->V2_Color = FLinearColor::White;
	}
	UCanvas* Canvas = nullptr;
	FVector2D Size;
	FDrawToRenderTargetContext Context;
	UKismetRenderingLibrary::BeginDrawCanvasToRenderTarget(WorldContext, DropTarget, Canvas, Size, Context);
	if (Canvas) Canvas->K2_DrawMaterialTriangle(DropMaterial, MoveTemp(Triangles));
	UKismetRenderingLibrary::EndDrawCanvasToRenderTarget(WorldContext, Context);
}

void FRacingWindscreen::UploadFilm(const rg_windscreen_water& Water)
{
	const int32 X = Water.film_cells_x, Y = Water.film_cells_y;
	if (X <= 0 || Y <= 0 || !Water.film_um) return;
	if (!Film || Film->GetSizeX() != X || Film->GetSizeY() != Y)
	{
		Film = UTexture2D::CreateTransient(X, Y, PF_R32_FLOAT);
		if (!Film) return;
		Film->SRGB = false;
		Film->Filter = TF_Bilinear;
		Film->AddressX = TA_Clamp;
		Film->AddressY = TA_Clamp;
		Film->UpdateResource();
		for (UMaterialInstanceDynamic* Instance : Overlays) Instance->SetTextureParameterValue(TEXT("WaterFilmTex"), Film);
	}
	const SIZE_T Bytes = static_cast<SIZE_T>(X) * Y * sizeof(float);
	uint8* Copy = static_cast<uint8*>(FMemory::Malloc(Bytes));
	FMemory::Memcpy(Copy, Water.film_um, Bytes);
	FUpdateTextureRegion2D* Region = new FUpdateTextureRegion2D(0, 0, 0, 0, X, Y);
	Film->UpdateTextureRegions(0, 1, Region, X * sizeof(float), sizeof(float), Copy,
		[](uint8* Data, const FUpdateTextureRegion2D* Regions) { FMemory::Free(Data); delete Regions; });
}
