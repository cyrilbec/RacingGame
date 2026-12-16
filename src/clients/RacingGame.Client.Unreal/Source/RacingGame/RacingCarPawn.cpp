#include "RacingGameStrict.h"
#include "RacingCarPawn.h"
#include "RacingCarDamage.h"
#include "RacingCarLivery.h"
#include "RacingCarModel.h"
#include "RacingDashboard.h"
#include "RacingHostSubsystem.h"
#include "RacingEnvironment.h"
#include "RacingLookOptics.h"
#include "RacingRenderSettings.h"
#include "RacingHostSettings.h"
#include "RacingKeyboard.h"
#include "RacingMirrors.h"
#include "RacingVehicleScene.h"
#include "Camera/CameraComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/Engine.h"
#include "Engine/GameInstance.h"
#include "Engine/GameViewportClient.h"
#include "Engine/StaticMesh.h"
#include "Framework/Application/SlateApplication.h"
#include "Materials/Material.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "RacingReplayCameras.h"
#include "RacingReplayRenderer.h"
#include "Camera/PlayerCameraManager.h"
#include "Kismet/GameplayStatics.h"
#include "GameFramework/PlayerController.h"
#include "InputCoreTypes.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"

using namespace RacingCarModel;

namespace
{
	// Énergie de Godot (0 à 6) vers la luminance émise (cd/m²) sous l'exposition physique de la scène ; réglé sur planche.
	constexpr float DiscGlowLuminancePerEnergy = 200.f;

	FVector ToFVector(const rg_vec3& V) { return FVector(V.x, V.y, V.z); }
	FQuat ToFQuat(const rg_quat& Q)
	{
		FQuat Result(Q.x, Q.y, Q.z, Q.w);
		if (Result.SizeSquared() < 1e-12) return FQuat::Identity;
		Result.Normalize();
		return Result;
	}
	bool IsFinite(float V) { return FMath::IsFinite(V); }

	/** Vue intérieure réellement affichée (comme ChaseCamera.ShowsInterior, Godot) : les plans de rejeu TV et poursuite (replay_shot 1 et 2) l'excluent. */
	bool ShowsInterior(const rg_camera_view& Camera) { return Camera.free_active == 0 && Camera.view_index == 2 && (Camera.replay_shot == 0 || Camera.replay_shot == 3); }
	rg_vec3 ToIso(const FVector& BodyCm) { return rg_vec3{ float(BodyCm.X / 100.0), float(-BodyCm.Y / 100.0), float(BodyCm.Z / 100.0) }; }

	/**
	 * Repère de VehicleModelNormalizer.gd (GLB mis à l'échelle de la longueur documentée, centré, point le plus bas au sol) d'après
	 * la boîte de tous les maillages dans le repère du modèle importé et les dimensions cibles de la description. Faux si la boîte manque.
	 */
	bool ReadNormalizedScene(const RacingVehicleScene::FScene& Scene, const FBox& AllBox, double& Factor, FVector& Origin)
	{
		if (!AllBox.IsValid || !(AllBox.GetSize().X > 1.0) || !(Scene.Dimensions.Z > 0.0)) return false;
		Factor = Scene.Dimensions.Z * 100.0 / AllBox.GetSize().X;
		Origin = FVector(AllBox.GetCenter().X, AllBox.GetCenter().Y, AllBox.Min.Z);
		return true;
	}
}

bool ARacingCarPawn::ReadWiperGeometry(const rg_vehicle_info& Vehicle, const rg_vehicle_visual_info& Visual, const RacingVehicleScene::FScene& Scene, rg_wiper_geometry& Out)
{
	if (Visual.wiper_count <= 0) return false;
	FNodeMap Nodes;
	TArray<FString> Order;
	const FString VehicleId = UTF8_TO_TCHAR(Vehicle.id ? Vehicle.id : "");
	if (!LoadNodes(VehicleId, Nodes, Order)) return false;
	FBox AllBox(ForceInit);
	for (const FString& Name : Order)
	{
		FBox Box;
		if (MeshBox(Nodes[Key(Name)], Box)) AllBox += Box.TransformBy(ModelTransform(Nodes, Name));
	}
	double Factor = 0.0;
	FVector Origin;
	if (!ReadNormalizedScene(Scene, AllBox, Factor, Origin))
	{
		UE_LOG(LogRacingHost, Warning, TEXT("visual.wipers : description sans dimensions ou sans maillage : %s (aucun balai)"), *VehicleId);
		return false;
	}
	return FRacingCarWipers::ReadGeometry(Visual, Scene, Factor, Origin, [&Nodes](const FString& Name, FTransform& Node)
	{
		if (Nodes.find(Key(Name)) == Nodes.end()) return false;
		Node = ModelTransform(Nodes, Name);
		return true;
	}, Out);
}

ARacingCarPawn::ARacingCarPawn()
{
	PrimaryActorTick.bCanEverTick = true;
	PrimaryActorTick.TickGroup = TG_PrePhysics;
	SpawnCollisionHandlingMethod = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	bUseControllerRotationYaw = false;

	Body = CreateDefaultSubobject<USceneComponent>(TEXT("Body"));
	Body->SetMobility(EComponentMobility::Movable);
	RootComponent = Body;

	// Caméra détachée de la voiture : sa pose vient de l'image (FrameView.Camera), en repère monde.
	Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("HostCamera"));
	Camera->SetupAttachment(Body);
	Camera->SetUsingAbsoluteLocation(true);
	Camera->SetUsingAbsoluteRotation(true);
	Camera->SetUsingAbsoluteScale(true);
	Camera->bConstrainAspectRatio = false;
	Camera->bUsePawnControlRotation = false;
}

void ARacingCarPawn::BeginPlay()
{
	Super::BeginPlay();
	if (!HostSubsystem)
	{
		if (UGameInstance* Instance = GetGameInstance()) HostSubsystem = Instance->GetSubsystem<URacingHostSubsystem>();
	}
	if (HostSubsystem && HostSubsystem->GetSessionInfo())
	{
		BuildCar(*HostSubsystem->GetSessionInfo());
		bStepOnRequest = RacingReplayRender::IsRequested();
		if (bStepOnRequest || RacingReplayCameras::IsRequested())
		{
			ReplayCameras = NewObject<URacingReplayCameras>(this);
			ReplayCameras->RegisterComponent();
		}
	}
	else
	{
		UE_LOG(LogRacingHost, Warning, TEXT("ARacingCarPawn : hote indisponible, aucune voiture"));
	}
	if (FSlateApplication::IsInitialized())
	{
		ActivationHandle = FSlateApplication::Get().OnApplicationActivationStateChanged().AddUObject(this, &ARacingCarPawn::OnApplicationActivation);
	}
}

void ARacingCarPawn::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
	if (ActivationHandle.IsValid() && FSlateApplication::IsInitialized())
	{
		FSlateApplication::Get().OnApplicationActivationStateChanged().Remove(ActivationHandle);
	}
	ActivationHandle.Reset();
	Super::EndPlay(EndPlayReason);
}

void ARacingCarPawn::OnApplicationActivation(const bool bActive)
{
	if (bStepOnRequest) return;   // rendu hors ligne : la fenêtre au second plan ne change rien
	bFocused = bActive;
	if (HostSubsystem) HostSubsystem->SetFocused(bActive);
}

