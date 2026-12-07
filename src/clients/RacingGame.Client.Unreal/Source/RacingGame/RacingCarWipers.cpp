#include "RacingGameStrict.h"
#include "RacingCarWipers.h"
#include "RacingHostSettings.h"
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

bool FRacingCarWipers::ReadGeometry(const rg_vehicle_visual_info& Visual, const RacingVehicleScene::FScene& Scene, double Factor,
	const FVector& OriginCm, TFunctionRef<bool(const FString&, FTransform&)> NodeToModel, rg_wiper_geometry& Out)
{
	Out = {};
	Out.struct_size = sizeof(rg_wiper_geometry);
	if (Visual.wiper_count <= 0 || Visual.wiper_count > RG_MAX_WIPER_BLADES || !Visual.wipers || !(Factor > 0.0)) return false;

	// Milieu des essieux au sol : pivots de roue déclarés par la scène du modèle (VehicleView.SetModel), repère Godot de la racine.
	static const TCHAR* PivotNames[4] = { TEXT("WheelFrontLeft"), TEXT("WheelFrontRight"), TEXT("WheelRearLeft"), TEXT("WheelRearRight") };
	FVector Mid = FVector::ZeroVector;
	for (const TCHAR* Name : PivotNames)
	{
		const FVector* Pivot = Scene.Position(Name);
		if (!Pivot)
		{
			UE_LOG(LogRacingHost, Warning, TEXT("visual.wipers : pivot de roue '%s' absent de la scène du modèle, aucun balai."), Name);
			return false;
		}
		Mid += *Pivot * 0.25;
	}
	Mid.Y = 0.0;

	// Point et direction d'un nœud de la scène du modèle (repère glTF de son parent) vers le repère Godot de la racine du modèle.
	auto ToRoot = [&](const FString& Parent, const FVector& Local, bool bPoint, FVector& Result)
	{
		if (Parent.IsEmpty()) { Result = Local; return true; }   // marqueur directement sous la racine
		FVector Model;   // repère du modèle importé (cm, ou direction)
		FString Dir, Leaf;
		if (!Parent.Split(TEXT("/"), &Dir, &Leaf, ESearchCase::CaseSensitive, ESearchDir::FromEnd))
		{
			Model = FVector(-Local.Z, Local.X, Local.Y) * 100.0;   // « Asset » : racine du GLB
		}
		else
		{
			FTransform Node;
			if (!NodeToModel(Leaf, Node)) return false;
			const FVector InNode = FVector(Local.X, Local.Z, Local.Y) * 100.0;
			Model = bPoint ? Node.TransformPosition(InNode) : Node.TransformVector(InNode);
		}
		if (bPoint) Model -= OriginCm;
		const FVector Godot(Model.Y, Model.Z, -Model.X);
		Result = bPoint ? Godot * (Factor / 100.0) : Godot.GetSafeNormal();
		return true;
	};
	// CoordinateConverter.ToIsoPosition : Godot (x droite, y haut, z arrière) vers ISO (x avant, y gauche, z haut).
	auto ToIso = [&Mid](const FVector& Root)
	{
		const FVector P = Root - Mid;
		return rg_vec3{ static_cast<float>(-P.Z), static_cast<float>(-P.X), static_cast<float>(P.Y) };
	};

	for (int32 i = 0; i < Visual.wiper_count; ++i)
	{
		const rg_wiper_blade_info& Info = Visual.wipers[i];
		const FString NodePath = UTF8_TO_TCHAR(Info.node ? Info.node : "");
		FString Dir, Leaf;
		if (!NodePath.Split(TEXT("/"), &Dir, &Leaf, ESearchCase::CaseSensitive, ESearchDir::FromEnd)) Dir.Empty();
		const FString MarkerName = UTF8_TO_TCHAR(Info.pivot_marker ? Info.pivot_marker : "");
		const RacingVehicleScene::FXform* Marker = Scene.Nodes.Find(Dir.IsEmpty() ? MarkerName : Dir + TEXT("/") + MarkerName);
		FVector Pivot, X, Y, Z;
		if (!Marker || !ToRoot(Dir, Marker->O, true, Pivot) || !ToRoot(Dir, Marker->X, false, X) || !ToRoot(Dir, Marker->Y, false, Y)
			|| !ToRoot(Dir, Marker->Z, false, Z))
		{
			UE_LOG(LogRacingHost, Warning, TEXT("visual.wipers : marqueur '%s' du balai '%s' introuvable, aucun balai."), *MarkerName, *NodePath);
			return false;
		}
		// Basis.Orthonormalized (Godot) : Gram-Schmidt sur les images des axes X, Y, Z.
		X.Normalize();
		Y = (Y - X * FVector::DotProduct(X, Y)).GetSafeNormal();
		Z = (Z - X * FVector::DotProduct(X, Z) - Y * FVector::DotProduct(Y, Z)).GetSafeNormal();
		// glassᵀ * IsoAxesInGodot : images des axes ISO du corps (X = -z Godot, Y = -x, Z = +y) dans les axes de la vitre.
		const FMatrix GlassFromBody(FVector(-X.Z, -Y.Z, -Z.Z), FVector(-X.X, -Y.X, -Z.X), FVector(X.Y, Y.Y, Z.Y), FVector::ZeroVector);
		FQuat Q(GlassFromBody);
		Q.Normalize();
		Out.blades[i].glass_from_body = rg_quat{ static_cast<float>(Q.X), static_cast<float>(Q.Y), static_cast<float>(Q.Z), static_cast<float>(Q.W) };
		Out.blades[i].pivot_body_m = ToIso(Pivot);
	}
	Out.blade_count = Visual.wiper_count;

	// Moteur : marqueur cherché par son nom dans toute la scène ; sinon la broche du premier balai.
	Out.motor_body_m = Out.blades[0].pivot_body_m;
	const FString MotorName = UTF8_TO_TCHAR(Visual.wiper_motor_marker ? Visual.wiper_motor_marker : "");
	if (!MotorName.IsEmpty())
		for (const TPair<FString, RacingVehicleScene::FXform>& Entry : Scene.Nodes)
		{
			FString Dir, Leaf;
			if (!Entry.Key.Split(TEXT("/"), &Dir, &Leaf, ESearchCase::CaseSensitive, ESearchDir::FromEnd)) Leaf = Entry.Key;
			FVector Motor;
			if (Leaf.Equals(MotorName, ESearchCase::CaseSensitive) && ToRoot(Dir, Entry.Value.O, true, Motor))
			{
				Out.motor_body_m = ToIso(Motor);
				break;
			}
		}
	return true;
}

