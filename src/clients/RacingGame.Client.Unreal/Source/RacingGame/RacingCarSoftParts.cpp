#include "RacingGameStrict.h"
#include "RacingCarSoftParts.h"
#include "RacingHostSettings.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Materials/Material.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

void FRacingCarSoftParts::Create(UObject* Outer, USceneComponent* Root, bool bNet, double Factor,
	TArray<TObjectPtr<UMaterialInstanceDynamic>>& Body, TArray<TObjectPtr<UMaterialInstanceDynamic>>& Cabin)
{
	if (!Root || !(Factor > 0.0)) return;
	ModelCmPerMeter = 100.0 / Factor;
	const TCHAR* What = bNet ? TEXT("filet") : TEXT("harnais");
	UMaterialInterface* Soft = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgCarTrimSoft.M_RgCarTrimSoft"));
	if (!Soft)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR %s : M_RgCarTrimSoft absent (tools/unreal/build-materials.ps1)"), What);
		return;
	}
	TArray<USceneComponent*> Found;
	Root->GetChildrenComponents(true, Found);
	Found.Insert(Root, 0);
	TArray<TWeakObjectPtr<UMaterialInstanceDynamic>>& Pieces = bNet ? Net : Harness;
	int32 Rigid = 0;
	for (USceneComponent* Component : Found)
	{
		UStaticMeshComponent* Mesh = Cast<UStaticMeshComponent>(Component);
		if (!Mesh || !Mesh->GetStaticMesh()) continue;
		// Boîte du maillage (repère local, cm) : x, y glTF = x, z ici (y haut glTF = z ici, z glTF = y ici).
		const FBox Box = Mesh->GetStaticMesh()->GetBoundingBox();
		const FVector Size = Box.GetSize();
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
		{
			UMaterialInterface* Source = Mesh->GetMaterial(Slot);
			const UMaterial* Master = Source ? Source->GetMaterial() : nullptr;
			if (!Master || Master->GetName() != TEXT("M_RgCarTrim"))
			{
				++Rigid;
				UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR %s : %s emplacement %d hors M_RgCarTrim (%s), laisse rigide"), What,
					*Mesh->GetName(), Slot, Master ? *Master->GetName() : TEXT("aucun"));
				continue;
			}
			UMaterialInstanceDynamic* Instance = UMaterialInstanceDynamic::Create(Soft, Outer);
			Instance->CopyMaterialUniformParameters(Source);
			UMaterialInstanceDynamic* Replaced = Cast<UMaterialInstanceDynamic>(Source);
			if (Replaced && Cabin.Contains(Replaced)) Cabin.Add(Instance);
			else if (Replaced && Body.Contains(Replaced)) Body.Add(Instance);
			Instance->SetScalarParameterValue(TEXT("SoftNet"), bNet ? 1.f : 0.f);
			// Harnais : suivi nul sous 30 % de la hauteur, entier à 95 %.
			Instance->SetScalarParameterValue(TEXT("SoftHeightMin"), static_cast<float>(Box.Min.Z));
			Instance->SetScalarParameterValue(TEXT("SoftHeightRange"), static_cast<float>(FMath::Max(Size.Z, 1.0)));
			// Filet : u le long (z glTF), v en travers (y glTF).
			Instance->SetVectorParameterValue(TEXT("SoftBox"), FLinearColor(static_cast<float>(Box.Min.Y), static_cast<float>(Box.Min.Z),
				static_cast<float>(FMath::Max(Size.Y, 1.0)), static_cast<float>(FMath::Max(Size.Z, 1.0))));
			Mesh->SetMaterial(Slot, Instance);
			Pieces.Add(Instance);
		}
		Mesh->SetBoundsScale(1.2f);   // marge d'élimination (ExtraCullMargin de Godot)
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_CAR %s : %d emplacement(s) deformable(s), %d rigide(s)"), What, Pieces.Num(), Rigid);
}

void FRacingCarSoftParts::Present(const rg_frame_view& View, const FTransform& Model)
{
	// Torse : ISO m (x avant, y gauche, z haut), déjà multiplié par l'intensité réglée. Filet : axes du modèle Godot, m.
	const rg_vec3& Torso = View.driver.torso_offset_meters;
	TorsoIso = FVector3f(Torso.x, Torso.y, Torso.z);
	const rg_window_net_view& Published = View.window_net;
	NetCenter = FVector3f(Published.center_offset_meters.x, Published.center_offset_meters.y, Published.center_offset_meters.z);
	NetRipple = Published.ripple_meters;
	Push(Model);
}

void FRacingCarSoftParts::Reset(const FTransform& Model)
{
	TorsoIso = NetCenter = FVector3f::ZeroVector;
	NetRipple = 0.f;
	Push(Model);
}