bool ARacingCarPawn::BuildCar(const rg_session_info& Session)
{
	if (bBuilt) return true;
	const rg_vehicle_info& Vehicle = Session.vehicle;
	WheelRadiusM = Vehicle.wheel_radius_m;
	WheelRadiusCm = WheelRadiusM * 100.f;
	FrontTrackM = Vehicle.front_track_m;
	RearTrackM = Vehicle.rear_track_m;
	WheelbaseM = Vehicle.front_axle_offset_m - Vehicle.rear_axle_offset_m;

	FNodeMap Nodes;
	TArray<FString> Order;
	const FString VehicleId = UTF8_TO_TCHAR(Vehicle.id ? Vehicle.id : "");
	if (!LoadNodes(VehicleId, Nodes, Order)) return false;

	FString WheelNames[4];
	for (int32 i = 0; i < 4; ++i)
	{
		if (!Vehicle.wheels.name[i] || Nodes.find(Vehicle.wheels.name[i]) == Nodes.end())
		{
			UE_LOG(LogRacingHost, Error, TEXT("ARacingCarPawn : noeud de roue %d absent de nodes.json"), i);
			return false;
		}
		WheelNames[i] = UTF8_TO_TCHAR(Vehicle.wheels.name[i]);
	}

	// Voie et empattement du modèle, comme VehicleView.SetModel (positions locales des nœuds de roue sous la racine).
	const FVector P[4] = { Nodes[Key(WheelNames[0])].Local.GetTranslation(), Nodes[Key(WheelNames[1])].Local.GetTranslation(),
		Nodes[Key(WheelNames[2])].Local.GetTranslation(), Nodes[Key(WheelNames[3])].Local.GetTranslation() };
	const double FrontX = (P[0].X + P[1].X) * 0.5, RearX = (P[2].X + P[3].X) * 0.5;
	const double FrontTrack = P[1].Y - P[0].Y, RearTrack = P[3].Y - P[2].Y;
	const double ModelWheelbase = FrontX - RearX;
	if (!(FrontTrack > 0.1 && RearTrack > 0.1 && ModelWheelbase > 0.1))
	{
		UE_LOG(LogRacingHost, Error, TEXT("ARacingCarPawn : pivots de roue incoherents (voie %f/%f, empattement %f)"), FrontTrack, RearTrack, ModelWheelbase);
		return false;
	}
	const double ModelTrack = (FrontTrack + RearTrack) * 0.5;
	ModelAxleMidpointCm = FVector2D((FrontX + RearX) * 0.5, (P[0].Y + P[1].Y + P[2].Y + P[3].Y) * 0.25);
	const float TrackM = (FrontTrackM + RearTrackM) * 0.5f;
	ModelScale = FVector2D(WheelbaseM * 100.0 / ModelWheelbase, TrackM * 100.0 / ModelTrack);

	Model = NewObject<USceneComponent>(this, TEXT("Model"));
	Model->SetMobility(EComponentMobility::Movable);
	Model->SetupAttachment(Body);
	Model->RegisterComponent();

	for (int32 i = 0; i < 4; ++i)
	{
		Hub[i] = NewObject<USceneComponent>(this, *FString::Printf(TEXT("Hub_%s"), *WheelNames[i]));
		Steering[i] = NewObject<USceneComponent>(this, *FString::Printf(TEXT("Steering_%s"), *WheelNames[i]));
		Spin[i] = NewObject<USceneComponent>(this, *FString::Printf(TEXT("Spin_%s"), *WheelNames[i]));
		for (USceneComponent* C : { Hub[i].Get(), Steering[i].Get(), Spin[i].Get() }) C->SetMobility(EComponentMobility::Movable);
		Hub[i]->SetupAttachment(Body);
		Steering[i]->SetupAttachment(Hub[i]);
		Spin[i]->SetupAttachment(Steering[i]);
		Hub[i]->RegisterComponent();
		Steering[i]->RegisterComponent();
		Spin[i]->RegisterComponent();
	}

	int32 MissingMeshes = 0, SkeletalMeshes = 0;
	// Comme VehicleView.AlignImportedWheelAxle : la rotation de repos du nœud roue peut incliner son essieu hors de l'axe Y de Spin
	// (IndyCar : 3,2° avant, 1,8° arrière, le carrossage modélisé) ; tourner autour de Y voilerait la roue. L'inclinaison est retirée
	// (le carrossage vient du roulis de Steering), le demi-tour éventuel et l'échelle sont gardés.
	const auto AlignWheelAxle = [](FTransform& Local)
	{
		const FQuat Rotation = Local.GetRotation();
		FVector Axle = Rotation.GetAxisX();
		for (const FVector& Axis : { Rotation.GetAxisY(), Rotation.GetAxisZ() })
			if (FMath::Abs(Axis.Y) > FMath::Abs(Axle.Y)) Axle = Axis;
		if (FMath::Abs(Axle.Y) < 0.5) return;
		Local.SetRotation(FQuat::FindBetweenNormals(Axle, FVector(0.0, FMath::Sign(Axle.Y), 0.0)) * Rotation);
	};
	// Création parents d'abord (récursif) ; une roue va sous Spin avec sa position annulée, son étrier sous Steering.
	TFunction<USceneComponent*(const FString&)> Create = [&](const FString& Name) -> USceneComponent*
	{
		const auto Found = Nodes.find(Key(Name));
		if (Found == Nodes.end()) return nullptr;
		FNodeEntry* Entry = &Found->second;
		if (Entry->Component) return Entry->Component;

		USceneComponent* Parent = Model;
		FTransform Local = Entry->Local;
		if (!Entry->Parent.IsEmpty())
		{
			Parent = Create(Entry->Parent);
			if (!Parent) Parent = Model;
		}
		for (int32 i = 0; i < 4; ++i)
		{
			if (Name.Equals(WheelNames[i], ESearchCase::CaseSensitive))
			{
				Parent = Spin[i];
				Local.SetTranslation(FVector::ZeroVector);
				AlignWheelAxle(Local);
			}
			else if (Entry->Parent.Equals(WheelNames[i], ESearchCase::CaseSensitive) && Name.Equals(WheelNames[i] + TEXT("Caliper"), ESearchCase::CaseSensitive))
			{
				// Reparent(steering) conserve la transformation globale : rotation de la roue composée avec la locale de l'étrier.
				FTransform WheelNoTranslation = Nodes[Key(WheelNames[i])].Local;
				WheelNoTranslation.SetTranslation(FVector::ZeroVector);
				AlignWheelAxle(WheelNoTranslation);
				Parent = Steering[i];
				Local = Local * WheelNoTranslation;
			}
		}

		USceneComponent* Component = nullptr;
		if (!Entry->MeshPath.IsEmpty())
		{
			Component = NewMeshComponent(this, *Entry, *FString::Printf(TEXT("Mesh_%d_%s"), NodeComponents.Num(), *Name));
			if (!Component) ++MissingMeshes;
			else if (Entry->bSkeletal) ++SkeletalMeshes;
		}
		if (!Component) Component = NewObject<USceneComponent>(this, *FString::Printf(TEXT("Node_%d_%s"), NodeComponents.Num(), *Name));
		Component->SetMobility(EComponentMobility::Movable);
		Component->SetupAttachment(Parent);
		Component->SetRelativeTransform(Local);
		Component->RegisterComponent();
		Entry->Component = Component;
		NodeComponents.Add(Component);
		return Component;
	};
	for (const FString& Name : Order) Create(Name);
	// Pièces d'habitacle (visual.nodes.cabin) : chemins de la scène du modèle, nœuds de nodes.json nommés par le dernier segment.
	const rg_vehicle_visual_info* VisualInfo = HostSubsystem ? HostSubsystem->GetVehicleVisual(0) : nullptr;
	TSet<const USceneComponent*> CabinRoots;
	int32 CabinMissing = 0;
	for (int32 i = 0; VisualInfo && i < VisualInfo->cabin_count; ++i)
	{
		FString Path = UTF8_TO_TCHAR(VisualInfo->cabin[i] ? VisualInfo->cabin[i] : "");
		int32 Slash = INDEX_NONE;
		if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
		const auto Found = Nodes.find(Key(Path));
		if (Found != Nodes.end() && Found->second.Component) CabinRoots.Add(Found->second.Component);
		else ++CabinMissing;
	}
	if (CabinMissing > 0)
		UE_LOG(LogRacingHost, Log, TEXT("RG_CAR habitacle : %d noeud(s) de visual.nodes.cabin absents de nodes.json"), CabinMissing);
	CreateSurfaceMaterials(CabinRoots, VisualInfo);
	// Dégâts (VehicleDamageVisualizer) : zones de visual.damage_zone_names ; nœuds de nodes.json pour dmg_splitter et dmg_wing.
	if (VisualInfo && VisualInfo->damage_zone_count > 0 && VisualInfo->damage_zone_names)
	{
		TArray<FString> Zones;
		for (int32 i = 0; i < VisualInfo->damage_zone_count; ++i)
			Zones.Add(UTF8_TO_TCHAR(VisualInfo->damage_zone_names[i] ? VisualInfo->damage_zone_names[i] : ""));
		Damage = NewObject<URacingCarDamage>(this, TEXT("Damage"));
		Damage->RegisterComponent();
		Damage->Bind(NodeComponents, Zones, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found != Nodes.end() ? Found->second.Component : nullptr;
		});
	}
	// Retroviseur central (visual.nodes.centerMirror) : dernier segment du chemin, comme les pieces d'habitacle.
	CenterMirrorNode = nullptr;
	if (VisualInfo && VisualInfo->center_mirror && *VisualInfo->center_mirror)
	{
		FString Path = UTF8_TO_TCHAR(VisualInfo->center_mirror);
		int32 Slash = INDEX_NONE;
		if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
		const auto Found = Nodes.find(Key(Path));
		if (Found != Nodes.end()) CenterMirrorNode = Found->second.Component;
		if (!CenterMirrorNode) UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR retroviseur central : noeud '%s' absent de nodes.json"), *Path);
	}
	WaterFilm.Create(this);
	SteeringWheelNode = nullptr;   // créé après la lecture de la scène du modèle
	SteeringWheelRest = FQuat::Identity;
	if (VisualInfo)
	{
		Mirrors = NewObject<URacingMirrors>(this, TEXT("Mirrors"));
		Mirrors->RegisterComponent();
		Mirrors->Build(*VisualInfo, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found == Nodes.end() ? nullptr : Found->second.Component;
		});
		Dashboard = NewObject<URacingDashboard>(this, TEXT("Dashboard"));
		Dashboard->RegisterComponent();
		// Paquet du véhicule (police et images des écrans) : vehicles/<id> du dossier de contenu partagé.
		const FString PackageDirectory = FPaths::Combine(URacingHostSettings::ResolveProjectPath(GetDefault<URacingHostSettings>()->ContentRoot), TEXT("vehicles"), VehicleId);
		Dashboard->Build(*VisualInfo, PackageDirectory, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found == Nodes.end() ? nullptr : Found->second.Component;
		});
	}

	// Ancrages comme VehicleView (Godot) : boîtes des maillages dans le repère du modèle, la carrosserie sans les roues.
	auto UnderWheel = [&](const FString& Name)
	{
		FString Current = Name;
		for (int32 Depth = 0; Depth < 64 && !Current.IsEmpty(); ++Depth)
		{
			for (const FString& Wheel : WheelNames) if (Current.Equals(Wheel, ESearchCase::CaseSensitive)) return true;
			const auto Found = Nodes.find(Key(Current));
			Current = Found == Nodes.end() ? FString() : Found->second.Parent;
		}
		return false;
	};
	FBox AllBox(ForceInit);
	for (const FString& Name : Order)
	{
		FBox Box;
		if (!ComponentMeshBox(Nodes[Key(Name)].Component, Box)) continue;
		Box = Box.TransformBy(ModelTransform(Nodes, Name));
		AllBox += Box;
		if (!UnderWheel(Name)) BodyBoxModelCm += Box;
	}
	// Marqueurs de la scène du modèle : repère de VehicleModelNormalizer.gd (GLB mis à l'échelle de la longueur documentée, centré,
	// point le plus bas au sol), ramené au repère du modèle importé : p = (-z, x, y) * 100 / facteur + (centre x, centre y, bas).
	bHasEye = false;
	RacingVehicleScene::FScene Tscn;
	double Factor = 0.0;
	FVector Origin;
	if (HostSubsystem && HostSubsystem->DescribeVehicle(VehicleId, Tscn) && ReadNormalizedScene(Tscn, AllBox, Factor, Origin))
	{
		auto ToModel = [&](const FVector& Q) { return FVector(-Q.Z, Q.X, Q.Y) * (100.0 / Factor) + Origin; };
		if (Vehicle.steering_wheel && *Vehicle.steering_wheel)
		{
			const FString PivotName = UTF8_TO_TCHAR(Vehicle.steering_wheel);
			FString Leaf = Tscn.SteeringWheelGroup;
			int32 Slash = INDEX_NONE;
			if (Leaf.FindLastChar(TEXT('/'), Slash)) Leaf.RightChopInline(Slash + 1);
			const auto Found = Nodes.find(Key(Leaf));
			const RacingVehicleScene::FXform* Pivot = Tscn.Nodes.Find(PivotName);
			if (!Leaf.IsEmpty() && Found != Nodes.end() && Found->second.Component && Pivot && Pivot->bPlaced)
				AttachSteeringWheel(*Found->second.Component, *Pivot, ToModel(Pivot->O));
			else UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR volant : groupe '%s' ou pivot '%s' introuvable"), *Tscn.SteeringWheelGroup, *PivotName);
		}
		if (const FVector* Exhaust = Tscn.Position(TEXT("Exhaust")))
			ExhaustHaze = URacingExhaustHaze::Create(this, Model, ToModel(*Exhaust + FVector(0.0, 0.0, 0.1)), URacingExhaustHaze::EffectiveSetting());
		Wipers.Create(VisualInfo, Tscn, Model, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found == Nodes.end() ? nullptr : Found->second.Component;
		});
		CreateWindscreen(VisualInfo, Factor, Origin, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found == Nodes.end() ? nullptr : Found->second.Component;
		});
		CreateSoftParts(VisualInfo, Factor, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found == Nodes.end() ? nullptr : Found->second.Component;
		});
		CreateTiresAndKeychain(Tscn, VehicleId, Factor, Origin, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found == Nodes.end() ? nullptr : Found->second.Component;
		});
		{
			TArray<USceneComponent*> LiveryNodes;
			for (USceneComponent* Node : NodeComponents) LiveryNodes.Add(Node);
			RacingCarLivery::Apply(this, LiveryNodes, Tscn, VehicleId, VisualInfo);
		}
		if (Lamps.Create(this, Model, Tscn.Lamps, Factor, Origin))
			UE_LOG(LogRacingHost, Log, TEXT("RG_NIGHT voiture %s : %d projecteurs, %d lentilles"), *VehicleId, Lamps.NumSpots(), Lamps.NumLenses());
		if (const FVector* Eye = Tscn.Position(TEXT("DriverEye")))
		{
			EyeModelCm = ToModel(*Eye);
			bHasEye = true;
		}
		if (const FVector* Plush = Tscn.Position(TEXT("Keychain")))
		{
			MeasureKeychainContacts(VisualInfo, Factor, Origin, ToModel(*Plush), [&Nodes](const FString& Name) -> USceneComponent*
			{
				const auto Found = Nodes.find(Key(Name));
				return Found == Nodes.end() ? nullptr : Found->second.Component;
			});
		}
		// Contrôle du repère : pivots de roue de la scène du modèle contre les nœuds de roue importés.
		static const TCHAR* PivotNames[4] = { TEXT("WheelFrontLeft"), TEXT("WheelFrontRight"), TEXT("WheelRearLeft"), TEXT("WheelRearRight") };
		double WheelGapCm = -1.0;
		for (int32 i = 0; i < 4; ++i)
			if (const FVector* Pivot = Tscn.Position(PivotNames[i]))
				WheelGapCm = FMath::Max(WheelGapCm, FVector::Dist(ToModel(*Pivot), ModelTransform(Nodes, WheelNames[i]).GetLocation()));
		UE_LOG(LogRacingHost, Log, TEXT("RG_ANCHORS description facteur=%.4f oeil=%s ecart_roues_cm=%.1f (%s)"), Factor,
			bHasEye ? *EyeModelCm.ToString() : TEXT("absent"), WheelGapCm, *VehicleId);
	}
	else
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_ANCHORS description illisible ou sans dimensions : %s (pas de vue interieure)"), *VehicleId);
	}
	// Rétroviseurs de portière (rg_vehicle_visual_info.side_mirrors) : centre de la boîte, gauche = y négatif ; les deux ou aucun.
	bHasMirrors = false;
	if (const rg_vehicle_visual_info* Visual = HostSubsystem ? HostSubsystem->GetVehicleVisual(0) : nullptr)
	{
		bool bLeft = false, bRight = false;
		for (int32 i = 0; i < Visual->side_mirror_count; ++i)
		{
			const FString Name = UTF8_TO_TCHAR(Visual->side_mirrors[i] ? Visual->side_mirrors[i] : "");
			const auto Found = Nodes.find(Key(Name));
			if (Name.IsEmpty() || Found == Nodes.end()) continue;
			const FTransform T = ModelTransform(Nodes, Name);
			FBox Box;
			const FVector Center = ComponentMeshBox(Found->second.Component, Box) ? Box.TransformBy(T).GetCenter() : T.GetLocation();
			const bool bIsLeft = Center.Y < ModelAxleMidpointCm.Y;
			MirrorModelCm[bIsLeft ? 0 : 1] = Center;
			(bIsLeft ? bLeft : bRight) = true;
		}
		bHasMirrors = bLeft && bRight;
	}

	// Pose du modèle au centre de masse du véhicule, repère des ancres publiées (rg_frame_view.body_anchors).
	if (const rg_vehicle_visual_info* Visual = HostSubsystem ? HostSubsystem->GetVehicleVisual(0) : nullptr)
		AnchorModelCm = FVector(
			(Vehicle.front_axle_offset_m + Vehicle.rear_axle_offset_m) * 50.0 - ModelAxleMidpointCm.X * ModelScale.X,
			Visual->cg_lateral_offset_m * 100.0 - ModelAxleMidpointCm.Y * ModelScale.Y,
			-(Visual->cg_height_m - Visual->static_sag_m) * 100.0);

	bBuilt = true;
	ApplyLayout(FVector::ZeroVector);
	bLayoutApplied = false;   // refait à la première image (centre de masse publié)
	UE_LOG(LogRacingHost, Log, TEXT("Voiture construite : %d lus, %d noeuds, %d maillages squelettiques, %d maillages introuvables, echelle modele (%.4f, %.4f)"),
		static_cast<int32>(Nodes.size()), NodeComponents.Num(), SkeletalMeshes, MissingMeshes, ModelScale.X, ModelScale.Y);
	return true;
}

