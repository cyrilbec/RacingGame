#include "RacingCarModel.h"
#include "RacingHostSettings.h"
#include "Dom/JsonObject.h"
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

	FTransform ModelTransform(const FNodeMap& Nodes, const FString& Name, int32 Depth)
	{
		const auto Found = Nodes.find(Key(Name));
		if (Found == Nodes.end() || Depth > 64) return FTransform::Identity;
		const FNodeEntry& Entry = Found->second;
		return Entry.Parent.IsEmpty() ? Entry.Local : Entry.Local * ModelTransform(Nodes, Entry.Parent, Depth + 1);
	}
}
