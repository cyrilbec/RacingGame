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

namespace
{
	constexpr float Gravity = 9.80665f;
	constexpr float MaxSubstepSeconds = 1.f / 240.f;
	constexpr float MaxAcceleration = 50.f;

	bool IsFiniteVector(const FVector3f& V) { return FMath::IsFinite(V.X) && FMath::IsFinite(V.Y) && FMath::IsFinite(V.Z); }

	/** Écart à la force au repos, borné par axe. */
	FVector3f Dynamic(const FVector3f& Force)
	{
		return FVector3f(FMath::Clamp(Force.X, -MaxAcceleration, MaxAcceleration),
			FMath::Clamp(Force.Y - Gravity, -MaxAcceleration, MaxAcceleration), FMath::Clamp(Force.Z, -MaxAcceleration, MaxAcceleration));
	}

	/** Un pas d'oscillateur par axe, arrêté en butée (vitesse perdue). */
	void Oscillate(FVector3f& Offset, FVector3f& Velocity, const FVector3f& Drive, const FVector3f& Omega, float Damping, float Limit, float Dt)
	{
		for (int32 Axis = 0; Axis < 3; ++Axis)
		{
			const float W = Omega[Axis];
			Velocity[Axis] += (Drive[Axis] - W * W * Offset[Axis] - 2.f * Damping * W * Velocity[Axis]) * Dt;
			Offset[Axis] += Velocity[Axis] * Dt;
			const float Clamped = FMath::Clamp(Offset[Axis], -Limit, Limit);
			if (Clamped != Offset[Axis])
			{
				Velocity[Axis] = 0.f;
				Offset[Axis] = Clamped;
			}
		}
	}
}

void FRacingDriverBody::Reset()
{
	Head = Velocity = FVector3f::ZeroVector;
}

void FRacingDriverBody::Step(float DeltaSeconds, const FVector3f& SpecificForce)
{
	if (!(DeltaSeconds > 0.f) || !FMath::IsFinite(DeltaSeconds)) return;
	if (!IsFiniteVector(SpecificForce)) { Reset(); return; }
	const FVector3f Drive = -Dynamic(SpecificForce) * 0.6f;   // la tête retarde sur la voiture
	// Fréquences : latérale 2 Hz, verticale 3,5 Hz, longitudinale 2,5 Hz.
	const FVector3f Omega(UE_TWO_PI * 2.f, UE_TWO_PI * 3.5f, UE_TWO_PI * 2.5f);
	const int32 Steps = FMath::Max(1, FMath::CeilToInt(DeltaSeconds / MaxSubstepSeconds));
	for (int32 i = 0; i < Steps; ++i) Oscillate(Head, Velocity, Drive, Omega, 0.45f, 0.12f, DeltaSeconds / Steps);
}

void FRacingWindowNet::Reset()
{
	Center = Velocity = PreviousDynamic = FVector3f::ZeroVector;
	RippleM = RippleVelocity = 0.f;
	bHasPrevious = false;
}

void FRacingWindowNet::Step(float DeltaSeconds, const FVector3f& SpecificForce)
{
	if (!(DeltaSeconds > 0.f) || !FMath::IsFinite(DeltaSeconds)) return;
	if (!IsFiniteVector(SpecificForce)) { Reset(); return; }
	const FVector3f Force = Dynamic(SpecificForce);
	const FVector3f Drive = -Force * 0.3f;
	const FVector3f Omega(UE_TWO_PI * 4.f, UE_TWO_PI * 6.f, UE_TWO_PI * 5.f);
	// L'ondulation est excitée par la variation de la force (bosses, vibreurs), pas par son niveau.
	const FVector3f Jerk = bHasPrevious ? (Force - PreviousDynamic) / DeltaSeconds : FVector3f::ZeroVector;
	PreviousDynamic = Force;
	bHasPrevious = true;
	const float Excitation = FMath::Clamp(Jerk.Y * 0.6f + Jerk.X * 0.3f, -600.f, 600.f) * 0.00004f;
	const float RippleOmega = UE_TWO_PI * 12.f;
	const int32 Steps = FMath::Max(1, FMath::CeilToInt(DeltaSeconds / MaxSubstepSeconds));
	const float Dt = DeltaSeconds / Steps;
	for (int32 i = 0; i < Steps; ++i)
	{
		Oscillate(Center, Velocity, Drive, Omega, 0.25f, 0.02f, Dt);
		RippleVelocity += (RippleOmega * RippleOmega * Excitation - RippleOmega * RippleOmega * RippleM
			- 2.f * 0.10f * RippleOmega * RippleVelocity) * Dt;
		RippleM = FMath::Clamp(RippleM + RippleVelocity * Dt, -0.006f, 0.006f);
	}
}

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

