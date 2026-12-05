#include "RacingDashboard.h"
#include "RacingHostSettings.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/Canvas.h"
#include "Engine/CanvasRenderTarget2D.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/App.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "ShaderCompiler.h"

namespace
{
	constexpr double RedrawSeconds = 1.0 / 30.0;
}

int32 URacingDashboard::Build(const rg_vehicle_visual_info& Visual, TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	Targets.Reset();
	Materials.Reset();
	Layouts.Reset();
	MainScreen = INDEX_NONE;
	bDrawn = false;
	if (!FApp::CanEverRender() || (!Visual.dashboard.node && !Visual.lap_timer.node)) return 0;
	int32 Debug = 0;
	FParse::Value(FCommandLine::Get(), TEXT("rgdashdebug="), Debug);
	bDebug = Debug != 0;
	FParse::Value(FCommandLine::Get(), TEXT("rgdashnits="), Nits);
	Master = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgDashScreen.M_RgDashScreen"));
	if (!Master)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_DASH M_RgDashScreen absent (lancer tools/unreal/build-materials.ps1)"));
		return 0;
	}
	Master->EnsureIsComplete();
	if (GShaderCompilingManager) GShaderCompilingManager->FinishAllCompilation();
	FRacingDashLimits Limits;
	Limits.FuelDensityKgPerLiter = Visual.fuel_density_kg_per_l;
	Limits.PitLimitKph = Visual.pit_limit_kph;
	AddScreen(Visual.dashboard, TEXT("dashboard"), true, Limits, FindNode);
	AddScreen(Visual.lap_timer, TEXT("lap_timer"), false, Limits, FindNode);
	return Layouts.Num();
}

bool URacingDashboard::AddScreen(const rg_display_info& Info, const TCHAR* Label, bool bMain, const FRacingDashLimits& Limits,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	if (!Info.node || !*Info.node || Info.width_px <= 0 || Info.height_px <= 0) return false;
	const FString LayoutName = UTF8_TO_TCHAR(Info.layout ? Info.layout : "");
	TArray<FString> Pages;
	for (int32 i = 0; i < Info.page_count; ++i) Pages.Add(UTF8_TO_TCHAR(Info.pages[i]));
	TUniquePtr<FRacingDashLayout> Layout = bDebug ? FRacingDashLayout::CreateChecker()
		: FRacingDashLayout::Create(LayoutName, Pages, UTF8_TO_TCHAR(Info.first_page ? Info.first_page : ""), Limits);
	if (!Layout)
	{
		UE_LOG(LogRacingHost, Log, TEXT("RG_DASH %s : mise en page '%s' non portee, texture du modele gardee"), Label, *LayoutName);
		return false;
	}
	FString Path = UTF8_TO_TCHAR(Info.node);
	int32 Slash = INDEX_NONE;
	if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
	USceneComponent* Node = FindNode(Path);
	TArray<USceneComponent*> Parts;
	if (Node)
	{
		Node->GetChildrenComponents(true, Parts);
		Parts.Insert(Node, 0);
	}
	TArray<UStaticMeshComponent*> Meshes;
	for (USceneComponent* Part : Parts)
		if (UStaticMeshComponent* Mesh = Cast<UStaticMeshComponent>(Part)) Meshes.Add(Mesh);
	if (Meshes.IsEmpty())
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_DASH %s : noeud '%s' %s"), Label, *Path, Node ? TEXT("sans maillage") : TEXT("absent de nodes.json"));
		return false;
	}

	UCanvasRenderTarget2D* Target = UCanvasRenderTarget2D::CreateCanvasRenderTarget2D(this, UCanvasRenderTarget2D::StaticClass(),
		Info.width_px, Info.height_px);
	// Gamma 1 : les couleurs sRGB de la mise en page sont écrites (et mélangées) telles quelles, comme dans la fenêtre de Godot.
	Target->ClearColor = FLinearColor::Black;
	Target->TargetGamma = 1.f;
	Target->InitCustomFormat(Info.width_px, Info.height_px, PF_B8G8R8A8, true);
	if (Layouts.IsEmpty()) Target->OnCanvasRenderTargetUpdate.AddDynamic(this, &URacingDashboard::PaintFirst);
	else Target->OnCanvasRenderTargetUpdate.AddDynamic(this, &URacingDashboard::PaintSecond);

	UMaterialInstanceDynamic* Material = UMaterialInstanceDynamic::Create(Master, this);
	Material->SetTextureParameterValue(TEXT("ScreenTex"), Target);
	Material->SetVectorParameterValue(TEXT("UvOrigin"), FLinearColor(Info.uv_origin[0], Info.uv_origin[1], 0.f, 0.f));
	Material->SetVectorParameterValue(TEXT("UvSize"), FLinearColor(Info.uv_size[0], Info.uv_size[1], 0.f, 0.f));
	Material->SetScalarParameterValue(TEXT("Transposed"), Info.uv_transposed ? 1.f : 0.f);
	Material->SetScalarParameterValue(TEXT("Nits"), Nits);
	int32 Slots = 0;
	for (UStaticMeshComponent* Mesh : Meshes)
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot, ++Slots) Mesh->SetMaterial(Slot, Material);

	if (bMain) MainScreen = Layouts.Num();
	Targets.Add(Target);
	Materials.Add(Material);
	Layouts.Add(MoveTemp(Layout));
	UE_LOG(LogRacingHost, Log, TEXT("RG_DASH %s : %s '%s' %dx%d, %d maillage(s), %d emplacement(s), uv origine (%.4f, %.4f) taille (%.4f, %.4f) transpose %d, %.0f nits"),
		Label, bDebug ? TEXT("damier pour") : TEXT("mise en page"), *LayoutName, Info.width_px, Info.height_px, Meshes.Num(), Slots,
		Info.uv_origin[0], Info.uv_origin[1], Info.uv_size[0], Info.uv_size[1], Info.uv_transposed, Nits);
	return true;
}

void URacingDashboard::Present(const rg_frame_view& View, bool bInterior)
{
	if (Layouts.IsEmpty() || (bDrawn && !bInterior)) return;
	const double Now = FPlatformTime::Seconds();
	FRacingDashData Data;
	Data.Signals = View.dashboard;
	Data.Stage = View.stage;
	Data.Tyres = View.tyres;
	for (const TUniquePtr<FRacingDashLayout>& Layout : Layouts) Layout->Present(Data, Now);
	if (bDrawn && Now < NextDrawSeconds) return;
	// Cadence de 30 Hz sans rattrapage après une image longue.
	NextDrawSeconds = FMath::Max(NextDrawSeconds + RedrawSeconds, Now);
	bDrawn = true;
	for (UCanvasRenderTarget2D* Target : Targets) Target->FastUpdateResource();
}

void URacingDashboard::StepPage(int32 Delta)
{
	if (!Layouts.IsValidIndex(MainScreen)) return;
	Layouts[MainScreen]->StepPage(Delta);
	UE_LOG(LogRacingHost, Log, TEXT("RG_DASH page '%s'"), *Layouts[MainScreen]->CurrentPage());
}

void URacingDashboard::Notify(const FString& Message)
{
	if (Layouts.IsValidIndex(MainScreen)) Layouts[MainScreen]->Notify(Message, FPlatformTime::Seconds());
}

void URacingDashboard::Paint(int32 Screen, UCanvas* Canvas, int32 Width, int32 Height)
{
	if (!Canvas || !Layouts.IsValidIndex(Screen)) return;
	FRacingDashPainter Painter(*Canvas, static_cast<float>(Width), static_cast<float>(Height));
	Layouts[Screen]->Draw(Painter);
}
