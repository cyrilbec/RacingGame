#include "RacingGameStrict.h"
#include "RacingOpponentPawn.h"
#include "RacingCarLivery.h"
#include "RacingCarModel.h"
#include "RacingHostSubsystem.h"
#include "RacingHostSettings.h"
#include "Components/MeshComponent.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Components/LightComponent.h"
#include "RacingCarSurface.h"

using namespace RacingCarModel;

ARacingOpponentPawn::ARacingOpponentPawn()
{
	PrimaryActorTick.bCanEverTick = true;
	// Après le pawn du joueur (TG_PrePhysics), qui tique l'hôte : l'image lue est celle de ce tick.
	PrimaryActorTick.TickGroup = TG_PostPhysics;
	SpawnCollisionHandlingMethod = ESpawnActorCollisionHandlingMethod::AlwaysSpawn;
	AutoPossessPlayer = EAutoReceiveInput::Disabled;
	AutoPossessAI = EAutoPossessAI::Disabled;

	Body = CreateDefaultSubobject<USceneComponent>(TEXT("Body"));
	Body->SetMobility(EComponentMobility::Movable);
	RootComponent = Body;
}

bool ARacingOpponentPawn::Build(const URacingHostSubsystem& Host, int32 Index)
{
	if (bBuilt) return true;
	const rg_session_info* Session = Host.GetSessionInfo();
	if (!Session || (!bGhost && (!Session->opponents || Index < 0 || Index >= Session->opponent_count))) return false;
	const rg_vehicle_info& Vehicle = bGhost ? Session->vehicle : Session->opponents[Index];
	const rg_vehicle_visual_info* Visual = Host.GetVehicleVisual(bGhost ? 0 : Index + 1);
	if (!Visual) return false;
	const FString VehicleId = UTF8_TO_TCHAR(Vehicle.id ? Vehicle.id : "");
	FNodeMap Nodes;
	TArray<FString> Order;
	if (!LoadNodes(VehicleId, Nodes, Order)) return false;

	FString WheelNames[4];
	FVector P[4];
	for (int32 i = 0; i < 4; ++i)
	{
		if (!Vehicle.wheels.name[i] || Nodes.find(Vehicle.wheels.name[i]) == Nodes.end())
		{
			UE_LOG(LogRacingHost, Error, TEXT("RG_OPPONENT %s : noeud de roue %d absent de nodes.json"), *VehicleId, i);
			return false;
		}
		WheelNames[i] = UTF8_TO_TCHAR(Vehicle.wheels.name[i]);
		P[i] = Nodes[Key(WheelNames[i])].Local.GetTranslation();
	}
	const double ModelTrack = ((P[1].Y - P[0].Y) + (P[3].Y - P[2].Y)) * 0.5;
	const double ModelWheelbase = (P[0].X + P[1].X - P[2].X - P[3].X) * 0.5;
	if (!(P[1].Y - P[0].Y > 0.1 && P[3].Y - P[2].Y > 0.1 && ModelWheelbase > 0.1))
	{
		UE_LOG(LogRacingHost, Error, TEXT("RG_OPPONENT %s : pivots de roue incoherents"), *VehicleId);
		return false;
	}

	// Même placement qu'OpponentVehicleView.Build : l'origine au sol du modèle à la hauteur de caisse chargée sous le centre de masse.
	const double Wheelbase = Vehicle.front_axle_offset_m - Vehicle.rear_axle_offset_m;
	const FVector2D Scale(Wheelbase * 100.0 / ModelWheelbase, (Vehicle.front_track_m + Vehicle.rear_track_m) * 50.0 / ModelTrack);
	const FVector2D Midpoint((P[0].X + P[1].X + P[2].X + P[3].X) * 0.25, (P[0].Y + P[1].Y + P[2].Y + P[3].Y) * 0.25);
	const double AxleOffset = (Vehicle.front_axle_offset_m + Vehicle.rear_axle_offset_m) * 0.5;
	USceneComponent* Model = NewObject<USceneComponent>(this, TEXT("Model"));
	Model->SetMobility(EComponentMobility::Movable);
	Model->SetupAttachment(Body);
	Model->SetRelativeScale3D(FVector(Scale.X, Scale.Y, 1.0));
	Model->SetRelativeLocation(FVector(AxleOffset * 100.0 - Midpoint.X * Scale.X,
		Visual->cg_lateral_offset_m * 100.0 - Midpoint.Y * Scale.Y,
		-(Visual->cg_height_m - Visual->static_sag_m) * 100.0));
	Model->RegisterComponent();

	for (int32 i = 0; i < 4; ++i)
	{
		const bool bFront = i < 2;
		const double Side = (i & 1) == 0 ? -1.0 : 1.0;
		const double Track = bFront ? Vehicle.front_track_m : Vehicle.rear_track_m;
		const double Offset = bFront ? Vehicle.front_axle_offset_m : Vehicle.rear_axle_offset_m;
		const double Radius = bFront ? Visual->front_wheel_radius_m : Vehicle.wheel_radius_m;
		const double Imported = bFront ? Visual->imported_front_wheel_radius_m : Visual->imported_wheel_radius_m;
		WheelRestCm[i] = FVector(Offset * 100.0, (Side * Track * 0.5 + Visual->cg_lateral_offset_m) * 100.0, (Radius - Visual->cg_height_m) * 100.0);
		TravelM[i] = bFront ? Visual->suspension_travel_front_m : Visual->suspension_travel_rear_m;
		Hub[i] = NewObject<USceneComponent>(this, *FString::Printf(TEXT("Hub_%s"), *WheelNames[i]));
		Steering[i] = NewObject<USceneComponent>(this, *FString::Printf(TEXT("Steering_%s"), *WheelNames[i]));
		Spin[i] = NewObject<USceneComponent>(this, *FString::Printf(TEXT("Spin_%s"), *WheelNames[i]));
		Hub[i]->SetupAttachment(Body);
		Steering[i]->SetupAttachment(Hub[i]);
		Spin[i]->SetupAttachment(Steering[i]);
		Hub[i]->SetRelativeLocation(WheelRestCm[i]);
		Spin[i]->SetRelativeScale3D(FVector(Imported > 0.0 ? Radius / Imported : 1.0));
		for (USceneComponent* C : { Hub[i].Get(), Steering[i].Get(), Spin[i].Get() })
		{
			C->SetMobility(EComponentMobility::Movable);
			C->RegisterComponent();
		}
	}

	int32 Meshes = 0, Missing = 0;
	// Comme ARacingCarPawn::BuildCar : parents d'abord ; une roue sous Spin sans sa position, son étrier sous Steering.
	TFunction<USceneComponent*(const FString&)> Create = [&](const FString& Name) -> USceneComponent*
	{
		const auto Found = Nodes.find(Key(Name));
		if (Found == Nodes.end()) return nullptr;
		FNodeEntry* Entry = &Found->second;
		if (Entry->Component) return Entry->Component;
		USceneComponent* Parent = Entry->Parent.IsEmpty() ? nullptr : Create(Entry->Parent);
		if (!Parent) Parent = Model;
		FTransform Local = Entry->Local;
		for (int32 i = 0; i < 4; ++i)
		{
			if (Name.Equals(WheelNames[i], ESearchCase::CaseSensitive))
			{
				Parent = Spin[i];
				Local.SetTranslation(FVector::ZeroVector);
			}
			else if (Entry->Parent.Equals(WheelNames[i], ESearchCase::CaseSensitive) && Name.Equals(WheelNames[i] + TEXT("Caliper"), ESearchCase::CaseSensitive))
			{
				FTransform WheelNoTranslation = Nodes[Key(WheelNames[i])].Local;
				WheelNoTranslation.SetTranslation(FVector::ZeroVector);
				Parent = Steering[i];
				Local = Local * WheelNoTranslation;
			}
		}
		USceneComponent* Component = nullptr;
		if (!Entry->MeshPath.IsEmpty())
		{
			Component = NewMeshComponent(this, *Entry, *FString::Printf(TEXT("Mesh_%d"), Meshes));
			if (Component) ++Meshes;
			else ++Missing;
		}
		if (!Component) Component = NewObject<USceneComponent>(this);
		Component->SetMobility(EComponentMobility::Movable);
		Component->SetupAttachment(Parent);
		Component->SetRelativeTransform(Local);
		Component->RegisterComponent();
		Entry->Component = Component;
		return Component;
	};
	for (const FString& Name : Order) Create(Name);
	// Le volant du modèle reste hors de l'adversaire.
	if (Vehicle.steering_wheel)
	{
		const auto Found = Nodes.find(Vehicle.steering_wheel);
		if (Found != Nodes.end() && Found->second.Component) Found->second.Component->SetVisibility(false, true);
	}

	// Dégâts : cibles de morphing dmg_<zone> (visual.damage_zone_names) et pièces dmg_splitter, dmg_wing, comme le joueur (jamais pour le fantôme).
	if (!bGhost && Visual->damage_zone_count > 0 && Visual->damage_zone_names)
	{
		TArray<FString> Zones;
		TArray<TObjectPtr<USceneComponent>> NodeComponents;
		for (int32 i = 0; i < Visual->damage_zone_count; ++i)
			Zones.Add(UTF8_TO_TCHAR(Visual->damage_zone_names[i] ? Visual->damage_zone_names[i] : ""));
		for (const FString& Name : Order)
		{
			const auto Found = Nodes.find(Key(Name));
			if (Found != Nodes.end() && Found->second.Component) NodeComponents.Add(Found->second.Component);
		}
		Damage = NewObject<URacingCarDamage>(this, TEXT("Damage"));
		Damage->RegisterComponent();
		Damage->Bind(NodeComponents, Zones, [&Nodes](const FString& Name) -> USceneComponent*
		{
			const auto Found = Nodes.find(Key(Name));
			return Found != Nodes.end() ? Found->second.Component : nullptr;
		});
	}

	HostSubsystem = const_cast<URacingHostSubsystem*>(&Host);
	OpponentIndex = Index;
	bBuilt = true;
	if (bGhost)
	{
		// Ni surface, ni phares, ni livrée : un seul matériau translucide ; masqué tant que l'hôte ne publie pas de pose.
		SetActorHiddenInGame(true);
		const bool bOk = ApplyGhostMaterial();
		UE_LOG(LogRacingHost, Log, TEXT("RG_GHOST %s construit : %d maillages, %d introuvables, materiau translucide %s"), *VehicleId, Meshes, Missing, bOk ? TEXT("applique") : TEXT("ABSENT"));
		return bOk;
	}
	BindSurfaceMaterials();
	// Feux de nuit (plan 89) : repère de VehicleModelNormalizer comme pour le joueur (boîte de tous les maillages, dimensions de la description).
	RacingVehicleScene::FScene Scene;
	FBox AllBox(ForceInit);
	for (const FString& Name : Order)
	{
		const auto Found = Nodes.find(Key(Name));
		FBox Box;
		if (Found != Nodes.end() && ComponentMeshBox(Found->second.Component, Box)) AllBox += Box.TransformBy(ModelTransform(Nodes, Name));
	}
	if (AllBox.IsValid && AllBox.GetSize().X > 1.0 && const_cast<URacingHostSubsystem&>(Host).DescribeVehicle(VehicleId, Scene) && Scene.Dimensions.Z > 0.0
		&& Lamps.Create(this, Model, Scene.Lamps, Scene.Dimensions.Z * 100.0 / AllBox.GetSize().X, FVector(AllBox.GetCenter().X, AllBox.GetCenter().Y, AllBox.Min.Z)))
		UE_LOG(LogRacingHost, Log, TEXT("RG_NIGHT adversaire %d %s : %d projecteurs, %d lentilles"), Index, *VehicleId, Lamps.NumSpots(), Lamps.NumLenses());
	// Livrée de l'adversaire (choisie par l'hôte, autre que celle du joueur) : même remplacement de texture que pour le joueur.
	{
		TArray<USceneComponent*> LiveryNodes;
		Body->GetChildrenComponents(true, LiveryNodes);
		RacingCarLivery::Apply(this, LiveryNodes, Scene, VehicleId, Visual);
	}
	SetActorLocationAndRotation(FVector(Vehicle.spawn_position.x, Vehicle.spawn_position.y, Vehicle.spawn_position.z),
		FQuat(Vehicle.spawn_rotation.x, Vehicle.spawn_rotation.y, Vehicle.spawn_rotation.z, Vehicle.spawn_rotation.w).GetNormalized());
	UE_LOG(LogRacingHost, Log, TEXT("RG_OPPONENT %d %s construit : %d maillages, %d introuvables, echelle modele (%.4f, %.4f)"),
		Index, *VehicleId, Meshes, Missing, Scale.X, Scale.Y);
	return true;
}