void FRacingCarWipers::Create(const rg_vehicle_visual_info* Visual, const RacingVehicleScene::FScene& Scene, const USceneComponent* Model,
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
		const RacingVehicleScene::FXform* Marker = Scene.Nodes.Find(MarkerPath);
		if (!Node || !Marker)
		{
			UE_LOG(LogRacingHost, Warning, TEXT("visual.wipers : balai '%s' ou marqueur '%s' introuvable, essuie-glaces desactives."), *NodePath, *MarkerPath);
			Blades.Empty();
			return;
		}
		const RacingVehicleScene::FXform* Axis =Scene.Nodes.Find(MarkerPath + TEXT("/Axis"));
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

bool FRacingCarWipers::BladeInModel(int32 Index, const USceneComponent* Model, FVector& Pivot, FVector& Arm0, FVector& Arm1) const
{
	if (!Blades.IsValidIndex(Index) || !Blades[Index].Node) return false;
	const FBlade& Blade = Blades[Index];
	FTransform ToModel = Blade.Spindle;
	for (const USceneComponent* C = Blade.Node->GetAttachParent(); C && C != Model; C = C->GetAttachParent()) ToModel = ToModel * C->GetRelativeTransform();
	Pivot = ToModel.GetLocation();
	// Spindle : Y = Z Godot (bras du marqueur), X = X Godot ; longueur arbitraire de 10 cm.
	auto Direction = [&](float Angle) { return ToModel.TransformVector(FVector(FMath::Sin(Blade.ArmRad + Angle), FMath::Cos(Blade.ArmRad + Angle), 0.f)) * 10.0; };
	Arm0 = Direction(0.f);
	Arm1 = Direction(0.1f);
	return true;
}

FTransform FRacingCarWipers::Pose(int32 Index) const
{
	return Blades.IsValidIndex(Index) && Blades[Index].Node ? Blades[Index].Node->GetRelativeTransform() : FTransform::Identity;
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