void ARacingCarPawn::AttachSteeringWheel(USceneComponent& Group, const RacingVehicleScene::FXform& Pivot, const FVector& PivotModelCm)
{
	auto InModel = [this](const USceneComponent* Component)
	{
		FTransform Result = FTransform::Identity;
		for (const USceneComponent* C = Component; C && C != Model; C = C->GetAttachParent()) Result = Result * C->GetRelativeTransform();
		return Result;
	};
	// Pivot de la scène du modèle dans le repère du modèle : X = colonne (-Z Godot, vers l'avant), Z = Y Godot.
	auto Axis = [](const FVector& G) { return FVector(-G.Z, G.X, G.Y); };
	const FQuat Rotation = FRotationMatrix::MakeFromXZ(-Axis(Pivot.Z), Axis(Pivot.Y)).ToQuat();

	// VehicleModelNormalizer.gd (_attach_steering_wheel) : pivot recentré sur la boîte des maillages du groupe, perpendiculairement
	// à la colonne ; sa position le long de la colonne reste celle de la scène du modèle.
	TArray<USceneComponent*> Parts;
	Group.GetChildrenComponents(true, Parts);
	Parts.Add(&Group);
	FBox Bounds(ForceInit);
	for (USceneComponent* Part : Parts)
	{
		FBox Box;
		if (ComponentMeshBox(Part, Box)) Bounds += Box.TransformBy(InModel(Part) * FTransform(Rotation.Inverse()));
	}
	if (!Bounds.IsValid)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR volant : aucun maillage sous '%s'"), *Group.GetName());
		return;
	}
	const FVector Center = Bounds.GetCenter();
	const FVector Location = Rotation.RotateVector(FVector(Rotation.UnrotateVector(PivotModelCm).X, Center.Y, Center.Z));

	USceneComponent* Parent = Group.GetAttachParent();
	const FTransform PivotInModel(Rotation, Location);
	const FTransform PivotLocal = PivotInModel.GetRelativeTransform(InModel(Parent));
	const FTransform GroupLocal = InModel(&Group).GetRelativeTransform(PivotInModel);
	USceneComponent* Node = NewObject<USceneComponent>(this, TEXT("SteeringWheelPivot"));
	Node->SetMobility(EComponentMobility::Movable);
	Node->SetupAttachment(Parent);
	Node->SetRelativeTransform(PivotLocal);
	Node->RegisterComponent();
	Group.AttachToComponent(Node, FAttachmentTransformRules::KeepRelativeTransform);
	Group.SetRelativeTransform(GroupLocal);
	SteeringWheelNode = Node;
	SteeringWheelRest = PivotLocal.GetRotation();
	UE_LOG(LogRacingHost, Log, TEXT("RG_CAR volant groupe=%s pivot=%s rayon_boite=%s"), *Group.GetName(), *Location.ToString(), *Bounds.GetExtent().ToString());
}