bool ARacingOpponentPawn::BuildGhost(const URacingHostSubsystem& Host)
{
	bGhost = true;
	return Build(Host, 0);
}

bool ARacingOpponentPawn::ApplyGhostMaterial()
{
	// Verre des voitures (translucide, déjà importé) en instance dynamique : teinte bleu pâle (0,6 ; 0,8 ; 1,0), opacité 0,35.
	UMaterialInterface* Master = LoadObject<UMaterialInterface>(nullptr, TEXT("/Game/Generated/Materials/Car/M_RgCarGlass.M_RgCarGlass"));
	if (!Master)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_GHOST materiau M_RgCarGlass introuvable : tools/unreal/prepare.ps1"));
		return false;
	}
	UMaterialInstanceDynamic* Ghost = UMaterialInstanceDynamic::Create(Master, this);
	const FLinearColor Tint(0.6f, 0.8f, 1.0f, 1.0f);
	Ghost->SetVectorParameterValue(TEXT("Tint"), Tint);
	Ghost->SetVectorParameterValue(TEXT("BaseColor"), Tint);
	Ghost->SetScalarParameterValue(TEXT("Opacity"), 0.35f);
	TArray<USceneComponent*> All;
	Body->GetChildrenComponents(true, All);
	for (USceneComponent* Node : All)
	{
		if (ULightComponent* Light = Cast<ULightComponent>(Node)) { Light->SetVisibility(false); continue; }
		UMeshComponent* Mesh = Cast<UMeshComponent>(Node);
		if (!Mesh) continue;
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot) Mesh->SetMaterial(Slot, Ghost);
		Mesh->SetCastShadow(false);
		Mesh->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	}
	return true;
}

