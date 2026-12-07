#include "RacingGameStrict.h"
#include "RacingCarTires.h"
#include "RacingHostSettings.h"
#include "RacingHostSubsystem.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "HAL/IConsoleManager.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "StaticMeshResources.h"

namespace
{
	TAutoConsoleVariable<int32> CVarTireDeformation(TEXT("rg.TireDeformation"), 1,
		TEXT("Deformation visuelle des pneus (ecrasement, flanc, decalage de la zone de contact) : 1 actif (defaut), 0 coupe."), ECVF_Default);

	const FName CenterName(TEXT("TireCenter")), AxleName(TEXT("TireAxle")), ForwardName(TEXT("TireForward")), DownName(TEXT("TireDown")),
		ShapeName(TEXT("TireShape")), GeometryName(TEXT("TireGeometry")), ControlName(TEXT("TireControl")), WearName(TEXT("TyreWear01")),
		TempName(TEXT("TyreTempC"));

	FLinearColor ToColor(const FVector& V, double W = 0.0) { return FLinearColor(static_cast<float>(V.X), static_cast<float>(V.Y), static_cast<float>(V.Z), static_cast<float>(W)); }

	float Component(const rg_vec4& V, int32 Index) { return Index == 0 ? V.x : Index == 1 ? V.y : Index == 2 ? V.z : V.w; }
}

bool FRacingCarTires::EffectOn()
{
	return CVarTireDeformation.GetValueOnGameThread() != 0;
}

bool FRacingCarTires::WheelFrameInMesh(const FTransform& MeshWorld, const FVector& WorldLeft, const FVector& WorldForward, const FVector& WorldDown,
	FVector& Axle, FVector& Ahead, FVector& Below, double& LocalPerMeter)
{
	const FTransform Inverse = MeshWorld.Inverse();
	// Unités locales par centimètre du monde le long de chaque axe (le monde est en cm, l'hôte publie des mètres).
	const FVector A = Inverse.TransformVector(WorldLeft), F = Inverse.TransformVector(WorldForward), D = Inverse.TransformVector(WorldDown);
	const double Sa = A.Size(), Sf = F.Size(), Sd = D.Size();
	const double Smallest = FMath::Min3(Sa, Sf, Sd), Largest = FMath::Max3(Sa, Sf, Sd);
	if (!(Smallest > 1e-9) || Largest > 1.01 * Smallest) return false;
	Axle = A / Sa;
	Ahead = F / Sf;
	Below = D / Sd;
	LocalPerMeter = Sa * 100.0;
	return true;
}

void FRacingCarTires::Create(UObject* Outer, int32 Wheel, USceneComponent* Root)
{
	if ((uint32)Wheel >= 4u) return;
	FTire& Tire = Tires[Wheel];
	Tire = FTire();
	if (!Root) return;
	UMaterialInterface* Master = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgCarTire.M_RgCarTire"));
	if (!Master)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR pneu %d : M_RgCarTire absent (tools/unreal/build-materials.ps1), pneu non deforme"), Wheel);
		return;
	}
	TArray<USceneComponent*> Found;
	Root->GetChildrenComponents(true, Found);
	Found.Insert(Root, 0);
	for (USceneComponent* Component : Found)
	{
		UStaticMeshComponent* Mesh = Cast<UStaticMeshComponent>(Component);
		if (!Mesh || !Mesh->GetStaticMesh()) continue;
		FTireMesh Entry;
		Entry.Mesh = Mesh;
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
		{
			UMaterialInterface* Source = Mesh->GetMaterial(Slot);
			if (!Source) continue;
			UMaterialInstanceDynamic* Instance = UMaterialInstanceDynamic::Create(Master, Outer);
			Instance->CopyMaterialUniformParameters(Source);
			Mesh->SetMaterial(Slot, Instance);
			Entry.Materials.Add(Instance);
		}
		if (Entry.Materials.IsEmpty()) continue;
		Mesh->SetBoundsScale(1.5f);   // marge d'élimination (ExtraCullMargin de Godot) : le pneu écrasé déborde de sa boîte
		Tire.Meshes.Add(MoveTemp(Entry));
	}
	if (Tire.Meshes.IsEmpty()) UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR pneu %d : aucun maillage statique sous le noeud, pneu non deforme"), Wheel);
}

void FRacingCarTires::SendPoints(int32 Wheel, const USceneComponent& Steering, const URacingHostSubsystem& Host)
{
	if ((uint32)Wheel >= 4u) return;
	FTire& Tire = Tires[Wheel];
	Tire.bActive = false;
	if (Tire.Meshes.IsEmpty()) return;
	const FQuat Rotation = Steering.GetComponentQuat();
	const FVector Origin = Steering.GetComponentLocation();
	const FVector Left = -Rotation.GetAxisY(), Forward = Rotation.GetAxisX(), Down = -Rotation.GetAxisZ();
	TArray<rg_vec3> Points;
	for (const FTireMesh& Entry : Tire.Meshes)
	{
		const UStaticMeshComponent* Mesh = Entry.Mesh.Get();
		const UStaticMesh* Asset = Mesh ? Mesh->GetStaticMesh() : nullptr;
		const FStaticMeshRenderData* Data = Asset ? Asset->GetRenderData() : nullptr;
		if (!Data || Data->LODResources.IsEmpty() || (!Asset->bAllowCPUAccess && FPlatformProperties::RequiresCookedData())) continue;
		const FPositionVertexBuffer& Buffer = Data->LODResources[0].VertexBuffers.PositionVertexBuffer;
		const FTransform World = Mesh->GetComponentTransform();
		for (uint32 i = 0; i < Buffer.GetNumVertices(); ++i)
		{
			const FVector P = World.TransformPosition(FVector(Buffer.VertexPosition(i))) - Origin;
			// Centimètres du monde vers mètres, dans le repère de la roue.
			Points.Add(rg_vec3{ static_cast<float>((P | Left) * 0.01), static_cast<float>((P | Forward) * 0.01), static_cast<float>((P | Down) * 0.01) });
		}
	}
	rg_tire_geometry_view Geometry = {};
	if (!Host.SetTirePoints(Wheel, Points, Geometry)) return;
	if (!Geometry.measured)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR pneu %d : geometrie non mesurable (%d sommets), pneu non deforme"), Wheel, Points.Num());
		return;
	}
	Tire.Outer = Geometry.outer_radius_meters;
	Tire.Half = Geometry.half_width_meters;
	Tire.bActive = true;
	UE_LOG(LogRacingHost, Log, TEXT("RG_CAR pneu %d : %d maillage(s), R=%.3f Rb=%.3f W=%.3f m"), Wheel, Tire.Meshes.Num(),
		Geometry.outer_radius_meters, Geometry.rim_radius_meters, Geometry.half_width_meters);
}

