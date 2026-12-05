#pragma once

#include "CoreMinimal.h"

/** Lecture de model.tscn : le seul lecteur du client (ancrages de la voiture, balais). Repère Godot, mètres. */
namespace RacingTscn
{
	/** Transformation locale d'un nœud : images des axes X, Y, Z et origine (colonnes de Transform3D). */
	struct FXform
	{
		FVector X = FVector(1.0, 0.0, 0.0), Y = FVector(0.0, 1.0, 0.0), Z = FVector(0.0, 0.0, 1.0), O = FVector::ZeroVector;
		bool bPlaced = false;   // une ligne position ou transform a été lue

		FVector Linear(const FVector& V) const { return X * V.X + Y * V.Y + Z * V.Z; }
	};

	struct FScene
	{
		FVector Dimensions = FVector::ZeroVector;   // target_dimensions_meters de la racine : largeur, hauteur, longueur
		FString SteeringWheelGroup;                 // steering_wheel_group_path de la racine ; vide sans volant à rattacher
		TMap<FString, FXform> Nodes;                // par chemin sous la racine (« DriverEye », « Asset/Body/WiperPivot »)

		/** Position déclarée d'un nœud ; nul si le nœud est absent ou sans position. */
		const FVector* Position(const FString& Path) const
		{
			const FXform* Found = Nodes.Find(Path);
			return Found && Found->bPlaced ? &Found->O : nullptr;
		}
	};

	/** Faux si le fichier est illisible ou sans dimensions. */
	bool Read(const FString& Path, FScene& Out);
}
