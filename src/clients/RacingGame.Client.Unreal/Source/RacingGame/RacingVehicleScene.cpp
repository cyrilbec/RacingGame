#include "RacingGameStrict.h"
#include "RacingVehicleScene.h"
#include "Dom/JsonObject.h"
#include "Serialization/JsonReader.h"
#include "Serialization/JsonSerializer.h"

namespace
{
	bool ReadVector(const TSharedPtr<FJsonObject>& Object, const TCHAR* Field, FVector& Out)
	{
		const TArray<TSharedPtr<FJsonValue>>* Values = nullptr;
		if (!Object->TryGetArrayField(Field, Values) || Values->Num() != 3) return false;
		Out = FVector((*Values)[0]->AsNumber(), (*Values)[1]->AsNumber(), (*Values)[2]->AsNumber());
		return true;
	}
}

bool RacingVehicleScene::Parse(const FString& Json, FScene& Out)
{
	TSharedPtr<FJsonObject> Root;
	if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json), Root) || !Root.IsValid()) return false;
	Out = FScene();
	ReadVector(Root, TEXT("targetDimensions"), Out.Dimensions);
	Root->TryGetStringField(TEXT("steeringWheelGroup"), Out.SteeringWheelGroup);
	const TSharedPtr<FJsonObject>* Block = nullptr;
	if (Root->TryGetObjectField(TEXT("keychain"), Block))
	{
		(*Block)->TryGetBoolField(TEXT("enabled"), Out.bKeychain);
		(*Block)->TryGetStringField(TEXT("model"), Out.KeychainModel);
	}
	if (Root->TryGetObjectField(TEXT("tireDeformation"), Block))
	{
		(*Block)->TryGetBoolField(TEXT("enabled"), Out.bTireDeformation);
		const TSharedPtr<FJsonObject>* Tires = nullptr;
		if ((*Block)->TryGetObjectField(TEXT("tireMeshes"), Tires))
		{
			static const TCHAR* Fields[4] = { TEXT("frontLeft"), TEXT("frontRight"), TEXT("rearLeft"), TEXT("rearRight") };
			for (int32 i = 0; i < 4; ++i) (*Tires)->TryGetStringField(Fields[i], Out.TireMeshes[i]);
		}
	}
	const TArray<TSharedPtr<FJsonValue>>* Nodes = nullptr;
	if (Root->TryGetArrayField(TEXT("nodes"), Nodes))
	{
		for (const TSharedPtr<FJsonValue>& Value : *Nodes)
		{
			const TSharedPtr<FJsonObject>* Item = nullptr;
			FString Path;
			if (!Value->TryGetObject(Item) || !(*Item)->TryGetStringField(TEXT("path"), Path)) continue;
			FXform Node;
			(*Item)->TryGetBoolField(TEXT("placed"), Node.bPlaced);
			ReadVector(*Item, TEXT("x"), Node.X);
			ReadVector(*Item, TEXT("y"), Node.Y);
			ReadVector(*Item, TEXT("z"), Node.Z);
			ReadVector(*Item, TEXT("origin"), Node.O);
			Out.Nodes.Add(Path, Node);
		}
	}
	return Out.Dimensions.Z > 0.0;
}
