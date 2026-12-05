#include "RacingCarWipers.h"
#include "RacingHostSettings.h"
#include "RacingTscn.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "Math/RotationMatrix.h"
#include "StaticMeshResources.h"

namespace
{
	/**
	 * Somme des sommets des triangles des maillages de Node et de ses descendants, dans le repère de la broche
	 * (VehicleWiper.Vertices). Sans accès CPU aux maillages (paquet cuit) : coins de leurs boîtes.
	 */
	void AccumulateArm(const USceneComponent* Node, const FTransform& ToSpindle, FVector& Sum, int64& Count)
	{
		const UStaticMeshComponent* Component = Cast<UStaticMeshComponent>(Node);
		const UStaticMesh* Mesh = Component ? Component->GetStaticMesh() : nullptr;
		if (Mesh)
		{
			const FStaticMeshRenderData* Data = Mesh->GetRenderData();
			if (Data && Data->LODResources.Num() > 0 && (Mesh->bAllowCPUAccess || !FPlatformProperties::RequiresCookedData()))
			{
				const FStaticMeshLODResources& Lod = Data->LODResources[0];
				const FIndexArrayView Indices = Lod.IndexBuffer.GetArrayView();
				for (int32 i = 0; i < Indices.Num(); ++i)
				{
					Sum += ToSpindle.TransformPosition(FVector(Lod.VertexBuffers.PositionVertexBuffer.VertexPosition(Indices[i])));
					++Count;
				}
			}
			else
			{
				const FBox Box = Mesh->GetBoundingBox();
				for (int32 Corner = 0; Corner < 8; ++Corner)
				{
					Sum += ToSpindle.TransformPosition(FVector(Corner & 1 ? Box.Max.X : Box.Min.X, Corner & 2 ? Box.Max.Y : Box.Min.Y, Corner & 4 ? Box.Max.Z : Box.Min.Z));
					++Count;
				}
			}
		}
		for (const USceneComponent* Child : Node->GetAttachChildren())
			if (Child) AccumulateArm(Child, Child->GetRelativeTransform() * ToSpindle, Sum, Count);
	}
}

void FRacingCarWipers::Create(const rg_vehicle_visual_info* Visual, const RacingTscn::FScene& Scene, const USceneComponent* Model,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	Blades.Empty();
	if (!Visual || Visual->wiper_count <= 0 || !Visual->wipers) return;
	for (int32 i = 0; i < Visual->wiper_count; ++i)
	{
		const rg_wiper_blade_info& Info = Visual->wipers[i];
		const FString NodePath = UTF8_TO_TCHAR(Info.node ? Info.node : "");
		FString Dir, Leaf;
		if (!NodePath.Split(TEXT("/"), &Dir, &Leaf, ESearchCase::CaseSensitive, ESearchDir::FromEnd)) Leaf = NodePath;
		const FString MarkerPath = Dir + TEXT("/") + UTF8_TO_TCHAR(Info.pivot_marker ? Info.pivot_marker : "");
		USceneComponent* Node = FindNode(Leaf);
		const RacingTscn::FXform* Marker = Scene.Nodes.Find(MarkerPath);
		if (!Node || !Marker)
		{
			UE_LOG(LogRacingHost, Warning, TEXT("visual.wipers : balai '%s' ou marqueur '%s' introuvable, essuie-glaces desactives."), *NodePath, *MarkerPath);
			Blades.Empty();
			return;
		}
		const RacingTscn::FXform* Axis = Scene.Nodes.Find(MarkerPath + TEXT("/Axis"));
		const FVector SpindleY = Axis ? Marker->Linear(Axis->Y) : Marker->Y;
		const FVector SpindleX = Axis ? Marker->Linear(Axis->X) : Marker->X;

		// Le marqueur est exprimé dans le repère glTF du parent (modèle avant VehicleModelNormalizer). Le parent est ici soit la
		// racine du GLB (repère du modèle : (-z, x, y)), soit un nœud de nodes.json, dont le repère local est (x, z, y).
		const bool bRoot = Node->GetAttachParent() == Model;
		auto Axes = [bRoot](const FVector& G) { return bRoot ? FVector(-G.Z, G.X, G.Y) : FVector(G.X, G.Z, G.Y); };
		// Broche en repère Unreal : X = X Godot, Y = Z Godot, Z = Y Godot (la broche).

		FBlade Blade;
		Blade.Node = Node;
		Blade.Rest = Node->GetRelativeTransform();
		Blade.Spindle = FTransform(FRotationMatrix::MakeFromZX(Axes(SpindleY), Axes(SpindleX)).ToQuat(), Axes(Marker->O) * 100.0);
		Blade.RestRad = FMath::DegreesToRadians(Info.rest_angle_deg);
		Blade.SweepRad = FMath::DegreesToRadians(Info.sweep_angle_deg);
		FVector Sum = FVector::ZeroVector;
		int64 Count = 0;
		AccumulateArm(Node, Blade.Rest * Blade.Spindle.Inverse(), Sum, Count);
		// VehicleWiper.ArmAngle : de +Z vers +X Godot, soit de +Y vers +X ici ; 0 si le centroïde est à moins de 1 cm de la broche.
		const FVector2D Centroid = Count > 0 ? FVector2D(Sum.X, Sum.Y) / static_cast<double>(Count) : FVector2D::ZeroVector;
		if (Centroid.Size() >= 1.0) Blade.ArmRad = FMath::Atan2(Centroid.X, Centroid.Y);
		UE_LOG(LogRacingHost, Log, TEXT("RG_CAR balai %s bras=%.1f deg centroide=%.1f cm pivot=%s"), *Leaf,
			FMath::RadiansToDegrees(Blade.ArmRad), Centroid.Size(), *Blade.Spindle.GetLocation().ToString());
		Blades.Add(Blade);
	}
}

void FRacingCarWipers::Present(const rg_wipers_view& View)
{
	const float* Yaw = &View.yaw_rad.x;
	const float* Drive = &View.drive_angles_rad.x;
	const float* Lift = &View.lift_rad.x;
	for (int32 i = 0; i < Blades.Num(); ++i)
	{
		const FBlade& Blade = Blades[i];
		float Angle = 0.f, Raise = 0.f;
		if (FMath::IsFinite(ForcedSweep)) Angle = Blade.RestRad + FMath::Clamp(ForcedSweep, 0.f, 1.f) * Blade.SweepRad;
		else if (i < View.blade_count)
		{
			Angle = Blade.RestRad + Yaw[i] + Drive[i];
			Raise = Lift[i];
		}
		if (!FMath::IsFinite(Angle) || !FMath::IsFinite(Raise)) continue;
		// VehicleWiper.Pose : Pivot * Motion * Pivot⁻¹ * Rest, Motion = lacet puis levée autour de la charnière. Le passage au
		// repère Unreal est une réflexion : Y Godot -> Z avec angle opposé (lacet, charnière), X -> X avec angle opposé (-levée).
		const FQuat Hinge(FVector::ZAxisVector, -Blade.ArmRad);
		const FQuat Motion = FQuat(FVector::ZAxisVector, -Angle) * Hinge * FQuat(FVector::XAxisVector, Raise) * Hinge.Inverse();
		Blade.Node->SetRelativeTransform(Blade.Rest * Blade.Spindle.Inverse() * FTransform(Motion) * Blade.Spindle);
	}
}
