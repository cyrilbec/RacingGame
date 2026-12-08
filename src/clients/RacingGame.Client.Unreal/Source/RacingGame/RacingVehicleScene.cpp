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

	void ReadStrings(const TSharedPtr<FJsonObject>& Object, const TCHAR* Field, TArray<FString>& Out)
	{
		const TArray<TSharedPtr<FJsonValue>>* Values = nullptr;
		if (!Object->TryGetArrayField(Field, Values)) return;
		for (const TSharedPtr<FJsonValue>& Value : *Values) Out.Add(Value->AsString());
	}

	void ReadLamps(const TSharedPtr<FJsonObject>& Root, RacingVehicleScene::FLamps& Out)
	{
		const TSharedPtr<FJsonObject>* Block = nullptr;
		if (!Root->TryGetObjectField(TEXT("lamps"), Block)) return;
		Out.bValid = true;
		double Number = 0.0;
		if ((*Block)->TryGetNumberField(TEXT("dashboardNightDim"), Number)) Out.DashboardNightDim = static_cast<float>(Number);
		const TSharedPtr<FJsonObject>* Part = nullptr;
		if ((*Block)->TryGetObjectField(TEXT("headlights"), Part))
		{
			const TArray<TSharedPtr<FJsonValue>>* Anchors = nullptr;
			if ((*Part)->TryGetArrayField(TEXT("anchors"), Anchors))
				for (const TSharedPtr<FJsonValue>& Anchor : *Anchors)
				{
					const TSharedPtr<FJsonObject>* Item = nullptr;
					FVector Position;
					if (Anchor->TryGetObject(Item) && ReadVector(*Item, TEXT("position"), Position)) Out.HeadAnchorsIso.Add(Position);
				}
			auto Read = [&](const TCHAR* Field, float& Target) { if ((*Part)->TryGetNumberField(Field, Number)) Target = static_cast<float>(Number); };
			Read(TEXT("candela"), Out.Candela);
			Read(TEXT("innerConeDeg"), Out.InnerConeDeg);
			Read(TEXT("outerConeDeg"), Out.OuterConeDeg);
			Read(TEXT("pitchDownDeg"), Out.PitchDownDeg);
			Read(TEXT("colorK"), Out.ColorK);
			ReadStrings(*Part, TEXT("lens"), Out.HeadLens);
		}
		if ((*Block)->TryGetObjectField(TEXT("tail"), Part))
		{
			ReadStrings(*Part, TEXT("lens"), Out.TailLens);
			if ((*Part)->TryGetNumberField(TEXT("luminanceNits"), Number)) Out.TailNits = static_cast<float>(Number);
			if ((*Part)->TryGetNumberField(TEXT("brakeLuminanceNits"), Number)) Out.BrakeNits = static_cast<float>(Number);
			FVector Color;
			if (ReadVector(*Part, TEXT("color"), Color)) Out.TailColor = FLinearColor::FromSRGBColor(FColor(
				static_cast<uint8>(FMath::RoundToInt(FMath::Clamp(Color.X, 0.0, 1.0) * 255.0)), static_cast<uint8>(FMath::RoundToInt(FMath::Clamp(Color.Y, 0.0, 1.0) * 255.0)),
				static_cast<uint8>(FMath::RoundToInt(FMath::Clamp(Color.Z, 0.0, 1.0) * 255.0))));
		}
		if ((*Block)->TryGetObjectField(TEXT("rain"), Part))
		{
			ReadStrings(*Part, TEXT("lens"), Out.RainLens);
			if ((*Part)->TryGetNumberField(TEXT("luminanceNits"), Number)) Out.RainNits = static_cast<float>(Number);
		}
	}
}

bool RacingVehicleScene::Parse(const FString& Json, FScene& Out)
{
	TSharedPtr<FJsonObject> Root;
	if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json), Root) || !Root.IsValid()) return false;
	Out = FScene();
	ReadVector(Root, TEXT("targetDimensions"), Out.Dimensions);
	Root->TryGetStringField(TEXT("steeringWheelGroup"), Out.SteeringWheelGroup);
	ReadLamps(Root, Out.Lamps);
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