void ARacingCarPawn::CreateSurfaceMaterials(const TSet<const USceneComponent*>& CabinRoots, const rg_vehicle_visual_info* Visual)
{
	// Ambiance de l'habitacle : couleur du manifeste (sRGB, comme Color de Godot) en linéaire × énergie ; noire sans la section.
	FLinearColor CabinAmbient = FLinearColor::Black;
	const bool bCabinLighting = Visual && Visual->struct_size >= sizeof(rg_vehicle_visual_info) && Visual->cabin_lighting != 0;
	if (bCabinLighting)
	{
		const FLinearColor Srgb(Visual->cabin_ambient_rgb[0], Visual->cabin_ambient_rgb[1], Visual->cabin_ambient_rgb[2]);
		CabinAmbient = FLinearColor::FromSRGBColor(Srgb.QuantizeRound()) * Visual->cabin_ambient_energy;
		CabinAmbient.A = 1.f;
	}
	// Reflets indirects de l'habitacle (intensité de la sonde Godot), portés par l'occlusion du matériau.
	const float CabinReflection = bCabinLighting ? FMath::Clamp(Visual->cabin_reflection_intensity, 0.f, 1.f) : 1.f;
	static const FName CabinAmbientName(TEXT("CabinAmbient")), CabinReflectionName(TEXT("CabinReflection"));
	TMap<TPair<UMaterialInterface*, bool>, UMaterialInstanceDynamic*> Shared;
	TMap<TPair<UMaterialInterface*, int32>, UMaterialInstanceDynamic*> Discs;
	int32 DiscsPerWheel[4] = { 0, 0, 0, 0 };
	int32 CabinMeshes = 0, CabinOtherSlots = 0;
	for (USceneComponent* Node : NodeComponents)
	{
		UMeshComponent* Mesh = Cast<UMeshComponent>(Node);
		if (!Mesh) continue;
		int32 Wheel = INDEX_NONE;
		for (const USceneComponent* P = Mesh->GetAttachParent(); P && Wheel == INDEX_NONE; P = P->GetAttachParent())
			for (int32 i = 0; i < 4; ++i)
				if (P == Spin[i] || P == Steering[i]) Wheel = i;
		bool bCabin = false;
		for (const USceneComponent* P = Mesh; P && P != Model && !bCabin; P = P->GetAttachParent()) bCabin = CabinRoots.Contains(P);
		CabinMeshes += bCabin ? 1 : 0;
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
		{
			UMaterialInterface* Source = Mesh->GetMaterial(Slot);
			const UMaterial* Master = Source ? Source->GetMaterial() : nullptr;
			if (!Master) continue;
			const FString Name = Master->GetName();
			if (!Name.StartsWith(TEXT("M_RgCar")) || Name == TEXT("M_RgCarLens"))
			{
				CabinOtherSlots += bCabin && Name != TEXT("M_RgCarLens") ? 1 : 0;
				continue;
			}
			const bool bDisc = Name == TEXT("M_RgCarDisc");
			const bool bRim = Name == TEXT("M_RgCarRim");
			// Pièces de roue : seules la jante et le disque suivent un état (comme Godot).
			if (Wheel != INDEX_NONE && !bDisc && !bRim) continue;
			if (bDisc)
			{
				if (Wheel == INDEX_NONE) continue;
				UMaterialInstanceDynamic*& Instance = Discs.FindOrAdd(TPair<UMaterialInterface*, int32>(Source, Wheel));
				if (!Instance)
				{
					Instance = UMaterialInstanceDynamic::Create(Source, this);
					DiscMaterials.Add(Instance);
					DiscWheels.Add(Wheel);
					++DiscsPerWheel[Wheel];
				}
				Mesh->SetMaterial(Slot, Instance);
			}
			else
			{
				// Verre et jantes : sans ambiance (le verre est translucide, comme dans Godot où la sonde ne touche que l'opaque).
				// Le verre de l'habitacle (pare-brise) reste mouillé avec la carrosserie.
				const bool bCabinPiece = bCabin && !bRim && Name != TEXT("M_RgCarGlass");
				const bool bCabinInstance = bCabinPiece && bCabinLighting;
				UMaterialInstanceDynamic*& Instance = Shared.FindOrAdd(TPair<UMaterialInterface*, bool>(Source, bCabinPiece));
				if (!Instance)
				{
					Instance = UMaterialInstanceDynamic::Create(Source, this);
					// Habitacle : à l'abri de la pluie, ni Wet ni film d'eau (la saleté reste, comme la carrosserie).
					(bRim ? RimMaterials : bCabinPiece ? CabinMaterials : BodyMaterials).Add(Instance);
					if (bCabinInstance)
					{
						Instance->SetVectorParameterValue(CabinAmbientName, CabinAmbient);
						Instance->SetScalarParameterValue(CabinReflectionName, CabinReflection);
						++CabinMaterialCount;
					}
				}
				Mesh->SetMaterial(Slot, Instance);
			}
		}
	}
	UE_LOG(LogRacingHost, Log, TEXT("RG_CAR surface carrosserie=%d habitacle_sec=%d jantes=%d disques=%d/%d/%d/%d habitacle=%d maillages, %d instances, %d emplacements hors M_RgCar, ambiance=%s reflets=%.2f"),
		BodyMaterials.Num(), CabinMaterials.Num(), RimMaterials.Num(), DiscsPerWheel[0], DiscsPerWheel[1], DiscsPerWheel[2], DiscsPerWheel[3],
		CabinMeshes, CabinMaterialCount, CabinOtherSlots, *CabinAmbient.ToString(), CabinReflection);
}

