#pragma once

#include "CoreMinimal.h"

/**
 * Description de scène du véhicule (JSON de rg_content_describe_vehicle, une lecture par véhicule) : le seul lecteur des
 * données de la scène du modèle du client (ancrages de la voiture, balais). Repère Godot du parent du nœud, mètres, sans conversion.
 */
namespace RacingVehicleScene
{
	/** Transformation locale d'un nœud : images des axes X, Y, Z et origine (colonnes de Transform3D). */
	struct FXform
	{
		FVector X = FVector(1.0, 0.0, 0.0), Y = FVector(0.0, 1.0, 0.0), Z = FVector(0.0, 0.0, 1.0), O = FVector::ZeroVector;
		bool bPlaced = false;   // une ligne position ou transform existe dans la scène du modèle

		FVector Linear(const FVector& V) const { return X * V.X + Y * V.Y + Z * V.Z; }
	};

	/** Bloc lamps de la description du véhicule (contrat-feux-voitures.md) : ancres en mètres ISO du modèle, nits, candela. Sans bloc, bValid faux. */
	struct FLamps
	{
		bool bValid = false;
		TArray<FVector> HeadAnchorsIso;
		float Candela = 0.f, InnerConeDeg = 8.f, OuterConeDeg = 28.f, PitchDownDeg = 1.f;
		FLinearColor Color = FLinearColor::White; // publiée par le cœur (RVB linéaire, clé color)
		TArray<FString> HeadLens;
		TArray<FString> TailLens;
		float TailNits = 0.f, BrakeNits = 0.f;
		FLinearColor TailColor = FLinearColor(1.f, 0.05f, 0.02f);
		TArray<FString> RainLens;
		float RainNits = 0.f;
		float DashboardNightDim = 1.f;
	};

	/** Bloc liveries de la description du véhicule : matériau dont la texture de base est remplacée, livrée du modèle et identifiants proposés. Sans bloc, bValid faux. */
	struct FLiveries
	{
		bool bValid = false;
		FString Material;      // nom du matériau glTF (instance importée du même nom)
		FString Default;       // livrée du modèle : sa texture est déjà posée par l'import
		TArray<FString> Ids;   // identifiants du catalogue ; texture importée : /Game/Imported/Vehicles/<véhicule>/Liveries/<identifiant>
	};

	struct FScene
	{
		FLamps Lamps;
		FLiveries Liveries;
		FVector Dimensions = FVector::ZeroVector;   // targetDimensions : largeur, hauteur, longueur
		FString SteeringWheelGroup;                 // steeringWheelGroup ; vide sans volant à rattacher
		TMap<FString, FXform> Nodes;                // par chemin sous la racine (« DriverEye », « Asset/Body/WiperPivot »)
		bool bKeychain = false;                     // keychain.enabled (peluche du rétroviseur)
		FString KeychainModel;                      // keychain.model : GLB relatif au dossier de la voiture
		bool bTireDeformation = false;              // tireDeformation.enabled
		FString TireMeshes[4];                      // tireDeformation.tireMeshes : avant gauche, avant droit, arrière gauche, arrière droit (relatifs au groupe de roue)

		/** Position déclarée d'un nœud ; nul si le nœud est absent ou sans position. */
		const FVector* Position(const FString& Path) const
		{
			const FXform* Found = Nodes.Find(Path);
			return Found && Found->bPlaced ? &Found->O : nullptr;
		}

		/** Pivot du marqueur « Keychain » (ou « Asset/Keychain ») dans le repère Godot de la racine du modèle, mètres, parent d'un niveau compris ; faux si absent. */
		bool KeychainPivot(FVector& Out) const
		{
			for (const TCHAR* Path : { TEXT("Keychain"), TEXT("Asset/Keychain") })
			{
				const FXform* Marker = Nodes.Find(Path);
				if (!Marker) continue;
				Out = Marker->O;
				FString Parent, Leaf;
				if (FString(Path).Split(TEXT("/"), &Parent, &Leaf))
					if (const FXform* Group = Nodes.Find(Parent)) Out = Group->O + Group->Linear(Marker->O);
				return true;
			}
			return false;
		}
	};

	/** Analyse le JSON de la description. Faux si le JSON est illisible ou sans dimensions. */
	bool Parse(const FString& Json, FScene& Out);
}

/**
 * Éclairage de nuit d'une spéciale (bloc nightLights du JSON de rg_content_describe_stage, plan 89, contrat-eclairage-circuits.md) : l'hôte le publie,
 * le client n'ouvre aucun fichier de circuit. Positions converties en cm du moteur (ISO x, y, z m -> 100 * (x, -y, z)), directions unitaires.
 * Même lecteur de texte publié par l'hôte que RacingVehicleScene (seul fichier admis par la frontière avec lui).
 */
namespace RacingStageScene
{
	struct FNightLight
	{
		bool bPoint = false;                      // kind « Point » ; sinon projecteur
		FVector PositionCm = FVector::ZeroVector;
		FVector Direction = FVector(0.0, 0.0, -1.0);
		float Candela = 0.f, OuterConeDeg = 60.f, RangeCm = 6000.f;
		FLinearColor Color = FLinearColor::White;
		bool bCastsShadows = false;
	};

	struct FNightFixture
	{
		FVector PositionCm = FVector::ZeroVector;
		float SizeXCm = 60.f, SizeYCm = 30.f, Nits = 0.f;
		FLinearColor Color = FLinearColor::White;
	};

	/** Matériaux émissifs : noms d'asset déjà résolus par l'hôte (aucune expression à évaluer), part allumée comprise. */
	struct FNightEmissive
	{
		TArray<FString> Assets;
		float Nits = 0.f, LitFraction = 1.f;
		FLinearColor Color = FLinearColor::White;
	};

	struct FNightLights
	{
		TArray<FNightLight> Lights;
		TArray<FNightFixture> Fixtures;
		TArray<FNightEmissive> Emissive;
	};

	/** Analyse le JSON de la description d'une spéciale. Faux si le JSON est illisible ; sans bloc nightLights, rend vrai avec des listes vides. */
	bool ParseNightLights(const FString& Json, FNightLights& Out);

	/**
	 * Réglages d'image de la spéciale pour Unreal (look.render.unreal du JSON de description, unités du moteur) : compensation d'exposition (EV),
	 * facteur de luminance du ciel, pente et pied de la courbe de tons, contraste d'étalonnage, contraste local des ombres, intensité du vignettage.
	 * Les valeurs par défaut sont celles du client : une clé absente les laisse.
	 */
	struct FRenderLook
	{
		float ExposureEv = 0.f, SkyLuminance = 2.5f, ToneSlope = 0.80f, ToneToe = 0.40f, Contrast = 1.f, ShadowContrast = 0.65f, Vignette = 0.12f;
	};

	/** Lit look.render.unreal ; sans ce bloc, Out garde ses valeurs par défaut et le résultat est vrai. Faux si le JSON est illisible. */
	bool ParseRenderLook(const FString& Json, FRenderLook& Out);
}