void ARacingOpponentPawn::BindSurfaceMaterials()
{
	// Mêmes maîtres et mêmes règles que le joueur (BuildCar) : carrosserie sur toutes les pièces M_RgCar*, jantes sur les roues ;
	// verre, disques et lentilles restent tels quels. Une instance par matériau source.
	TMap<UMaterialInterface*, UMaterialInstanceDynamic*> Shared;
	TArray<USceneComponent*> All;
	Body->GetChildrenComponents(true, All);
	for (USceneComponent* Node : All)
	{
		UMeshComponent* Mesh = Cast<UMeshComponent>(Node);
		if (!Mesh) continue;
		bool bWheel = false;
		for (const USceneComponent* P = Mesh->GetAttachParent(); P && !bWheel; P = P->GetAttachParent())
			for (int32 i = 0; i < 4; ++i) bWheel |= (P == Spin[i] || P == Steering[i]);
		for (int32 Slot = 0; Slot < Mesh->GetNumMaterials(); ++Slot)
		{
			UMaterialInterface* Source = Mesh->GetMaterial(Slot);
			const UMaterial* Master = Source ? Source->GetMaterial() : nullptr;
			if (!Master) continue;
			const FString Name = Master->GetName();
			const bool bRim = Name == TEXT("M_RgCarRim");
			if (!Name.StartsWith(TEXT("M_RgCar")) || Name == TEXT("M_RgCarLens") || Name == TEXT("M_RgCarDisc") || Name == TEXT("M_RgCarGlass")) continue;
			if (bWheel && !bRim) continue;
			UMaterialInstanceDynamic*& Instance = Shared.FindOrAdd(Source);
			if (!Instance)
			{
				Instance = UMaterialInstanceDynamic::Create(Source, this);
				(bRim ? RimMaterials : BodyMaterials).Add(Instance);
			}
			Mesh->SetMaterial(Slot, Instance);
		}
	}
}