void FRacingCarSoftParts::Push(const FTransform& Model)
{
	// Mètres dans les axes du modèle Godot -> repère du modèle importé (cm) -> monde.
	auto ToWorld = [&](const FVector3f& G) { return Model.TransformVector(FVector(-G.Z, G.X, G.Y) * ModelCmPerMeter); };
	if (!TorsoIso.ContainsNaN())
		HarnessWorld = Model.TransformVectorNoScale(FVector(TorsoIso.X, -TorsoIso.Y, TorsoIso.Z) * 100.0);
	else HarnessWorld = FVector::ZeroVector;
	NetWorld = ToWorld(NetCenter);
	const FVector Ripple = ToWorld(FVector3f(NetRipple, 0.f, 0.f));   // en travers du filet (X du modèle)
	for (const TWeakObjectPtr<UMaterialInstanceDynamic>& Piece : Harness)
		if (Piece.IsValid()) Piece->SetVectorParameterValue(TEXT("SoftOffset"), FLinearColor(HarnessWorld));
	for (const TWeakObjectPtr<UMaterialInstanceDynamic>& Piece : Net)
		if (Piece.IsValid())
		{
			Piece->SetVectorParameterValue(TEXT("SoftOffset"), FLinearColor(NetWorld));
			Piece->SetVectorParameterValue(TEXT("SoftRipple"), FLinearColor(Ripple));
		}
}

namespace
{
	/** Axes du modèle Godot (x droite, y haut, z arrière) vers ceux du modèle importé (cm) : (-z, x, y) ; direction, sans échelle. */
	FVector GodotToModel(const FVector& G) { return FVector(-G.Z, G.X, G.Y); }

	constexpr double StringRadiusM = 0.0004;
	constexpr double PlushWorldCmPerMeter = 100.0;   // maillages de la peluche importés en cm : 1 m vaut 100 unités
}

void FRacingCarKeychain::Compute(const rg_keychain_view& View, double CmPerMeter, FPose& Out)
{
	// Mêmes étapes que VehicleKeychain (Godot), en mètres dans les axes du modèle Godot : direction, axe X et longueur de ficelle publiés.
	const FVector N(View.direction.x, View.direction.y, View.direction.z);
	const double StringLength = View.loop_distance_meters;
	const FVector Loop = N * StringLength;
	const FVector Up = -N;
	FVector X(View.axis_x.x, View.axis_x.y, View.axis_x.z);
	const FVector Z = (X ^ Up).GetSafeNormal();
	X = (Up ^ Z).GetSafeNormal();

	// Peluche : maillage importé dans (x, z, y) du GLB (miroir de l'import) ; colonnes de la rotation = images des axes X, Y, Z du maillage.
	const double Squash = View.squash;
	const FMatrix Rotation(GodotToModel(X), GodotToModel(Z), GodotToModel(Up), FVector::ZeroVector);
	const double Fit = CmPerMeter / PlushWorldCmPerMeter;
	Out.Plush = FTransform(FQuat(Rotation), GodotToModel(Loop) * CmPerMeter,
		FVector(1.0 + 0.4 * Squash, 1.0 + 0.4 * Squash, 1.0 - Squash) * Fit);

	// Ficelle : courbe quadratique qui s'affaisse sur le côté en proportion du mou, tracée par segments droits (cylindre de 100 cm de haut, 50 cm de rayon).
	const FVector Side = (N ^ FVector(1.0, 0.0, 0.0)).SizeSquared() > 1e-6 ? (N ^ FVector(1.0, 0.0, 0.0)).GetSafeNormal() : FVector(0.0, 0.0, -1.0);
	const FVector Sag = Side * (0.35 * View.slackness * StringLength);
	FVector Previous = FVector::ZeroVector;
	for (int32 i = 0; i < StringSegments; ++i)
	{
		const double T = (i + 1.0) / StringSegments;
		const FVector Point = Loop * T + Sag * (4.0 * T * (1.0 - T));
		const FVector Along = Point - Previous;
		const double Length = Along.Size();
		Out.bSegment[i] = Length >= 1e-6;
		if (!Out.bSegment[i]) { Out.Segment[i] = FTransform::Identity; continue; }
		const FVector Direction = GodotToModel(Along / Length);
		Out.Segment[i] = FTransform(FQuat::FindBetweenNormals(FVector::UpVector, Direction), GodotToModel((Previous + Point) * 0.5) * CmPerMeter,
			FVector(StringRadiusM * CmPerMeter / 50.0, StringRadiusM * CmPerMeter / 50.0, Length * CmPerMeter / 100.0));
		Previous = Point;
	}
}

