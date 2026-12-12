#include "RacingGameStrict.h"
#include "RacingTracksideMotion.h"
#include "RacingHostSettings.h"
#include "RacingHostSubsystem.h"
#include "RacingTrackside.h"
#include "Components/SceneComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/GameInstance.h"
#include "Engine/StaticMesh.h"
#include "EngineUtils.h"
#include "Misc/Paths.h"

namespace
{
	/** Vecteur ISO 8855 (m) vers le repère d'Unreal (cm), même convention que les poses publiées : (1, 2, 3) m -> (100, -200, 300) cm, sans translation. */
	FVector EngineVector(const rg_vec3& Iso) { return FVector(Iso.x, -Iso.y, Iso.z) * 100.0; }

	/** Maillage importé (tools/unreal/rg_trackside_import.py, lacet 90 - yaw) : repère du maillage tourné de 90 degrés sur le repère du corps. */
	FQuat ImportedMeshCorrection() { return FQuat(FVector::UpVector, UE_HALF_PI); }

	/** Rangs cités par le tableau « indices » d'une liaison replace : couples (premier, nombre), lus sans interpréter le reste du texte. */
	void ReplaceIndices(const FString& Json, TArray<int32>& Out)
	{
		const int32 Key = Json.Find(TEXT("\"indices\""));
		if (Key == INDEX_NONE) return;
		int32 Depth = 0;
		TArray<int64> Numbers;
		for (int32 i = Json.Find(TEXT("["), ESearchCase::CaseSensitive, ESearchDir::FromStart, Key); i != INDEX_NONE && i < Json.Len(); ++i)
		{
			const TCHAR C = Json[i];
			if (C == TCHAR('[')) ++Depth;
			else if (C == TCHAR(']') && --Depth == 0) break;
			else if (FChar::IsDigit(C))
			{
				int64 Value = 0;
				for (; i < Json.Len() && FChar::IsDigit(Json[i]); ++i) Value = Value * 10 + (Json[i] - TCHAR('0'));
				Numbers.Add(Value);
				--i;
			}
		}
		for (int32 n = 0; n + 1 < Numbers.Num(); n += 2)
			for (int64 r = Numbers[n]; r < Numbers[n] + Numbers[n + 1]; ++r) Out.Add(int32(r));
	}
}

ARacingTracksideMotion::ARacingTracksideMotion()
{
	PrimaryActorTick.bCanEverTick = true;
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	SetRootComponent(Root);
}

UStaticMeshComponent* ARacingTracksideMotion::AddMesh(UStaticMesh* Mesh, const FString& Name)
{
	UStaticMeshComponent* Component = NewObject<UStaticMeshComponent>(this, FName(*Name));
	Component->SetMobility(EComponentMobility::Movable);
	Component->SetStaticMesh(Mesh);
	Component->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Component->SetupAttachment(GetRootComponent());
	Component->SetUsingAbsoluteLocation(true);
	Component->SetUsingAbsoluteRotation(true);
	Component->SetUsingAbsoluteScale(true);
	Component->SetVisibility(false);
	Component->RegisterComponent();
	Components.Add(Component);
	return Component;
}

