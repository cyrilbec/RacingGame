#include "RacingGameStrict.h"
#include "RacingVegetation.h"
#include "RacingRenderQuality.h"
#include "RacingRender.h"

#include "RacingHostSubsystem.h"
#include "Components/HierarchicalInstancedStaticMeshComponent.h"
#include "Components/SceneComponent.h"
#include "Engine/GameInstance.h"
#include "Engine/StaticMesh.h"
#include "Engine/Texture2D.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Materials/Material.h"
#include "Materials/MaterialParameterCollection.h"
#include "Materials/MaterialParameterCollectionInstance.h"

ARacingVegetation::ARacingVegetation()
{
	USceneComponent* Root = CreateDefaultSubobject<USceneComponent>(TEXT("Racine"));
	Root->SetMobility(EComponentMobility::Static);
	SetRootComponent(Root);
	PrimaryActorTick.bCanEverTick = true;
	Applied.mode = 0;
	Applied.grass_green01 = 1.f;
}

namespace
{
	UHierarchicalInstancedStaticMeshComponent* MakeTrees(AActor* Owner, FName Name, UStaticMesh* Mesh, const TArray<FTransform>& Transforms)
	{
		UHierarchicalInstancedStaticMeshComponent* Trees = NewObject<UHierarchicalInstancedStaticMeshComponent>(Owner, Name, RF_Transactional);
		Trees->SetMobility(EComponentMobility::Static);
		Trees->SetStaticMesh(Mesh);
		Trees->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		// Pas d'imposteurs côté Unreal (Nanite) : WindImpostors sans objet. Distance du vent et ombres : ApplyWind, en jeu.
		Trees->SetupAttachment(Owner->GetRootComponent());
		Owner->AddInstanceComponent(Trees);
		Trees->RegisterComponent();
		Trees->AddInstances(Transforms, false, true);
		return Trees;
	}
}

int32 ARacingVegetation::AddSpecies(FName ComponentName, UStaticMesh* Mesh, const TArray<FTransform>& Transforms, FName Species, int32 Rank, UStaticMesh* BareMesh, UTexture2D* Palette, FLinearColor PaletteMid)
{
	if (!Mesh) return 0;
	FRacingTreeSpecies Entry;
	Entry.Species = Species;
	Entry.Rank = Rank;
	Entry.Palette = Palette;
	Entry.PaletteMid = PaletteMid;
	Entry.Leafy = MakeTrees(this, ComponentName, Mesh, Transforms);
	// Variante nue : second composant aux mêmes instances, masqué tant que le feuillage de l'essence reste au-dessus de 0,1.
	if (BareMesh && Rank >= 0)
	{
		Entry.Bare = MakeTrees(this, FName(*(ComponentName.ToString() + TEXT("_bare"))), BareMesh, Transforms);
		Entry.Bare->SetVisibility(false);
	}
	const int32 Count = Entry.Leafy->GetInstanceCount();
	Entries.Add(MoveTemp(Entry));
	return Count;
}

void ARacingVegetation::Tick(float DeltaSeconds)
{
	Super::Tick(DeltaSeconds);
	if (Entries.IsEmpty()) return;
	ApplyWind();
	UWorld* World = GetWorld();
	UGameInstance* GI = World ? World->GetGameInstance() : nullptr;
	const URacingHostSubsystem* Host = GI ? GI->GetSubsystem<URacingHostSubsystem>() : nullptr;
	const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
	if (View && View->version != 0) ApplySeason(View->season);
}

void ARacingVegetation::ApplyWind()
{
	const int32 DistanceCm = RacingRender::TreeWindDistanceCm();
	const int32 Shadows = RacingRender::TreeShadowsAnimated() ? 1 : 0;
	if (DistanceCm == AppliedWindCm && Shadows == AppliedShadows) return;
	AppliedWindCm = DistanceCm;
	AppliedShadows = Shadows;
	for (FRacingTreeSpecies& Entry : Entries)
		for (UHierarchicalInstancedStaticMeshComponent* Trees : { Entry.Leafy.Get(), Entry.Bare.Get() })
		{
			if (!Trees) continue;
			Trees->SetWorldPositionOffsetDisableDistance(DistanceCm);
			// Rigid : le vent n'invalide plus le cache des ombres virtuelles.
			Trees->ShadowCacheInvalidationBehavior = Shadows ? EShadowCacheInvalidationBehavior::Auto : EShadowCacheInvalidationBehavior::Rigid;
			Trees->MarkRenderStateDirty();
		}
	UE_LOG(LogRacingRender, Log, TEXT("RG_VEGETATION vent_cm=%d ombres_animees=%d"), DistanceCm, Shadows);
}

