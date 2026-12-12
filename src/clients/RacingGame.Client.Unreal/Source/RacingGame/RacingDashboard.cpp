#include "RacingGameStrict.h"
#include "RacingDashboard.h"
#include "RacingHostSettings.h"
#include "Components/MeshComponent.h"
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
	/** Luminance d'un voyant par unité d'intensité publiée, comme l'incandescence des disques. */
	constexpr float LightNitsPerIntensity = 200.f;
}

int32 URacingDashboard::Build(const rg_vehicle_visual_info& Visual, const FString& PackageDirectory,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	Targets.Reset();
	Materials.Reset();
	Screens.Reset();
	ScreenIsSecond.Reset();
	MainScreen = INDEX_NONE;
	bDrawn = false;
	BuildLights(Visual, FindNode);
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
	AddScreen(Visual.dashboard, TEXT("dashboard"), true, PackageDirectory, FindNode);
	AddScreen(Visual.lap_timer, TEXT("lap_timer"), false, PackageDirectory, FindNode);
	return Screens.Num();
}

void URacingDashboard::BuildLights(const rg_vehicle_visual_info& Visual, TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	LightMaterials.Reset();
	LightsShown.Reset();
	if (!FApp::CanEverRender() || Visual.dashboard_light_count <= 0 || !Visual.dashboard_light_nodes) return;
	UMaterialInterface* Trim = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgCarTrim.M_RgCarTrim"));
	if (!Trim)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_DASH M_RgCarTrim absent (lancer tools/unreal/build-materials.ps1) : voyants non pilotes"));
		return;
	}
	int32 Missing = 0;
	for (int32 i = 0; i < Visual.dashboard_light_count; ++i)
	{
		FString Path = UTF8_TO_TCHAR(Visual.dashboard_light_nodes[i] ? Visual.dashboard_light_nodes[i] : "");
		int32 Slash = INDEX_NONE;
		if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
		TArray<USceneComponent*> Parts;
		if (USceneComponent* Node = Path.IsEmpty() ? nullptr : FindNode(Path))
		{
			Node->GetChildrenComponents(true, Parts);
			Parts.Insert(Node, 0);
		}
		// Instance propre au voyant, opaque et sombre éteint : le matériau importé peut être translucide et masquer l'émission.
		UMaterialInstanceDynamic* Material = nullptr;
		for (USceneComponent* Part : Parts)
		{
			UMeshComponent* Mesh = Cast<UMeshComponent>(Part);
			if (!Mesh) continue;
			if (!Material)
			{
				Material = UMaterialInstanceDynamic::Create(Trim, this);
				Material->SetVectorParameterValue(TEXT("BaseColor"), FLinearColor(0.04f, 0.04f, 0.04f));
				Material->SetVectorParameterValue(TEXT("EmissiveFactor"), FLinearColor::Black);
			}
			for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot) Mesh->SetMaterial(Slot, Material);
		}
		Missing += Material ? 0 : 1;
		LightMaterials.Add(Material);
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_DASH voyants : %d, %d sans maillage"), LightMaterials.Num(), Missing);
}

void URacingDashboard::SetNightGain(float Gain)
{
	if (Gain == NightGain) return;
	NightGain = Gain;
	for (UMaterialInstanceDynamic* Material : Materials)
		if (Material) Material->SetScalarParameterValue(TEXT("Nits"), Nits * NightGain);
	// Les voyants sont réécrits à la prochaine image : l'état mémorisé est invalidé.
	for (rg_dash_led_view& Led : LightsShown) Led = rg_dash_led_view{};
}

void URacingDashboard::PresentLights(const rg_frame_view& View)
{
	const int32 Count = FMath::Min<int32>(LightMaterials.Num(), View.dash_screen.light_count);
	const bool bFirst = LightsShown.Num() != Count;
	if (bFirst) LightsShown.SetNumZeroed(Count);
	for (int32 i = 0; i < Count; ++i)
	{
		const rg_dash_led_view& Led = View.dash_screen.lights.items[i];
		rg_dash_led_view& Last = LightsShown[i];
		if (!LightMaterials[i] || (!bFirst && Last.lit == Led.lit && Last.intensity == Led.intensity && Last.r == Led.r && Last.g == Led.g && Last.b == Led.b))
			continue;
		Last = Led;
		// Couleur sRGB du manifeste, convertie en linéaire comme l'émission de Godot.
		const FLinearColor Color(FColor(static_cast<uint8>(FMath::RoundToInt(Led.r * 255.f)), static_cast<uint8>(FMath::RoundToInt(Led.g * 255.f)),
			static_cast<uint8>(FMath::RoundToInt(Led.b * 255.f))));
		LightMaterials[i]->SetVectorParameterValue(TEXT("EmissiveFactor"), Color);
		LightMaterials[i]->SetScalarParameterValue(TEXT("EmissiveStrength"), Led.intensity * LightNitsPerIntensity * NightGain);
	}
}