void ARacingCarPawn::CreateWindscreen(const rg_vehicle_visual_info* Visual, double Factor, const FVector& OriginCm,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	if (!Visual || !Visual->windshield || !*Visual->windshield) return;
	FString Path = UTF8_TO_TCHAR(Visual->windshield);
	int32 Slash = INDEX_NONE;
	if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
	USceneComponent* Root = FindNode(Path);
	if (!Root)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_WINDSCREEN noeud '%s' absent de nodes.json"), *Path);
		return;
	}
	TArray<USceneComponent*> Found;
	Root->GetChildrenComponents(true, Found);
	Found.Insert(Root, 0);
	TArray<UStaticMeshComponent*> Panes;
	for (USceneComponent* C : Found)
		if (UStaticMeshComponent* Mesh = Cast<UStaticMeshComponent>(C)) Panes.Add(Mesh);
	if (!Windscreen.Create(this, Panes, Model, Factor, OriginCm, Wipers))
		UE_LOG(LogRacingHost, Warning, TEXT("RG_WINDSCREEN noeud '%s' sans maillage exploitable"), *Path);
}

void ARacingCarPawn::MeasureKeychainContacts(const rg_vehicle_visual_info* Visual, double Factor, const FVector& OriginCm, const FVector& PivotModelCm,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	bKeychainBox = bKeychainGlass = bKeychainContactsDirty = false;
	if (!Visual || !Model) return;
	// Modele Unreal (cm, X avant, Y droite, Z haut) vers les axes du modele de Godot (+X droite, +Y haut, +Z arriere, m), inverse de ToModel.
	const FTransform ModelInverse = Model->GetComponentTransform().Inverse();
	const double ToMeters = Factor / 100.0;
	auto ToGodotAxes = [&](const FVector& ModelCm) { const FVector D = ModelCm - OriginCm; return FVector(D.Y, D.Z, -D.X) * ToMeters; };
	const FVector Pivot = ToGodotAxes(PivotModelCm);
	// Boite, dans les axes de Godot, des maillages sous un noeud.
	auto BoundsUnder = [&](USceneComponent* Root, FVector& OutMin, FVector& OutMax) -> bool
	{
		if (!Root) return false;
		TArray<USceneComponent*> Parts;
		Root->GetChildrenComponents(true, Parts);
		Parts.Add(Root);
		bool bAny = false;
		OutMin = FVector(MAX_dbl); OutMax = FVector(-MAX_dbl);
		for (const USceneComponent* Part : Parts)
		{
			const UMeshComponent* Mesh = Cast<UMeshComponent>(Part);
			if (!Mesh) continue;
			const FBox World = Mesh->Bounds.GetBox();
			for (int32 Corner = 0; Corner < 8; ++Corner)
			{
				const FVector WorldCorner((Corner & 1) ? World.Max.X : World.Min.X, (Corner & 2) ? World.Max.Y : World.Min.Y, (Corner & 4) ? World.Max.Z : World.Min.Z);
				const FVector G = ToGodotAxes(ModelInverse.TransformPosition(WorldCorner));
				OutMin = OutMin.ComponentMin(G); OutMax = OutMax.ComponentMax(G);
				bAny = true;
			}
		}
		return bAny;
	};
	auto LastSegment = [](const char* Declared) -> FString
	{
		if (!Declared || !*Declared) return FString();
		FString Path = UTF8_TO_TCHAR(Declared);
		int32 Slash = INDEX_NONE;
		if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
		return Path;
	};
	FVector Min, Max;
	if (const FString Mirror = LastSegment(Visual->center_mirror); !Mirror.IsEmpty() && BoundsUnder(FindNode(Mirror), Min, Max))
	{
		const FVector A = Min - Pivot, B = Max - Pivot;
		KeychainBoxMin[0] = A.X; KeychainBoxMin[1] = A.Y; KeychainBoxMin[2] = A.Z;
		KeychainBoxMax[0] = B.X; KeychainBoxMax[1] = B.Y; KeychainBoxMax[2] = B.Z;
		bKeychainBox = true;
	}
	if (const FString Glass = LastSegment(Visual->windshield); !Glass.IsEmpty() && BoundsUnder(FindNode(Glass), Min, Max))
	{
		// La vitre monte de son bord avant bas a son bord arriere haut : l'habitacle est dessous et derriere cette diagonale (comme Godot).
		const FVector Size = Max - Min;
		if (Size.Y > 1e-3 && Size.Z > 1e-3)
		{
			const FVector Normal = FVector(0.0, -Size.Z, Size.Y).GetSafeNormal();
			const FVector Point = (Min + Max) * 0.5 - Pivot;
			KeychainGlassPoint[0] = Point.X; KeychainGlassPoint[1] = Point.Y; KeychainGlassPoint[2] = Point.Z;
			KeychainGlassNormal[0] = Normal.X; KeychainGlassNormal[1] = Normal.Y; KeychainGlassNormal[2] = Normal.Z;
			bKeychainGlass = true;
		}
	}
	bKeychainContactsDirty = true;
}

void ARacingCarPawn::CreateSoftParts(const rg_vehicle_visual_info* Visual, double Factor, TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	SoftParts = FRacingCarSoftParts();
	if (!Visual) return;
	for (const bool bNet : { false, true })
	{
		const char* Declared = bNet ? Visual->window_net : Visual->harness;
		if (!Declared || !*Declared) continue;
		FString Path = UTF8_TO_TCHAR(Declared);
		int32 Slash = INDEX_NONE;
		if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
		USceneComponent* Root = FindNode(Path);
		if (!Root) UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR %s : noeud '%s' absent de nodes.json"), bNet ? TEXT("filet") : TEXT("harnais"), *Path);
		SoftParts.Create(this, Root, bNet, Factor, BodyMaterials, CabinMaterials);
	}
}

