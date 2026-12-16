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

	/** Couleur RVB linéaire publiée par le cœur (clé color) ; absente, la valeur reste inchangée. */
	void ReadLinear(const TSharedPtr<FJsonObject>& Object, const TCHAR* Field, FLinearColor& Out)
	{
		FVector Value;
		if (ReadVector(Object, Field, Value)) Out = FLinearColor(static_cast<float>(Value.X), static_cast<float>(Value.Y), static_cast<float>(Value.Z));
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
			ReadLinear(*Part, TEXT("color"), Out.Color);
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
	if (Root->TryGetObjectField(TEXT("liveries"), Block))
	{
		Out.Liveries.bValid = (*Block)->TryGetStringField(TEXT("material"), Out.Liveries.Material) && (*Block)->TryGetStringField(TEXT("default"), Out.Liveries.Default);
		const TArray<TSharedPtr<FJsonValue>>* Items = nullptr;
		if ((*Block)->TryGetArrayField(TEXT("items"), Items))
			for (const TSharedPtr<FJsonValue>& Value : *Items)
			{
				const TSharedPtr<FJsonObject>* Item = nullptr;
				FString Id;
				if (Value->TryGetObject(Item) && (*Item)->TryGetStringField(TEXT("id"), Id)) Out.Liveries.Ids.Add(Id);
			}
	}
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

namespace
{
	float StageNumber(const TSharedPtr<FJsonObject>& Object, const TCHAR* Field, float Default)
	{
		double Value = 0.0;
		return Object->TryGetNumberField(Field, Value) ? static_cast<float>(Value) : Default;
	}

	/** Mètres ISO 8855 (x avant, y gauche, z haut) -> repère du moteur (x, -y, z), échelle appliquée. */
	FVector IsoToEngine(const FVector& Iso, double Scale) { return FVector(Iso.X, -Iso.Y, Iso.Z) * Scale; }
}

bool RacingStageScene::ParseRenderLook(const FString& Json, FRenderLook& Out)
{
	Out = FRenderLook();
	TSharedPtr<FJsonObject> Root;
	if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json), Root) || !Root.IsValid()) return false;
	const TSharedPtr<FJsonObject>* Look = nullptr;
	const TSharedPtr<FJsonObject>* Render = nullptr;
	const TSharedPtr<FJsonObject>* Block = nullptr;
	if (!Root->TryGetObjectField(TEXT("look"), Look) || !(*Look)->TryGetObjectField(TEXT("render"), Render)
		|| !(*Render)->TryGetObjectField(TEXT("unreal"), Block)) return true;
	Out.ExposureEv = StageNumber(*Block, TEXT("exposureEv"), Out.ExposureEv);
	Out.SkyLuminance = StageNumber(*Block, TEXT("skyLuminance"), Out.SkyLuminance);
	Out.ToneSlope = StageNumber(*Block, TEXT("toneSlope"), Out.ToneSlope);
	Out.ToneToe = StageNumber(*Block, TEXT("toneToe"), Out.ToneToe);
	Out.Contrast = StageNumber(*Block, TEXT("contrast"), Out.Contrast);
	Out.ShadowContrast = StageNumber(*Block, TEXT("shadowContrast"), Out.ShadowContrast);
	Out.Vignette = StageNumber(*Block, TEXT("vignette"), Out.Vignette);
	return true;
}

bool RacingStageScene::ParseNightLights(const FString& Json, FNightLights& Out)
{
	Out = FNightLights();
	TSharedPtr<FJsonObject> Root;
	if (!FJsonSerializer::Deserialize(TJsonReaderFactory<>::Create(Json), Root) || !Root.IsValid()) return false;
	const TSharedPtr<FJsonObject>* Night = nullptr;
	if (!Root->TryGetObjectField(TEXT("nightLights"), Night)) return true;
	const TArray<TSharedPtr<FJsonValue>>* Items = nullptr;
	if ((*Night)->TryGetArrayField(TEXT("lights"), Items))
		for (const TSharedPtr<FJsonValue>& Value : *Items)
		{
			const TSharedPtr<FJsonObject>* Item = nullptr;
			FVector Position;
			if (!Value->TryGetObject(Item) || !ReadVector(*Item, TEXT("position"), Position)) continue;
			FNightLight Light;
			Light.PositionCm = IsoToEngine(Position, 100.0);
			FVector Direction;
			if (ReadVector(*Item, TEXT("direction"), Direction)) Light.Direction = IsoToEngine(Direction, 1.0);
			FString Kind;
			(*Item)->TryGetStringField(TEXT("kind"), Kind);
			Light.bPoint = Kind.Equals(TEXT("Point"), ESearchCase::IgnoreCase);
			Light.Candela = StageNumber(*Item, TEXT("candela"), 0.f);
			Light.OuterConeDeg = StageNumber(*Item, TEXT("outerConeDeg"), 60.f);
			ReadLinear(*Item, TEXT("color"), Light.Color);
			Light.RangeCm = 100.f * StageNumber(*Item, TEXT("rangeMeters"), 60.f);
			(*Item)->TryGetBoolField(TEXT("castsShadows"), Light.bCastsShadows);
			Out.Lights.Add(Light);
		}
	if ((*Night)->TryGetArrayField(TEXT("fixtures"), Items))
		for (const TSharedPtr<FJsonValue>& Value : *Items)
		{
			const TSharedPtr<FJsonObject>* Item = nullptr;
			FVector Position;
			if (!Value->TryGetObject(Item) || !ReadVector(*Item, TEXT("position"), Position)) continue;
			FNightFixture Fixture;
			Fixture.PositionCm = IsoToEngine(Position, 100.0);
			Fixture.SizeXCm = 100.f * StageNumber(*Item, TEXT("sizeXMeters"), 0.6f);
			Fixture.SizeYCm = 100.f * StageNumber(*Item, TEXT("sizeYMeters"), 0.3f);
			Fixture.Nits = StageNumber(*Item, TEXT("luminanceNits"), 0.f);
			ReadLinear(*Item, TEXT("color"), Fixture.Color);
			Out.Fixtures.Add(Fixture);
		}
	if ((*Night)->TryGetArrayField(TEXT("emissiveMaterials"), Items))
		for (const TSharedPtr<FJsonValue>& Value : *Items)
		{
			const TSharedPtr<FJsonObject>* Item = nullptr;
			if (!Value->TryGetObject(Item)) continue;
			FNightEmissive Entry;
			ReadStrings(*Item, TEXT("assets"), Entry.Assets);
			Entry.Nits = StageNumber(*Item, TEXT("luminanceNits"), 0.f);
			ReadLinear(*Item, TEXT("color"), Entry.Color);
			Entry.LitFraction = StageNumber(*Item, TEXT("litFraction"), 1.f);
			Out.Emissive.Add(Entry);
		}
	return true;
}