bool URacingDashboard::AddScreen(const rg_display_info& Info, const TCHAR* Label, bool bMain, const FString& PackageDirectory,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	if (!Info.node || !*Info.node || Info.width_px <= 0 || Info.height_px <= 0) return false;
	TUniquePtr<FRacingDashScreen> Screen;
	if (bDebug) Screen = FRacingDashScreen::CreateChecker();
	else if (Info.screen) Screen = MakeUnique<FRacingDashScreen>(Info, PackageDirectory);
	if (!Screen)
	{
		UE_LOG(LogRacingHost, Log, TEXT("RG_DASH %s : ecran sans description, texture du modele gardee"), Label);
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
	if (Screens.IsEmpty()) Target->OnCanvasRenderTargetUpdate.AddDynamic(this, &URacingDashboard::PaintFirst);
	else Target->OnCanvasRenderTargetUpdate.AddDynamic(this, &URacingDashboard::PaintSecond);

	UMaterialInstanceDynamic* Material = UMaterialInstanceDynamic::Create(Master, this);
	Material->SetTextureParameterValue(TEXT("ScreenTex"), Target);
	Material->SetVectorParameterValue(TEXT("UvOrigin"), FLinearColor(Info.uv_origin[0], Info.uv_origin[1], 0.f, 0.f));
	Material->SetVectorParameterValue(TEXT("UvSize"), FLinearColor(Info.uv_size[0], Info.uv_size[1], 0.f, 0.f));
	Material->SetScalarParameterValue(TEXT("Transposed"), Info.uv_transposed ? 1.f : 0.f);
	Material->SetScalarParameterValue(TEXT("Nits"), Nits * NightGain);
	int32 Slots = 0;
	for (UStaticMeshComponent* Mesh : Meshes)
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot, ++Slots) Mesh->SetMaterial(Slot, Material);

	if (bMain) MainScreen = Screens.Num();
	Targets.Add(Target);
	Materials.Add(Material);
	ScreenIsSecond.Add(!bMain);
	Screens.Add(MoveTemp(Screen));
	UE_LOG(LogRacingHost, Log, TEXT("RG_DASH %s : %s %dx%d, %d page(s), %d maillage(s), %d emplacement(s), uv origine (%.4f, %.4f) taille (%.4f, %.4f) transpose %d, %.0f nits"),
		Label, bDebug ? TEXT("damier") : TEXT("ecran decrit"), Info.width_px, Info.height_px, Info.page_count, Meshes.Num(), Slots,
		Info.uv_origin[0], Info.uv_origin[1], Info.uv_size[0], Info.uv_size[1], Info.uv_transposed, Nits);
	return true;
}

void URacingDashboard::Present(const rg_frame_view& View, bool bInterior)
{
	PresentLights(View);
	if (Screens.IsEmpty() || (bDrawn && !bInterior)) return;
	const double Now = FPlatformTime::Seconds();
	for (int32 i = 0; i < Screens.Num(); ++i) Screens[i]->Present(View.dash_screen, ScreenIsSecond[i], Now);
	if (bDrawn && Now < NextDrawSeconds) return;
	// Cadence de 30 Hz sans rattrapage après une image longue.
	NextDrawSeconds = FMath::Max(NextDrawSeconds + RedrawSeconds, Now);
	bDrawn = true;
	for (UCanvasRenderTarget2D* Target : Targets) Target->FastUpdateResource();
}

void URacingDashboard::Notify(const FString& Message)
{
	if (Screens.IsValidIndex(MainScreen)) Screens[MainScreen]->Notify(Message, FPlatformTime::Seconds());
}

void URacingDashboard::Paint(int32 Screen, UCanvas* Canvas, int32 Width, int32 Height)
{
	if (!Canvas || !Screens.IsValidIndex(Screen)) return;
	Screens[Screen]->Draw(*Canvas, static_cast<float>(Width), static_cast<float>(Height));
}
