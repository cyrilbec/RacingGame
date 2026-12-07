#include "RacingGameStrict.h"
#include "RacingCarModel.h"
#include "RacingHostSettings.h"
#include "Components/SkeletalMeshComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Dom/JsonObject.h"
#include "Engine/SkeletalMesh.h"
#include "Engine/StaticMesh.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

namespace RacingCarModel
{
	namespace
	{
		FVector ReadVec(const TArray<TSharedPtr<FJsonValue>>& A)
		{
			return A.Num() >= 3 ? FVector(A[0]->AsNumber(), A[1]->AsNumber(), A[2]->AsNumber()) : FVector::ZeroVector;
		}
	}

	FString NodesPath(const FString& VehicleId)
	{
		return FPaths::Combine(FPaths::ProjectContentDir(), TEXT("Imported/Vehicles"), VehicleId, TEXT("nodes.json"));
	}

	bool LoadNodes(const FString& VehicleId, FNodeMap& Out, TArray<FString>& Order)
	{
		const FString Path = NodesPath(VehicleId);
		FString Text;
		if (!FFileHelper::LoadFileToString(Text, *Path))
		{
			UE_LOG(LogRacingHost, Error, TEXT("nodes.json introuvable : %s (lancer tools/unreal/import-content.ps1)"), *Path);
			return false;
		}
		TSharedPtr<FJsonObject> Root;
		if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Text), Root) || !Root.IsValid())
		{
			UE_LOG(LogRacingHost, Error, TEXT("nodes.json illisible : %s"), *Path);
			return false;
		}
		const TArray<TSharedPtr<FJsonValue>>* Nodes = nullptr;
		if (!Root->TryGetArrayField(TEXT("nodes"), Nodes)) return false;
		for (const TSharedPtr<FJsonValue>& Value : *Nodes)
		{
			const TSharedPtr<FJsonObject> Obj = Value->AsObject();
			if (!Obj.IsValid()) continue;
			FNodeEntry Entry;
			Obj->TryGetStringField(TEXT("parent"), Entry.Parent);
			Obj->TryGetStringField(TEXT("mesh"), Entry.MeshPath);
			FString Kind;
			Entry.bSkeletal = Obj->TryGetStringField(TEXT("kind"), Kind) && Kind == TEXT("skeletal");
			const TArray<TSharedPtr<FJsonValue>>* T = nullptr;
			const TArray<TSharedPtr<FJsonValue>>* R = nullptr;
			const TArray<TSharedPtr<FJsonValue>>* S = nullptr;
			FVector Translation = FVector::ZeroVector, Scale = FVector::OneVector;
			FQuat Rotation = FQuat::Identity;
			if (Obj->TryGetArrayField(TEXT("translation"), T)) Translation = ReadVec(*T);
			if (Obj->TryGetArrayField(TEXT("scale"), S)) Scale = ReadVec(*S);
			if (Obj->TryGetArrayField(TEXT("rotation"), R) && R->Num() >= 4)
			{
				Rotation = FQuat((*R)[0]->AsNumber(), (*R)[1]->AsNumber(), (*R)[2]->AsNumber(), (*R)[3]->AsNumber());
				Rotation.Normalize();
			}
			Entry.Local = FTransform(Rotation, Translation, Scale);
			const FString Name = Obj->GetStringField(TEXT("name"));
			Out[Key(Name)] = Entry;
			Order.Add(Name);
		}
		return !Out.empty();
	}

	bool MeshBox(const FNodeEntry& Entry, FBox& Out)
	{
		if (Entry.MeshPath.IsEmpty()) return false;
		if (Entry.bSkeletal)
		{
			const USkeletalMesh* Mesh = LoadObject<USkeletalMesh>(nullptr, *Entry.MeshPath);
			if (Mesh) Out = Mesh->GetImportedBounds().GetBox();
			return Mesh != nullptr;
		}
		const UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, *Entry.MeshPath);
		if (Mesh) Out = Mesh->GetBoundingBox();
		return Mesh != nullptr;
	}

	bool ComponentMeshBox(const USceneComponent* Component, FBox& Out)
	{
		if (const UStaticMeshComponent* Static = Cast<UStaticMeshComponent>(Component))
		{
			if (!Static->GetStaticMesh()) return false;
			Out = Static->GetStaticMesh()->GetBoundingBox();
			return true;
		}
		const USkeletalMeshComponent* Skeletal = Cast<USkeletalMeshComponent>(Component);
		if (!Skeletal || !Skeletal->GetSkeletalMeshAsset()) return false;
		Out = Skeletal->GetSkeletalMeshAsset()->GetImportedBounds().GetBox();
		return true;
	}

	UMeshComponent* NewMeshComponent(UObject* Owner, const FNodeEntry& Entry, FName Name)
	{
		if (Entry.MeshPath.IsEmpty()) return nullptr;
		UMeshComponent* Component = nullptr;
		if (Entry.bSkeletal)
		{
			if (USkeletalMesh* Mesh = LoadObject<USkeletalMesh>(nullptr, *Entry.MeshPath))
			{
				USkeletalMeshComponent* Skeletal = NewObject<USkeletalMeshComponent>(Owner, Name);
				Skeletal->SetSkeletalMeshAsset(Mesh);
				Component = Skeletal;
			}
		}
		else if (UStaticMesh* Mesh = LoadObject<UStaticMesh>(nullptr, *Entry.MeshPath))
		{
			UStaticMeshComponent* Static = NewObject<UStaticMeshComponent>(Owner, Name);
			Static->SetStaticMesh(Mesh);
			Component = Static;
		}
		if (Component) Component->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		return Component;
	}

	FTransform ModelTransform(const FNodeMap& Nodes, const FString& Name, int32 Depth)
	{
		const auto Found = Nodes.find(Key(Name));
		if (Found == Nodes.end() || Depth > 64) return FTransform::Identity;
		const FNodeEntry& Entry = Found->second;
		return Entry.Parent.IsEmpty() ? Entry.Local : Entry.Local * ModelTransform(Nodes, Entry.Parent, Depth + 1);
	}
}