void ARacingOpponentPawn::Present(const rg_opponent_view& View, const rg_opponent_extra_view* Extra)
{
	if (!bBuilt) return;
	const rg_vec3& L = View.body.position;
	const rg_quat& R = View.body.rotation;
	FQuat Rotation(R.x, R.y, R.z, R.w);
	if (Rotation.SizeSquared() < 1e-12) Rotation = FQuat::Identity;
	Rotation.Normalize();
	SetActorLocationAndRotation(FVector(L.x, L.y, L.z), Rotation, false, nullptr, ETeleportType::TeleportPhysics);
	for (int32 i = 0; i < 4; ++i)
	{
		const rg_opponent_wheel& Wheel = View.wheels.items[i];
		const float Compression = FMath::IsFinite(Wheel.suspension_meters) ? FMath::Clamp(Wheel.suspension_meters, 0.f, TravelM[i]) : 0.f;
		Hub[i]->SetRelativeLocation(WheelRestCm[i] + FVector(0, 0, Compression * 100.0));
		// Braquage publié positif à gauche (repère de la physique) ; le lacet d'Unreal est positif à droite.
		const float Steer = FMath::IsFinite(Wheel.steer_rad) ? Wheel.steer_rad : 0.f;
		Steering[i]->SetRelativeRotation(FQuat(FVector(0, 0, 1), -Steer));
		// Même sens que la roue du joueur : angle croissant avec la vitesse, autour de l'axe droit.
		const float Angle = FMath::IsFinite(Wheel.spin_rad) ? Wheel.spin_rad : 0.f;
		Spin[i]->SetRelativeRotation(FQuat(FVector(0, 1, 0), Angle));
	}
	if (Extra)
	{
		// Dégâts publiés : zones écrasées, pièces arrachées, roues cassées (moyeu masqué).
		if (Damage) Damage->Present(Extra->zone_weight01.items, Extra->splitter_detached != 0, Extra->wing_detached != 0);
		for (int32 i = 0; i < 4; ++i) Hub[i]->SetVisibility((Extra->broken_wheel_mask & (1 << i)) == 0, true);
		// Même saleté unique que le joueur (FRacingCarSurfaceState::DirtLevel) ; les rayures et le film d'eau ne sont pas publiés.
		FRacingCarSurfaceState Surface;
		Surface.Spray = Extra->spray; Surface.Front = Extra->front; Surface.Top = Extra->top; Surface.Wet = Extra->wet; Surface.Dust = Extra->dust;
		static const FName DirtName(TEXT("Dirt")), WetName(TEXT("Wet")), DustName(TEXT("BrakeDust"));
		const float Dirt = Surface.DirtLevel();
		for (UMaterialInstanceDynamic* Material : BodyMaterials)
		{
			Material->SetScalarParameterValue(DirtName, Dirt);
			Material->SetScalarParameterValue(WetName, Surface.Wet);
		}
		for (UMaterialInstanceDynamic* Material : RimMaterials)
		{
			Material->SetScalarParameterValue(DustName, Surface.Dust);
			Material->SetScalarParameterValue(WetName, Surface.Wet);
		}
	}
}

FVector ARacingOpponentPawn::GetWheelCenter(int32 Wheel) const
{
	return Spin[Wheel] ? Spin[Wheel]->GetComponentLocation() : FVector::ZeroVector;
}

void ARacingOpponentPawn::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const rg_frame_view* View = HostSubsystem ? HostSubsystem->GetLastView() : nullptr;
	if (bGhost)
	{
		const bool bVisible = View && View->ghost_visible != 0;
		SetActorHiddenInGame(!bVisible);
		if (bVisible) Present(View->ghost);
		return;
	}
	if (View && OpponentIndex >= 0 && OpponentIndex < static_cast<int32>(View->opponent_count))
	{
		Present(View->opponents.items[OpponentIndex], &View->opponent_extras.items[OpponentIndex]);
		// Bit 4 des feux publiés : lumière réelle seulement pour les adversaires les plus proches (réglage 43, appliqué par l'hôte).
		if (OpponentIndex < static_cast<int32>(sizeof(View->lamps.opponent_flags.items)))
			Lamps.Present(View->sky.mode != 0, View->lamps.opponent_flags.items[OpponentIndex], View->sky.emissive_scale, false);
	}
}