bool FRacingCarKeychain::Create(UObject* Outer, USceneComponent* Model, const FString& VehicleId, const FVector& PivotGodotM, const FVector& OriginCm, double InCmPerMeter)
{
	if (!Model || !(InCmPerMeter > 0.0)) return false;
	CmPerMeter = InCmPerMeter;
	PivotCm = GodotToModel(PivotGodotM) * CmPerMeter + OriginCm;
	FString Text;
	TSharedPtr<FJsonObject> Root;
	const FString Path = FPaths::Combine(FPaths::ProjectContentDir(), TEXT("Imported/Vehicles"), VehicleId, TEXT("keychain.json"));
	const TArray<TSharedPtr<FJsonValue>>* Meshes = nullptr;
	if (!FFileHelper::LoadFileToString(Text, *Path) || !FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Text), Root) || !Root.IsValid()
		|| !Root->TryGetArrayField(TEXT("meshes"), Meshes))
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR peluche : keychain.json absent ou illisible (%s), lancer tools/unreal/import-content.ps1"), *Path);
		return false;
	}
	USceneComponent* Node = NewObject<USceneComponent>(Outer, TEXT("KeychainPlush"));
	Node->SetMobility(EComponentMobility::Movable);
	Node->SetupAttachment(Model);
	Node->RegisterComponent();
	PlushNode = Node;
	FBox Bounds(ForceInit);
	for (const TSharedPtr<FJsonValue>& Value : *Meshes)
	{
		UStaticMesh* Asset = LoadObject<UStaticMesh>(nullptr, *Value->AsString());
		if (!Asset) continue;
		UStaticMeshComponent* Mesh = NewObject<UStaticMeshComponent>(Outer);
		Mesh->SetStaticMesh(Asset);
		Mesh->SetMobility(EComponentMobility::Movable);
		Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		Mesh->SetupAttachment(Node);
		Mesh->RegisterComponent();
		Plush.Add(Mesh);
		Bounds += Asset->GetBoundingBox();
	}
	if (Plush.IsEmpty())
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR peluche : aucun maillage chargeable dans %s"), *Path);
		return false;
	}
	// La boucle est l'origine du GLB ; le centre de masse est pris au milieu des bornes (y du GLB = z du maillage importé, cm).
	LoopToCenterM = Bounds.IsValid ? static_cast<float>(FMath::Max(0.0, -Bounds.GetCenter().Z / PlushWorldCmPerMeter)) : 0.f;
	UStaticMesh* Cylinder = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));
	UMaterialInterface* Basic = LoadObject<UMaterialInterface>(nullptr, TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
	UMaterialInstanceDynamic* Thread = Basic ? UMaterialInstanceDynamic::Create(Basic, Outer) : nullptr;
	if (Thread) Thread->SetVectorParameterValue(TEXT("Color"), FLinearColor(0.72f, 0.65f, 0.45f));
	for (int32 i = 0; Cylinder && i < StringSegments; ++i)
	{
		UStaticMeshComponent* Segment = NewObject<UStaticMeshComponent>(Outer);
		Segment->SetStaticMesh(Cylinder);
		if (Thread) Segment->SetMaterial(0, Thread);
		Segment->SetMobility(EComponentMobility::Movable);
		Segment->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		Segment->SetCastShadow(false);
		Segment->SetupAttachment(Model);
		Segment->RegisterComponent();
		Segments[i] = Segment;
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_CAR peluche : %d maillage(s), boucle-centre %.3f m, pivot %s cm"), Plush.Num(), LoopToCenterM, *PivotCm.ToString());
	return true;
}

void FRacingCarKeychain::Present(const rg_keychain_view& View)
{
	if (!PlushNode.IsValid()) return;
	// Rien à poser sans peluche chez l'hôte (longueur nulle) ou avec un état non fini.
	const bool bPublished = View.length_meters > 0.f && FMath::IsFinite(View.position_meters.x) && FMath::IsFinite(View.position_meters.y)
		&& FMath::IsFinite(View.position_meters.z) && FMath::IsFinite(View.twist_rad);
	PlushNode->SetVisibility(bPublished, true);
	for (const TWeakObjectPtr<UStaticMeshComponent>& Segment : Segments)
		if (Segment.IsValid()) Segment->SetVisibility(bPublished);
	if (!bPublished) return;
	Compute(View, CmPerMeter, Last);
	FTransform PlushPlaced = Last.Plush;
	PlushPlaced.AddToTranslation(PivotCm);
	PlushNode->SetRelativeTransform(PlushPlaced);
	for (int32 i = 0; i < StringSegments; ++i)
	{
		UStaticMeshComponent* Segment = Segments[i].Get();
		if (!Segment) continue;
		Segment->SetVisibility(Last.bSegment[i]);
		FTransform Placed = Last.Segment[i];
		Placed.AddToTranslation(PivotCm);
		Segment->SetRelativeTransform(Placed);
	}
}