void FRacingCarTires::SetControlOff(FTire& Tire)
{
	Tire.LastControl = FLinearColor::Black;
	for (const FTireMesh& Entry : Tire.Meshes)
		for (const TWeakObjectPtr<UMaterialInstanceDynamic>& Material : Entry.Materials)
			if (Material.IsValid()) Material->SetVectorParameterValue(ControlName, FLinearColor::Black);
}

void FRacingCarTires::Reset()
{
	for (FTire& Tire : Tires) SetControlOff(Tire);
}

void FRacingCarTires::Present(const rg_tyres_view& Tyres, USceneComponent* const* Steering)
{
	const bool bPublished = (Tyres.presence & (1 << 6)) != 0 && EffectOn();
	for (int32 Wheel = 0; Wheel < 4; ++Wheel)
	{
		FTire& Tire = Tires[Wheel];
		if (!Tire.bActive || !Steering[Wheel]) continue;
		const rg_tire_shape_view& Shape = Tyres.shapes.items[Wheel];
		float Wear = (Tyres.presence & (1 << 2)) != 0 ? FMath::Clamp(Component(Tyres.wear01, Wheel), 0.f, 1.f) : 0.f;
		float Temperature = (Tyres.presence & 1) != 0 ? Component(Tyres.temperature_c, Wheel) : 0.f;
		if (!FMath::IsFinite(Wear)) Wear = 0.f;
		if (!FMath::IsFinite(Temperature)) Temperature = 0.f;
		const bool bDeform = bPublished && Shape.enabled != 0;

		// Repère de la roue dans le monde (sans la rotation propre) : X avant, Y droite, Z haut.
		const FQuat Rotation = Steering[Wheel]->GetComponentQuat();
		const FVector Origin = Steering[Wheel]->GetComponentLocation();
		const FVector Left = -Rotation.GetAxisY(), Forward = Rotation.GetAxisX(), Down = -Rotation.GetAxisZ();
		bool bFirst = true;
		for (const FTireMesh& Entry : Tire.Meshes)
		{
			const UStaticMeshComponent* Mesh = Entry.Mesh.Get();
			if (!Mesh) continue;
			FVector Axle, Ahead, Below;
			double Scale = 1.0;
			bool bUsable = bDeform && WheelFrameInMesh(Mesh->GetComponentTransform(), Left, Forward, Down, Axle, Ahead, Below, Scale);
			if (bDeform && !bUsable && !Tire.bScaleWarned)
			{
				UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR pneu %d : echelle du maillage non uniforme, pneu non deforme"), Wheel);
				Tire.bScaleWarned = true;
			}
			const FLinearColor Control = bUsable ? FLinearColor(1.f, Shape.cos_influence, 0.f, 0.f) : FLinearColor::Black;
			const FLinearColor ShapeColor = bUsable ? FLinearColor(static_cast<float>(Shape.radial * Scale), static_cast<float>(Shape.lateral * Scale),
				static_cast<float>(Shape.longitudinal * Scale), Shape.ground_inclination_rad) : FLinearColor::Black;
			const FLinearColor Geometry = bUsable ? FLinearColor(static_cast<float>(Tire.Outer * Scale), static_cast<float>(Shape.rim_radius_meters * Scale),
				static_cast<float>(Tire.Half * Scale), Shape.bulge_factor) : FLinearColor::Black;
			const FVector Center = bUsable ? Mesh->GetComponentTransform().InverseTransformPosition(Origin) : FVector::ZeroVector;
			for (const TWeakObjectPtr<UMaterialInstanceDynamic>& Weak : Entry.Materials)
			{
				UMaterialInstanceDynamic* Material = Weak.Get();
				if (!Material) continue;
				Material->SetScalarParameterValue(WearName, Wear);
				Material->SetScalarParameterValue(TempName, Temperature);
				Material->SetVectorParameterValue(ControlName, Control);
				if (!bUsable) continue;
				Material->SetVectorParameterValue(CenterName, ToColor(Center));
				Material->SetVectorParameterValue(AxleName, ToColor(Axle));
				Material->SetVectorParameterValue(ForwardName, ToColor(Ahead));
				Material->SetVectorParameterValue(DownName, ToColor(Below));
				Material->SetVectorParameterValue(ShapeName, ShapeColor);
				Material->SetVectorParameterValue(GeometryName, Geometry);
			}
			if (bFirst)
			{
				Tire.LastControl = Control;
				Tire.LastShape = ShapeColor;
				bFirst = false;
			}
		}
	}
}