void FRacingCarSoftParts::Present(const rg_frame_view& View, float Dt, const FTransform& Model)
{
	if (View.dynamics.motion.is_valid)
	{
		const float Step = FMath::Clamp(Dt, 0.f, 0.1f);
		NetMotion.Step(Step, ForceInModel(View.dynamics.motion.specific_force));
	}
	// Torse : déplacement publié par l'hôte (ISO m : x avant, y gauche, z haut), déjà multiplié par l'intensité réglée ; le filet reste local.
	const rg_vec3& Torso = View.driver.torso_offset_meters;
	TorsoIso = FVector3f(Torso.x, Torso.y, Torso.z);
	Push(Model);
}

void FRacingCarSoftParts::Reset(const FTransform& Model)
{
	TorsoIso = FVector3f::ZeroVector;
	NetMotion.Reset();
	Push(Model);
}

void FRacingCarSoftParts::Push(const FTransform& Model)
{
	// Mètres dans les axes du modèle Godot -> repère du modèle importé (cm) -> monde.
	auto ToWorld = [&](const FVector3f& G) { return Model.TransformVector(FVector(-G.Z, G.X, G.Y) * ModelCmPerMeter); };
	if (!TorsoIso.ContainsNaN())
		HarnessWorld = Model.TransformVectorNoScale(FVector(TorsoIso.X, -TorsoIso.Y, TorsoIso.Z) * 100.0);
	else HarnessWorld = FVector::ZeroVector;
	NetWorld = ToWorld(NetMotion.CenterOffset());
	const FVector Ripple = ToWorld(FVector3f(NetMotion.Ripple(), 0.f, 0.f));   // en travers du filet (X du modèle)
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

void FRacingCarKeychain::Compute(const rg_keychain_view& View, double CmPerMeter, float LoopToCenterM, FPose& Out)
{
	// Mêmes étapes que VehicleKeychain.Present (Godot), en mètres dans les axes du modèle Godot.
	const FVector Position(View.position_meters.x, View.position_meters.y, View.position_meters.z);
	const double Distance = Position.Size();
	const FVector N = Distance > 1e-6 ? Position / Distance : FVector(0.0, -1.0, 0.0);
	const double StringLength = FMath::Max(Distance - LoopToCenterM, 1e-4);
	const FVector Loop = N * StringLength;
	const double Slack = View.length_meters > 0.f ? FMath::Clamp(1.0 - Distance / View.length_meters, 0.0, 1.0) : 0.0;

	// Repère de torsion de KeychainPendulumDynamics.TwistFrame, tourné autour de la ficelle par la torsion publiée.
	const FVector Reference = FMath::Abs(N.X) > 0.9 ? FVector(0.0, 0.0, 1.0) : FVector(1.0, 0.0, 0.0);
	const FVector E1 = (Reference - (Reference | N) * N).GetSafeNormal();
	const double Twist = View.twist_rad, Cos = FMath::Cos(Twist), Sin = FMath::Sin(Twist);
	const FVector Up = -N;
	FVector X = E1 * Cos + (N ^ E1) * Sin + N * ((N | E1) * (1.0 - Cos));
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
	const FVector Sag = Side * (0.35 * Slack * StringLength);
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
	const bool bPublished = View.length_meters > 0.f && FMath::IsFinite(View.position_meters.x) && FMath::IsFinite(View.position_meters.y)
		&& FMath::IsFinite(View.position_meters.z);
	PlushNode->SetVisibility(bPublished, true);
	for (const TWeakObjectPtr<UStaticMeshComponent>& Segment : Segments)
		if (Segment.IsValid()) Segment->SetVisibility(bPublished);
	if (!bPublished) return;
	Compute(View, CmPerMeter, LoopToCenterM < View.length_meters * 0.8f ? LoopToCenterM : 0.f, Last);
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