void ARacingCarPawn::CreateTiresAndKeychain(const RacingVehicleScene::FScene& Scene, const FString& VehicleId, double Factor, const FVector& Origin,
	TFunctionRef<USceneComponent*(const FString&)> FindNode)
{
	Tires = FRacingCarTires();
	Keychain = FRacingCarKeychain();
	bTireGeometrySent = false;
	if (Scene.bTireDeformation)
	{
		for (int32 i = 0; i < 4; ++i)
		{
			FString Path = Scene.TireMeshes[i];
			int32 Slash = INDEX_NONE;
			if (Path.FindLastChar(TEXT('/'), Slash)) Path.RightChopInline(Slash + 1);
			USceneComponent* Node = Path.IsEmpty() ? nullptr : FindNode(Path);
			if (!Node) { UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR pneu %d : noeud '%s' absent de nodes.json, pneu non deforme"), i, *Path); }
			else Tires.Create(this, i, Node);
		}
	}
	FVector Pivot;
	if (Scene.bKeychain && !Scene.KeychainModel.IsEmpty())
	{
		if (!Scene.KeychainPivot(Pivot)) { UE_LOG(LogRacingHost, Warning, TEXT("RG_CAR peluche : marqueur Keychain absent de la description de %s"), *VehicleId); }
		else Keychain.Create(this, Model, VehicleId, Pivot, Origin, 100.0 / Factor);
	}
}

void ARacingCarPawn::SetDamageOverride(float Weight, float Detach)
{
	if (Damage) Damage->SetOverrides(Weight, Detach);
}

void ARacingCarPawn::PushSurfaceState()
{
	static const FName DirtName(TEXT("Dirt")), WetName(TEXT("Wet")), DustName(TEXT("BrakeDust")), ColorName(TEXT("GlowColor")), EnergyName(TEXT("GlowEnergy"));
	const float Dirt = IsFinite(ForcedDirt) ? FMath::Clamp(ForcedDirt, 0.f, 1.f) : Surface.DirtLevel();
	// Repère de la projection du film (vue de dessus), comme Godot : centre des quatre roues et axes de la caisse.
	static const FName FilmName(TEXT("FilmTex")), OriginName(TEXT("CarOrigin")), ForwardName(TEXT("CarForward")), RightName(TEXT("CarRight")), UpName(TEXT("CarUp"));
	UTexture* Film = WaterFilm.Texture();
	if (Film && bBuilt)
	{
		const FLinearColor Origin((GetWheelCenter(0) + GetWheelCenter(1) + GetWheelCenter(2) + GetWheelCenter(3)) * 0.25);
		const FLinearColor Forward(GetActorForwardVector()), Right(GetActorRightVector()), Up(GetActorUpVector());
		for (const TArray<TObjectPtr<UMaterialInstanceDynamic>>* List : { &BodyMaterials, &RimMaterials })
			for (UMaterialInstanceDynamic* Material : *List)
			{
				Material->SetTextureParameterValue(FilmName, Film);
				Material->SetVectorParameterValue(OriginName, Origin);
				Material->SetVectorParameterValue(ForwardName, Forward);
				Material->SetVectorParameterValue(RightName, Right);
				Material->SetVectorParameterValue(UpName, Up);
			}
	}
	for (UMaterialInstanceDynamic* Material : BodyMaterials)
	{
		Material->SetScalarParameterValue(DirtName, Dirt);
		Material->SetScalarParameterValue(WetName, Surface.Wet);
	}
	for (UMaterialInstanceDynamic* Material : CabinMaterials) Material->SetScalarParameterValue(DirtName, Dirt);
	for (UMaterialInstanceDynamic* Material : RimMaterials)
	{
		Material->SetScalarParameterValue(DustName, Surface.Dust);
		Material->SetScalarParameterValue(WetName, Surface.Wet);
	}
	for (int32 i = 0; i < DiscMaterials.Num(); ++i)
	{
		const FRacingDiscGlow& Glow = Surface.Glow[DiscWheels[i]];
		DiscMaterials[i]->SetVectorParameterValue(ColorName, Glow.Color);
		DiscMaterials[i]->SetScalarParameterValue(EnergyName, Glow.Energy * DiscGlowLuminancePerEnergy);
	}
}

void ARacingCarPawn::SetSurfaceOverrides(float DiscTempC, float Dirt)
{
	ForcedDiscTempC = DiscTempC;
	ForcedDirt = Dirt;
	PushSurfaceState();
}

void ARacingCarPawn::ApplyLayout(const FVector& InCenterOfMassM)
{
	CenterOfMassM = InCenterOfMassM;
	// Même formules que VehicleView.ApplyCenterOfMass (x avant, y droite, z haut ; mètres puis cm).
	Model->SetRelativeScale3D(FVector(ModelScale.X, ModelScale.Y, 1.0));
	Model->SetRelativeLocation(FVector(
		-CenterOfMassM.X * 100.0 - ModelAxleMidpointCm.X * ModelScale.X,
		CenterOfMassM.Y * 100.0 - ModelAxleMidpointCm.Y * ModelScale.Y,
		-(CenterOfMassM.Z - StaticSagM) * 100.0));
	for (int32 i = 0; i < 4; ++i)
	{
		const bool bFront = i < 2;
		const double Side = (i & 1) == 0 ? -1.0 : 1.0;
		const double Track = bFront ? FrontTrackM : RearTrackM;
		const double AxleOffset = (bFront ? 0.5 : -0.5) * WheelbaseM - CenterOfMassM.X;
		WheelRestCm[i] = FVector(AxleOffset * 100.0, (Side * Track * 0.5 + CenterOfMassM.Y) * 100.0, (WheelRadiusM - CenterOfMassM.Z) * 100.0);
		if (Hub[i]) Hub[i]->SetRelativeLocation(WheelRestCm[i]);
	}
	UpdateAnchors();
}

void ARacingCarPawn::UpdateAnchors()
{
	// Capot et arrière : l'hôte les déduit de la boîte de la caisse (rg_host_set_body_bounds, ISO m, repère de la voiture) ; œil = DriverEye.
	const FTransform ModelPose = Model->GetRelativeTransform();
	bBodyBoundsDirty = false;
	Anchors = {};
	Anchors.struct_size = sizeof(rg_camera_anchors);
	Anchors.flags = (bHasEye ? RG_ANCHOR_INTERIOR : 0) | (bHasMirrors ? RG_ANCHOR_SIDE_MIRRORS : 0);
	if (BodyBoxModelCm.IsValid)
	{
		const FBox Box = BodyBoxModelCm.TransformBy(ModelPose);
		BodyMinIso = ToIso(FVector(Box.Min.X, Box.Max.Y, Box.Min.Z));   // Y Unreal (droite) -> Y ISO (gauche) : min et max s'échangent
		BodyMaxIso = ToIso(FVector(Box.Max.X, Box.Min.Y, Box.Max.Z));
		bBodyBoundsDirty = true;
	}
	else
	{
		// Sans maillage : capot et arrière par défaut de l'hôte (CameraAnchors.Default), rétroviseur central compris.
		RearCameraBodyCm = FVector(-260.0, 0.0, 140.0);
		Anchors.hood = ToIso(FVector(60.0, 0.0, 120.0));
		Anchors.rear = ToIso(RearCameraBodyCm);
	}
	if (bHasEye) Anchors.interior = ToIso(ModelPose.TransformPosition(EyeModelCm));
	if (bHasMirrors)
	{
		Anchors.side_mirror_left = ToIso(ModelPose.TransformPosition(MirrorModelCm[0]));
		Anchors.side_mirror_right = ToIso(ModelPose.TransformPosition(MirrorModelCm[1]));
	}
	// Mouvement de la tête : publié par l'hôte (view.driver), repris à chaque image par Present.
	bAnchorsDirty = true;
}

void ARacingCarPawn::Present(const rg_frame_view& View, float Dt)
{
	// Image revenue en arrière (nouveau départ) : voiture propre.
	if (View.tick < LastTick)
	{
		Surface.Reset();
		WaterFilm.Reset(this);
		SoftParts.Reset(Model ? Model->GetComponentTransform() : FTransform::Identity);
		Tires.Reset();
	}
	LastTick = View.tick;
	SpeedKmh = View.dynamics.speed_mps * 3.6f;
	if (!bBuilt) return;

	// Caisse : pose publiée, repère monde.
	const FQuat BodyRotation = ToFQuat(View.body.rotation);
	SetActorLocationAndRotation(ToFVector(View.body.position), BodyRotation, false, nullptr, ETeleportType::TeleportPhysics);

	// Profondeur de champ (plan 85) : ralenti = rejeu actif ; mise au point = distance caméra -> voiture suivie (positions du contrat).
	if (!bDofEnvironmentSearched)
	{
		bDofEnvironmentSearched = true;
		DofEnvironment = Cast<ARacingEnvironment>(UGameplayStatics::GetActorOfClass(this, ARacingEnvironment::StaticClass()));
	}
	if (ARacingEnvironment* DofEnv = DofEnvironment.Get())
		RacingRender::UpdateDepthOfField(DofEnv, RacingRender::Setting(RG_HOST_RENDER_SETTING_DEPTH_OF_FIELD), View.replay.active != 0,
			ShowsInterior(View.camera), float(FVector::Dist(ToFVector(View.camera.pose.position), ToFVector(View.body.position))));
	if (ARacingEnvironment* PhotoEnv = DofEnvironment.Get())
		RacingRender::UpdatePhoto(PhotoEnv, View.photo.active != 0, View.photo.f_number, View.photo.focus_meters, View.photo.exposure_ev, View.photo.near_sharp_meters, View.photo.far_sharp_meters);   // mode photo : remplace la profondeur de champ

	// Affaissement statique : moyenne des compressions à la première image (la voiture est posée au départ).
	if (!bSagKnown)
	{
		float Sum = 0.f;
		for (int32 i = 0; i < 4; ++i) Sum += IsFinite(View.wheels.items[i].suspension_meters) ? View.wheels.items[i].suspension_meters : 0.f;
		StaticSagM = FMath::Max(0.f, Sum * 0.25f);
		bSagKnown = true;
		bLayoutApplied = false;
	}
	const FVector CenterOfMass = ToFVector(View.dynamics.center_of_mass_from_axle_midpoint);
	if (!bLayoutApplied || (!CenterOfMass.IsZero() && FVector::DistSquared(CenterOfMass, CenterOfMassM) > 1e-10))
	{
		ApplyLayout(CenterOfMass);
		bLayoutApplied = true;
	}

	// Caméra du rétroviseur central : ancre arrière de l'hôte (boîte de la caisse), déplacée avec le modèle comme le centre de masse.
	if (View.body_anchors.valid)
		RearCameraBodyCm = ToFVector(View.body_anchors.rear) + Model->GetRelativeLocation() - AnchorModelCm;

	// Roues : mêmes champs et même composition que VehicleView.UpdateWheel.
	const float ClampedDt = FMath::Clamp(Dt, 0.f, 0.1f);
	const rg_replay_view& Replay = View.replay;
	const float SpinDt = Replay.active == 0 ? ClampedDt
		: (Replay.user_paused || Replay.ended || Replay.awaiting_start || !FMath::IsFinite(static_cast<float>(Replay.time_scale)))
			? 0.f : ClampedDt * static_cast<float>(FMath::Clamp(Replay.time_scale, 0.0, 10.0));
	const FQuat InverseBody = BodyRotation.Inverse();
	for (int32 i = 0; i < 4; ++i)
	{
		const rg_wheel_view& Wheel = View.wheels.items[i];
		const float Compression = IsFinite(Wheel.suspension_meters) ? FMath::Max(0.f, Wheel.suspension_meters) : 0.f;
		Hub[i]->SetRelativeLocation(WheelRestCm[i] + FVector(0, 0, Compression * 100.0));

		// Braquage : rotation du moyeu publiée (braquage composé à la caisse) ramenée au repère de la caisse ; carrossage ensuite, comme Q(haut, lacet) * Q(avant, carrossage).
		const float Camber = IsFinite(Wheel.camber_rad) ? Wheel.camber_rad : 0.f;
		const FQuat SteeringRelative = InverseBody * ToFQuat(Wheel.hub.rotation);
		// Rotation d'angle Camber autour de l'avant du repère de la voiture, écrite par la conversion du contrat (x et z opposés).
		const FQuat CamberQuat(-FMath::Sin(Camber * 0.5f), 0.0, 0.0, FMath::Cos(Camber * 0.5f));
		Steering[i]->SetRelativeRotation(SteeringRelative * CamberQuat);

		if (IsFinite(Wheel.angular_speed_rad_per_sec))
		{
			SpinRad[i] = FMath::Fmod(SpinRad[i] + Wheel.angular_speed_rad_per_sec * SpinDt, static_cast<float>(UE_TWO_PI));
			Spin[i]->SetRelativeRotation(FQuat(FVector(0, 1, 0), SpinRad[i]));
		}
	}

	// Volant : repos * rotation autour de l'axe +Z du pivot Godot (vers le conducteur), soit -X du modèle importé ; la conversion
	// Godot -> Unreal est une symétrie (déterminant -1), le sens s'inverse comme pour la rotation des roues : axe +X, angle publié.
	if (SteeringWheelNode)
	{
		const float WheelAngle = IsFinite(View.inputs.steering_wheel_radians) ? View.inputs.steering_wheel_radians : 0.f;
		SteeringWheelNode->SetRelativeRotation(SteeringWheelRest * FQuat(FVector(1, 0, 0), WheelAngle));
	}

	// Pneus : sommets des maillages en place envoyés une fois à l'hôte qui les mesure, puis forme publiée appliquée.
	USceneComponent* const SteeringNodes[4] = { Steering[0], Steering[1], Steering[2], Steering[3] };
	if (!bTireGeometrySent && bLayoutApplied && HostSubsystem)
	{
		bTireGeometrySent = true;
		for (int32 i = 0; i < 4; ++i)
			if (SteeringNodes[i]) Tires.SendPoints(i, *SteeringNodes[i], *HostSubsystem);
	}
	Tires.Present(View.tyres, SteeringNodes);
	Keychain.Present(View.keychain);
	// Feux de nuit (plan 89) : mode 0 du ciel = tout éteint ; ombre du projecteur selon le réglage 42 (actif par défaut).
	{
		const bool bNight = View.sky.mode != 0;
		Lamps.Present(bNight, View.lamps.player_flags, View.sky.emissive_scale, RacingRender::Setting(RG_HOST_RENDER_SETTING_HEADLIGHT_SHADOWS) != 0);
		if (Dashboard) Dashboard->SetNightGain(bNight ? View.sky.emissive_scale * (View.sky.track_lights_on != 0 ? Lamps.DashboardNightDim() : 1.f) : 1.f);
	}
	Wipers.Present(View.wipers);
	if (ExhaustHaze)
	{
		const APlayerCameraManager* CameraManager = GetWorld() ? UGameplayStatics::GetPlayerCameraManager(this, 0) : nullptr;
		ExhaustHaze->Present(View.inputs.throttle01, View.dynamics.engine_rpm, View.dynamics.speed_mps,
			CameraManager ? CameraManager->GetCameraLocation() : Camera->GetComponentLocation());
	}
	SoftParts.Present(View, Model->GetComponentTransform());
	PushHeadMotion(View.driver);
	if (Damage) Damage->Present(View.damage);
	Windscreen.Present(this, HostSubsystem ? HostSubsystem->GetWindscreenWater() : nullptr);
	Surface.Apply(View.surface);
	WaterFilm.Step(this, View.surface.water_film);
	PushSurfaceState();

	// Caméra : pose et champ de vision publiés, sauf forçage (mode capture).
	FBox Mirror;
	if (MirrorViewFovDeg > 0.f && GetCenterMirrorBox(Mirror))
	{
		const FVector Eye = ToFVector(View.camera.pose.position);
		ApplyCamera(Eye, (Mirror.GetCenter() - Eye).Rotation().Quaternion(), MirrorViewFovDeg);
	}
	else if (!bCameraOverride) ApplyCamera(ToFVector(View.camera.pose.position), ToFQuat(View.camera.pose.rotation), View.camera.fov_degrees);
	PresentMirrors(View);
	PresentDashboard(View);
	PresentFreeCamera(View.camera);
}

void ARacingCarPawn::PresentFreeCamera(const rg_camera_view& CameraView)
{
	bFreeActive = CameraView.free_active != 0;
	bFreeFlying = CameraView.free_flying != 0;
	FreeDistanceMeters = CameraView.free_distance_meters;
	FreeElevationDegrees = CameraView.free_elevation_degrees;
	FreePivot = ToFVector(CameraView.free_pivot);
	// Souris capturée seulement pendant un glisser décidé par l'hôte ; rendue au relâchement et à la sortie.
	const bool bDragging = HostSubsystem && HostSubsystem->IsFreeCameraDragging();
	if (bDragging == bMouseCaptured) return;
	bMouseCaptured = bDragging;
	if (APlayerController* Pc = GetWorld() ? GetWorld()->GetFirstPlayerController() : nullptr) Pc->bShowMouseCursor = !bDragging;
}

void ARacingCarPawn::ToggleFreeCamera()
{
	if (HostSubsystem) HostSubsystem->SetFreeCameraOp(2);
}

void ARacingCarPawn::ResetFreeCamera()
{
	if (HostSubsystem) HostSubsystem->SetFreeCameraOp(5);
}

void ARacingCarPawn::PushHeadMotion(const rg_driver_motion_view& Driver)
{
	// Tête du pilote : l'hôte la publie en unités du moteur (cm, Y à droite), intensité de mouvement réglée comprise, et attend
	// les ancrages en mètres ISO.
	const rg_vec3 Head = ToIso(ToFVector(Driver.head_offset_meters));
	if (Anchors.head_offset.x == Head.x && Anchors.head_offset.y == Head.y && Anchors.head_offset.z == Head.z
		&& Anchors.head_pitch_down_rad == Driver.head_pitch_rad && Anchors.head_roll_left_rad == Driver.head_roll_rad)
		return;
	Anchors.head_offset = Head;
	Anchors.head_pitch_down_rad = Driver.head_pitch_rad;
	Anchors.head_roll_left_rad = Driver.head_roll_rad;
	bAnchorsDirty = true;
}

void ARacingCarPawn::PresentMirrors(const rg_frame_view& View)
{
	if (!Mirrors) return;
	FRacingMirrorFrame Frame;
	Frame.bActive = !bCameraOverride && ShowsInterior(View.camera) && View.camera.looking_back == 0;
	Frame.EyeWorld = ToFVector(View.camera.pose.position);
	Frame.bHasRestingEye = bHasEye;
	if (bHasEye)
		Frame.RestingEyeBody = Model->GetRelativeTransform().TransformPosition(EyeModelCm)
			+ FVector(View.camera.seat_forward_meters * 100.0, 0.0, View.camera.seat_up_meters * 100.0);
	Frame.RearCameraBody = RearCameraBodyCm;
	// Réglages utilisateur (0 gauche, 1 droite, 2 centre) : valeurs de l'hôte, sans reprise locale.
	Frame.Settings = View.view.mirrors;
	Frame.bHasSettings = true;
	Mirrors->Present(Frame);
}

void ARacingCarPawn::PresentDashboard(const rg_frame_view& View)
{
	if (!Dashboard) return;
	TArray<FString> Messages;
	int32 PageSteps = 0;
	if (HostSubsystem) HostSubsystem->TakeDashboardEvents(Messages, PageSteps);
	if (Messages.Num() > 0) Dashboard->Notify(Messages.Last());
	// Comme Godot (ShowsInterior) : les écrans ne sont redessinés qu'en vue intérieure.
	Dashboard->Present(View, ShowsInterior(View.camera));
}

bool ARacingCarPawn::SetCenterMirrorView(float VerticalFovDeg)
{
	FBox Box;
	if (!GetCenterMirrorBox(Box)) return false;
	bCameraOverride = false;
	MirrorViewFovDeg = VerticalFovDeg;
	return true;
}

bool ARacingCarPawn::GetCenterMirrorBox(FBox& Out) const
{
	if (!CenterMirrorNode) return false;
	TArray<USceneComponent*> Parts;
	CenterMirrorNode->GetChildrenComponents(true, Parts);
	Parts.Add(CenterMirrorNode);
	Out = FBox(ForceInit);
	for (const USceneComponent* Part : Parts)
		if (const UMeshComponent* Mesh = Cast<UMeshComponent>(Part)) Out += Mesh->Bounds.GetBox();
	return Out.IsValid != 0;
}

void ARacingCarPawn::ApplyCamera(const FVector& Location, const FQuat& Rotation, float VerticalFovDeg)
{
	// Godot règle le FOV vertical, Unreal l'horizontal.
	Camera->SetWorldLocation(Location);
	Camera->SetWorldRotation(Rotation);
	float Aspect = 16.f / 9.f;
	if (GEngine && GEngine->GameViewport)
	{
		FVector2D Size;
		GEngine->GameViewport->GetViewportSize(Size);
		if (Size.Y > 1.0) Aspect = static_cast<float>(Size.X / Size.Y);
	}
	const float VerticalFov = FMath::Clamp(VerticalFovDeg, 1.f, 170.f);
	Camera->SetFieldOfView(FMath::RadiansToDegrees(2.f * FMath::Atan(FMath::Tan(FMath::DegreesToRadians(VerticalFov) * 0.5f) * Aspect)));
}

void ARacingCarPawn::SetCameraOverride(const FVector& Location, const FRotator& Rotation, float VerticalFovDeg)
{
	bCameraOverride = true;
	MirrorViewFovDeg = 0.f;
	if (Camera) ApplyCamera(Location, Rotation.Quaternion(), VerticalFovDeg);
}

void ARacingCarPawn::ClearCameraOverride()
{
	bCameraOverride = false;
	MirrorViewFovDeg = 0.f;
}

float ARacingCarPawn::GetHeightCm() const
{
	if (!Model || !BodyBoxModelCm.IsValid) return 130.f;
	const double Ground = WheelRestCm[0].Z - WheelRadiusCm;
	return static_cast<float>(BodyBoxModelCm.TransformBy(Model->GetRelativeTransform()).Max.Z - Ground);
}

void ARacingCarPawn::GetRainRejectBox(FVector& Center, FVector& HalfExtent) const
{
	// Milieu des essieux d'après les roues au repos ; 0,65 m au-dessus du sol.
	Center = FVector((WheelRestCm[0].X + WheelRestCm[2].X) * 0.5, (WheelRestCm[0].Y + WheelRestCm[1].Y) * 0.5, (0.65 - CenterOfMassM.Z) * 100.0);
	HalfExtent = FVector(WheelbaseM * 50.0 + 90.0, FMath::Max(FrontTrackM, RearTrackM) * 50.0 + 30.0, 70.0);
}

FVector ARacingCarPawn::GetWheelCenter(int32 Wheel) const
{
	return Spin[Wheel] ? Spin[Wheel]->GetComponentLocation() : FVector::ZeroVector;
}

void ARacingCarPawn::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	if (!bDriveFromHost || !HostSubsystem) return;
	if (bStepOnRequest)
	{
		if (PendingHostStep < 0.f) return;
		const float Step = PendingHostStep;
		PendingHostStep = -1.f;
		if (bBodyBoundsDirty && HostSubsystem->SetBodyBounds(BodyMinIso, BodyMaxIso)) bBodyBoundsDirty = false;
		if (bAnchorsDirty && HostSubsystem->SetAnchors(Anchors)) bAnchorsDirty = false;
		if (bKeychainContactsDirty && HostSubsystem->SetKeychainContacts(bKeychainBox ? KeychainBoxMin : nullptr, bKeychainBox ? KeychainBoxMax : nullptr,
			bKeychainGlass ? KeychainGlassPoint : nullptr, bKeychainGlass ? KeychainGlassNormal : nullptr, Keychain.LoopToCenterMeters())) bKeychainContactsDirty = false;
		if (const rg_windscreen_frame* Frame = Windscreen.PendingFrame())
			if (HostSubsystem->SetWindscreen(*Frame)) Windscreen.FrameSent();
		if (const rg_frame_view* View = HostSubsystem->TickHost(Step))
		{
			if (ReplayCameras)
			{
				ReplayCameras->Update(*View);
				// Changement de caméra : historique temporel et exposition repartent de la nouvelle vue.
				APlayerController* Pc = GetWorld() ? GetWorld()->GetFirstPlayerController() : nullptr;
				if (ReplayCameras->CutThisUpdate() && Pc && Pc->PlayerCameraManager) Pc->PlayerCameraManager->SetGameCameraCutThisFrame();
			}
			Present(*View, Step);
		}
		return;
	}
	if (bFocused && HostSubsystem->HasHost() && HostSubsystem->IsKeyboardEnabled())
	{
		RacingKeyboard::PollPressed(KeyState, [this](int32 RgKey) { HostSubsystem->NotifyKey(RgKey); });
		// Souris : valeurs brutes, le sens est décidé par l'hôte.
		if (APlayerController* Pc = GetWorld() ? GetWorld()->GetFirstPlayerController() : nullptr)
		{
			float Dx = 0.f, Dy = 0.f;
			Pc->GetInputMouseDelta(Dx, Dy);
			if (Dx != 0.f || Dy != 0.f) HostSubsystem->NotifyPointer(RG_POINTER_MOVE, Dx, Dy);
			const float Wheel = Pc->GetInputAnalogKeyState(EKeys::MouseWheelAxis);
			if (Wheel != 0.f) HostSubsystem->NotifyPointer(RG_POINTER_WHEEL, 0.f, Wheel);
			const bool bRight = Pc->IsInputKeyDown(EKeys::RightMouseButton);
			if (bRight != bRightDown) HostSubsystem->NotifyPointer(bRight ? RG_POINTER_SECONDARY_DOWN : RG_POINTER_SECONDARY_UP, 0.f, 0.f);
			bRightDown = bRight;
			const bool bMiddle = Pc->IsInputKeyDown(EKeys::MiddleMouseButton);
			if (bMiddle != bMiddleDown) HostSubsystem->NotifyPointer(bMiddle ? RG_POINTER_MIDDLE_DOWN : RG_POINTER_MIDDLE_UP, 0.f, 0.f);
			bMiddleDown = bMiddle;
		}
	}
	// Ancrages lus sur le modèle (comme RacingGameRoot.PrepareFrame côté Godot) : pris par l'hôte à l'image suivante.
	if (bBodyBoundsDirty && HostSubsystem->SetBodyBounds(BodyMinIso, BodyMaxIso)) bBodyBoundsDirty = false;
	if (bAnchorsDirty && HostSubsystem->SetAnchors(Anchors)) bAnchorsDirty = false;
	if (bKeychainContactsDirty && HostSubsystem->SetKeychainContacts(bKeychainBox ? KeychainBoxMin : nullptr, bKeychainBox ? KeychainBoxMax : nullptr,
		bKeychainGlass ? KeychainGlassPoint : nullptr, bKeychainGlass ? KeychainGlassNormal : nullptr, Keychain.LoopToCenterMeters())) bKeychainContactsDirty = false;
	if (const rg_windscreen_frame* Frame = Windscreen.PendingFrame())
		if (HostSubsystem->SetWindscreen(*Frame)) Windscreen.FrameSent();
	if (const rg_frame_view* View = HostSubsystem->TickHost(DeltaSeconds))
	{
		// Avant Present : la caméra forcée (ou rendue à l'hôte) vaut pour cette image.
		if (ReplayCameras) ReplayCameras->Update(*View);
		Present(*View, DeltaSeconds);
	}
}