bool ARacingTracksideMotion::Build(TConstArrayView<rg_trackside_binding> Bindings)
{
	TArray<ARacingTrackside*> Placed;
	for (TActorIterator<ARacingTrackside> It(GetWorld()); It; ++It) Placed.Add(*It);
	UStaticMesh* Cube = LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube"));   // 100 cm, centré
	for (int32 b = 0; b < Bindings.Num(); ++b)
	{
		const rg_trackside_binding& Binding = Bindings[b];
		if (Binding.family != 2) continue;
		FMover Mover;
		Mover.Binding = int32(Binding.binding_index);
		Mover.Parent = Binding.parent_index;
		if (Binding.parent_index >= 0)
		{
			if (!Cube) continue;
			const FVector Size = FVector(Binding.half_size_m.x, Binding.half_size_m.y, Binding.half_size_m.z) * 2.0;   // m -> échelle du cube de 1 m
			Mover.Mesh = AddMesh(Cube, FString::Printf(TEXT("TracksidePiece_%d"), Mover.Binding));
			Mover.Local = FTransform(FQuat::Identity, FVector::ZeroVector, Size);
			Movers.Add(Mover);
			continue;
		}
		UStaticMesh* Mesh = nullptr;
		FTransform Source;
		for (int32 k = 0; k < Binding.visual_count && Binding.visual_keys; ++k)
		{
			const FString Key = UTF8_TO_TCHAR(Binding.visual_keys[k] ? Binding.visual_keys[k] : "");
			const int32 FileEnd = Key.Find(TEXT("#"));
			const int32 ModeEnd = FileEnd == INDEX_NONE ? INDEX_NONE : Key.Find(TEXT("#"), ESearchCase::CaseSensitive, ESearchDir::FromStart, FileEnd + 1);
			if (ModeEnd == INDEX_NONE || Key.Mid(FileEnd + 1, ModeEnd - FileEnd - 1) != TEXT("replace")) continue;
			const FString File = FPaths::GetCleanFilename(Key.Left(FileEnd));
			TArray<int32> Ranks;
			ReplaceIndices(Key.Mid(ModeEnd + 1), Ranks);
			for (int32 Rank : Ranks)
				for (ARacingTrackside* Actor : Placed)
				{
					UStaticMesh* Found = nullptr;
					FTransform World;
					if (!Actor->DetachSource(FString::Printf(TEXT("%s#%d"), *File, Rank), Found, World)) continue;
					if (!Mesh) { Mesh = Found; Source = World; }
					break;
				}
		}
		if (!Mesh)
		{
			UE_LOG(LogRacingHost, Warning, TEXT("Bord de piste : mobile %d sans instance posee citee par ses liaisons replace (visuel non porte)."), Mover.Binding);
			continue;
		}
		Mover.Mesh = AddMesh(Mesh, FString::Printf(TEXT("TracksideMobile_%d"), Mover.Binding));
		Mover.Local = FTransform(ImportedMeshCorrection(), EngineVector(Binding.visual_origin_offset_m), Source.GetScale3D());
		Movers.Add(Mover);
	}
	UE_LOG(LogRacingHost, Log, TEXT("Bord de piste : %d objets mobiles et pieces suivis sur %d liaisons"), Movers.Num(), Bindings.Num());
	return true;
}

void ARacingTracksideMotion::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr;
	const URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	if (!Host || !Host->IsStarted()) return;
	if (!bBuilt) bBuilt = Build(Host->GetTracksideBindings());
	if (Movers.IsEmpty()) { SetActorTickEnabled(false); return; }
	const bool bOn = ARacingTrackside::EffectOn();
	if (bOn != bShown) { bShown = bOn; SetActorHiddenInGame(!bOn); }
	const TArray<rg_trackside_object>& Poses = Host->GetTracksideObjectPoses();
	PoseOfBinding.Init(INDEX_NONE, Host->GetTracksideBindings().Num());
	for (int32 i = 0; i < Poses.Num(); ++i)
		if (PoseOfBinding.IsValidIndex(int32(Poses[i].binding_index))) PoseOfBinding[int32(Poses[i].binding_index)] = i;
	for (const FMover& Mover : Movers)
	{
		const int32 Own = PoseOfBinding.IsValidIndex(Mover.Binding) ? PoseOfBinding[Mover.Binding] : INDEX_NONE;
		if (Own == INDEX_NONE) { Mover.Mesh->SetVisibility(false); continue; }
		const rg_trackside_object& State = Poses[Own];
		const int32 Parent = Mover.Parent >= 0 && PoseOfBinding.IsValidIndex(Mover.Parent) ? PoseOfBinding[Mover.Parent] : INDEX_NONE;
		const bool bVisible = (State.flags & 1) != 0 && (Mover.Parent < 0 || (Parent != INDEX_NONE && (Poses[Parent].flags & 4) != 0));
		Mover.Mesh->SetVisibility(bVisible);
		if (!bVisible) continue;
		const rg_quat& R = State.pose.rotation;
		const FTransform Pose(FQuat(R.x, R.y, R.z, R.w).GetNormalized(), FVector(State.pose.position.x, State.pose.position.y, State.pose.position.z));
		Mover.Mesh->SetWorldTransform(Mover.Local * Pose, false, nullptr, ETeleportType::TeleportPhysics);
	}
}