void ARacingVegetation::ApplySeason(const rg_season_view& Season)
{
	const bool bOn = Season.mode != 0;
	// Une fois par jour local côté hôte : la vue ne change presque jamais, rien à faire entre deux changements.
	if (bApplied && FMemory::Memcmp(&Season, &Applied, sizeof(rg_season_view)) == 0) return;
	if (!bApplied && !bOn) { bApplied = true; Applied = Season; return; }   // mode 0 depuis le départ : rendu d'origine, aucun matériau touché
	bApplied = true;
	Applied = Season;
	for (FRacingTreeSpecies& Entry : Entries)
	{
		if (Entry.Rank < 0 || Entry.Rank >= 32 || !Entry.Leafy) continue;
		const float Leaf = bOn ? Season.leaf.items[Entry.Rank] / 255.f : 1.f;
		const float Autumn = bOn ? Season.autumn.items[Entry.Rank] / 255.f : 0.f;
		const float Flush = bOn ? Season.spring_flush.items[Entry.Rank] / 255.f : 0.f;
		const float Bloom = bOn ? Season.bloom.items[Entry.Rank] / 255.f : 0.f;
		const bool bBare = bOn && Entry.Bare && Leaf < 0.1f;
		Entry.Leafy->SetVisibility(!bBare);
		if (Entry.Bare) Entry.Bare->SetVisibility(bBare);
		// Instances dynamiques des matériaux de feuillage (M_RgFoliage), créées une fois ; absentes : rien à poser.
		if (bOn && Entry.Materials.IsEmpty())
			for (UHierarchicalInstancedStaticMeshComponent* Trees : { Entry.Leafy.Get(), Entry.Bare.Get() })
			{
				if (!Trees) continue;
				for (int32 Slot = 0; Slot < Trees->GetNumMaterials(); ++Slot)
				{
					UMaterialInterface* Source = Trees->GetMaterial(Slot);
					const UMaterial* Master = Source ? Source->GetMaterial() : nullptr;
					if (Master && Master->GetName() == TEXT("M_RgFoliage"))
						if (UMaterialInstanceDynamic* Dynamic = Trees->CreateDynamicMaterialInstance(Slot, Source)) Entry.Materials.Add(Dynamic);
				}
			}
		const bool bPalette = Autumn > 0.f && Entry.Palette;
		for (UMaterialInstanceDynamic* Material : Entry.Materials)
		{
			if (!Material) continue;
			Material->SetScalarParameterValue(TEXT("SeasonOn"), bOn ? 1.f : 0.f);
			Material->SetScalarParameterValue(TEXT("SeasonLeaf"), Leaf);
			Material->SetScalarParameterValue(TEXT("SeasonAutumn"), Autumn);
			Material->SetScalarParameterValue(TEXT("SeasonFlush"), Flush);
			// Floraison (plan 92) : poids du mélange atlas feuillu / atlas fleuri ; sans effet sur les essences sans SeasonBloomTexOn.
			Material->SetScalarParameterValue(TEXT("SeasonBloom"), Bloom);
			Material->SetScalarParameterValue(TEXT("SeasonPaletteOn"), bPalette ? 1.f : 0.f);
			if (bPalette) Material->SetTextureParameterValue(TEXT("SeasonPalette"), Entry.Palette);
		}
	}
	ApplyFar(Season, bOn);
}


void ARacingVegetation::ApplyFar(const rg_season_view& Season, bool bOn)
{
	UWorld* World = GetWorld();
	if (!World) return;
	static const FLinearColor Winter(FColor(92, 79, 66));   // brun gris (0,36 ; 0,31 ; 0,26 en sRGB), comme Godot
	double Total = 0, Weight = 0, R = 0, G = 0, B = 0;
	if (bOn)
		for (const FRacingTreeSpecies& Entry : Entries)
		{
			if (!Entry.Leafy) continue;
			const int32 Count = Entry.Leafy->GetInstanceCount();
			Total += Count;
			if (Entry.Rank < 0 || Entry.Rank >= 32 || !Entry.Palette) continue;   // persistante : au dénominateur seulement
			const float Autumn = Season.autumn.items[Entry.Rank] / 255.f;
			const float Gone = FMath::Max(Autumn, 1.f - Season.leaf.items[Entry.Rank] / 255.f);
			if (Gone <= 0.f) continue;
			const FLinearColor Tone = FMath::Lerp(Winter, Entry.PaletteMid, Autumn / Gone);
			const double Share = static_cast<double>(Count) * Gone;
			Weight += Share;
			R += Tone.R * Share;
			G += Tone.G * Share;
			B += Tone.B * Share;
		}
	const FLinearColor Far = Weight > 0.0 && Total > 0.0
		? FLinearColor(static_cast<float>(R / Weight), static_cast<float>(G / Weight), static_cast<float>(B / Weight), static_cast<float>(Weight / Total))
		: FLinearColor(0.f, 0.f, 0.f, 0.f);
	if (!WeatherCollection)
		WeatherCollection = LoadObject<UMaterialParameterCollection>(nullptr, TEXT("/Game/Generated/Materials/MPC_RgWeather.MPC_RgWeather"));
	if (WeatherCollection)
		if (UMaterialParameterCollectionInstance* Instance = World->GetParameterCollectionInstance(WeatherCollection))
			Instance->SetVectorParameterValue(TEXT("SeasonFar"), Far);
}
