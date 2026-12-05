#include "RacingTscn.h"
#include "Misc/FileHelper.h"

namespace
{
	/** Attribut « nom="valeur" » d'une ligne [node ...]. */
	bool Attribute(const FString& Line, const TCHAR* Name, FString& Value)
	{
		const int32 At = Line.Find(Name, ESearchCase::CaseSensitive);
		if (At == INDEX_NONE) return false;
		const int32 Start = At + FCString::Strlen(Name);
		const int32 End = Line.Find(TEXT("\""), ESearchCase::CaseSensitive, ESearchDir::FromStart, Start);
		if (End == INDEX_NONE) return false;
		Value = Line.Mid(Start, End - Start);
		return true;
	}

	TArray<double> Numbers(const FString& Line)
	{
		TArray<double> Values;
		int32 Open = INDEX_NONE, Close = INDEX_NONE;
		if (Line.FindChar(TEXT('('), Open) && Line.FindLastChar(TEXT(')'), Close) && Close > Open)
		{
			TArray<FString> Parts;
			Line.Mid(Open + 1, Close - Open - 1).ParseIntoArray(Parts, TEXT(","));
			for (const FString& Part : Parts) Values.Add(FCString::Atod(*Part.TrimStartAndEnd()));
		}
		return Values;
	}
}

bool RacingTscn::Read(const FString& Path, FScene& Out)
{
	FString Text;
	if (!FFileHelper::LoadFileToString(Text, *Path)) return false;
	TArray<FString> Lines;
	Text.ParseIntoArrayLines(Lines);
	FString Current;   // chemin du nœud courant ; vide pour la racine et les autres sections
	bool bRoot = false;
	for (const FString& Raw : Lines)
	{
		const FString Line = Raw.TrimStartAndEnd();
		if (Line.StartsWith(TEXT("[")))
		{
			FString Name, Parent;
			const bool bNode = Line.StartsWith(TEXT("[node ")) && Attribute(Line, TEXT(" name=\""), Name);
			const bool bHasParent = bNode && Attribute(Line, TEXT(" parent=\""), Parent);
			bRoot = bNode && !bHasParent;
			Current = !bHasParent ? FString() : Parent == TEXT(".") ? Name : Parent + TEXT("/") + Name;
			if (!Current.IsEmpty()) Out.Nodes.Add(Current, FXform());
			continue;
		}
		const TArray<double> V = Numbers(Line);
		if (bRoot && Line.StartsWith(TEXT("target_dimensions_meters")) && V.Num() == 3) Out.Dimensions = FVector(V[0], V[1], V[2]);
		if (bRoot && Line.StartsWith(TEXT("steering_wheel_group_path"))) Attribute(Line, TEXT("NodePath(\""), Out.SteeringWheelGroup);
		if (Current.IsEmpty()) continue;
		FXform& Node = Out.Nodes[Current];
		if (Line.StartsWith(TEXT("position = Vector3(")) && V.Num() == 3)
		{
			Node.O = FVector(V[0], V[1], V[2]);
			Node.bPlaced = true;
		}
		else if (Line.StartsWith(TEXT("transform = Transform3D(")) && V.Num() == 12)
		{
			// Godot écrit la base ligne par ligne : les images des axes sont les colonnes.
			Node.X = FVector(V[0], V[3], V[6]);
			Node.Y = FVector(V[1], V[4], V[7]);
			Node.Z = FVector(V[2], V[5], V[8]);
			Node.O = FVector(V[9], V[10], V[11]);
			Node.bPlaced = true;
		}
	}
	return Out.Dimensions.Z > 0.0;
}
