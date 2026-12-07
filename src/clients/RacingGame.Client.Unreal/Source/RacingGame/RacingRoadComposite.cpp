#include "RacingGameStrict.h"
#include "RacingRoadComposite.h"

namespace
{
	constexpr float MinOpacity = 1e-4f;
}

namespace RacingRoad
{
	FRacingRoadRunoff RunoffDirection(const FVector3f& Normal)
	{
		FRacingRoadRunoff Runoff;
		const FVector2f Horizontal(Normal.X, Normal.Y);
		Runoff.Slope = Horizontal.Size();
		if (Runoff.Slope < 0.01f) return Runoff;
		Runoff.bActive = true;
		Runoff.Direction = Horizontal / Runoff.Slope;
		Runoff.Speed = FMath::Min(0.8f, 0.4f * FMath::Sqrt(Runoff.Slope / 0.05f));
		return Runoff;
	}

	FRacingRoadColorDecal ComposeColor(float BaseAlpha, const FVector3f& BaseColor, float WaterAlpha)
	{
		FRacingRoadColorDecal Decal;
		const float Opacity = 1.f - (1.f - BaseAlpha) * (1.f - WaterAlpha);
		if (Opacity < MinOpacity) return Decal;
		Decal.Opacity = Opacity;
		Decal.Value = (BaseColor * (BaseAlpha * (1.f - WaterAlpha)) + FVector3f(0.012f, 0.016f, 0.02f) * WaterAlpha) / Opacity;
		return Decal;
	}

	FRacingRoadSurfaceDecal ComposeSurface(float BaseAlpha, float BaseRoughness, float W, float Standing)
	{
		FRacingRoadSurfaceDecal Decal;
		const float Opacity = 1.f - (1.f - BaseAlpha) * (1.f - W) * (1.f - Standing);
		if (Opacity < MinOpacity) return Decal;
		Decal.Opacity = Opacity;
		Decal.Roughness = (BaseRoughness * BaseAlpha * (1.f - W) * (1.f - Standing) + 0.05f * W * (1.f - Standing) + 0.02f * Standing) / Opacity;
		Decal.Specular = 0.5f + 0.15f * Standing / Opacity;
		return Decal;
	}

	float SubstrateSpecular(float Specular, float SurfaceOpacity, float ColorOpacity)
	{
		if (SurfaceOpacity < MinOpacity) return Specular;
		return Specular - 0.5f * (SurfaceOpacity - ColorOpacity) / SurfaceOpacity;
	}
}
