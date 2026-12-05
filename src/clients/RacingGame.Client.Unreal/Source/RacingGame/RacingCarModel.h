#pragma once

#include "CoreMinimal.h"
#include <string>
#include <unordered_map>

class UMeshComponent;
class USceneComponent;

/** Lecture du manifeste nodes.json d'un véhicule importé (tools/unreal/import_content.py), commune au joueur et aux adversaires. */
namespace RacingCarModel
{
	struct FNodeEntry
	{
		FString Parent;          // vide = sans parent
		FTransform Local;        // transformation locale, repère Unreal (cm)
		FString MeshPath;        // vide = sans maillage
		bool bSkeletal = false;  // "kind": "skeletal" : maillage squelettique à cibles dmg_<zone>
		USceneComponent* Component = nullptr;
	};

	// Noms sensibles a la casse (Disc_LF et DISC_LF coexistent) : FString compare sans casse, donc cle std::string.
	using FNodeMap = std::unordered_map<std::string, FNodeEntry>;
	inline std::string Key(const FString& Name) { return std::string(TCHAR_TO_UTF8(*Name)); }

	/** Chemin de nodes.json du véhicule sous Content/Imported. */
	FString NodesPath(const FString& VehicleId);
	/** Faux (journalisé) si le manifeste manque ou est illisible. Order : noms dans l'ordre du fichier. */
	bool LoadNodes(const FString& VehicleId, FNodeMap& Out, TArray<FString>& Order);
	/** Transformation d'un nœud dans le repère du modèle (chaîne des parents de nodes.json). */
	FTransform ModelTransform(const FNodeMap& Nodes, const FString& Name, int32 Depth = 0);
	/** Boîte locale du maillage du nœud, des deux sortes ; faux sans maillage ou asset introuvable. Charge l'asset. */
	bool MeshBox(const FNodeEntry& Entry, FBox& Out);
	/** Boîte locale du maillage d'un composant, statique ou squelettique ; faux pour tout autre composant. */
	bool ComponentMeshBox(const USceneComponent* Component, FBox& Out);
	/** Composant de maillage du nœud (statique ou squelettique), sans collision ni attache ; nul si l'asset est introuvable. */
	UMeshComponent* NewMeshComponent(UObject* Owner, const FNodeEntry& Entry, FName Name);
}
