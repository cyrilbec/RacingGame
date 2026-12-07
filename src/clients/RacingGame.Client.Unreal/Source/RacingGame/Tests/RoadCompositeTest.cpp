#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingRoadComposite.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRoadCompositeTest, "RacingGame.Road.Composite",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ClientContext | EAutomationTestFlags::ProductFilter)

bool FRacingRoadCompositeTest::RunTest(const FString& Parameters)
{
	constexpr float Tolerance = 1e-5f;
	auto CheckColor = [this, Tolerance](const TCHAR* What, const FRacingRoadColorDecal& Decal, float Opacity, const FVector3f& Value)
	{
		TestEqual(FString::Printf(TEXT("%s : opacite"), What), Decal.Opacity, Opacity, Tolerance);
		TestEqual(FString::Printf(TEXT("%s : rouge"), What), Decal.Value.X, Value.X, Tolerance);
		TestEqual(FString::Printf(TEXT("%s : vert"), What), Decal.Value.Y, Value.Y, Tolerance);
		TestEqual(FString::Printf(TEXT("%s : bleu"), What), Decal.Value.Z, Value.Z, Tolerance);
	};
	auto CheckSurface = [this, Tolerance](const TCHAR* What, const FRacingRoadSurfaceDecal& Decal, float Opacity, float Roughness, float Specular)
	{
		TestEqual(FString::Printf(TEXT("%s : opacite"), What), Decal.Opacity, Opacity, Tolerance);
		TestEqual(FString::Printf(TEXT("%s : rugosite"), What), Decal.Roughness, Roughness, Tolerance);
		TestEqual(FString::Printf(TEXT("%s : speculaire"), What), Decal.Specular, Specular, Tolerance);
	};

	CheckColor(TEXT("gomme seule"), RacingRoad::ComposeColor(0.5f, FVector3f(0.05f), 0.f), 0.5f, FVector3f(0.05f));
	CheckColor(TEXT("eau seule"), RacingRoad::ComposeColor(0.f, FVector3f(0.f), 0.72f), 0.72f, FVector3f(0.012f, 0.016f, 0.02f));
	CheckSurface(TEXT("eau stagnante"), RacingRoad::ComposeSurface(0.5f, 0.62f, 1.f, 1.f), 1.f, 0.02f, 0.65f);
	CheckSurface(TEXT("film"), RacingRoad::ComposeSurface(0.f, 0.f, 0.5f, 0.f), 0.5f, 0.05f, 0.5f);

	// La chaîne directe sur une base connue égale base·(1 − O) + O·valeur.
	const float Base = 0.7f;
	const float Direct = FMath::Lerp(FMath::Lerp(FMath::Lerp(Base, 0.62f, 0.3f), 0.05f, 0.4f), 0.02f, 0.2f);
	const FRacingRoadSurfaceDecal Decal = RacingRoad::ComposeSurface(0.3f, 0.62f, 0.4f, 0.2f);
	TestEqual(TEXT("composition : chaine directe"), Base * (1.f - Decal.Opacity) + Decal.Opacity * Decal.Roughness, Direct, Tolerance);

	// Mélange du moteur sous Substrate (F0 de base 0,04 pondéré par l'opacité couleur) avec la spéculaire corrigée : égal au
	// mélange du contrat, base·(1 − Os) + Os·0,08·spéculaire. Cas : film seul, eau stagnante, gomme et film.
	const float Cases[3][4] = { { 0.f, 0.f, 0.5f, 0.f }, { 0.5f, 0.62f, 1.f, 1.f }, { 0.3f, 0.62f, 0.4f, 0.2f } };
	for (const float (&Case)[4] : Cases)
	{
		const float WaterAlpha = FMath::Lerp(0.35f * Case[2], 0.72f, Case[3]);
		const float ColorOpacity = RacingRoad::ComposeColor(Case[0], FVector3f(0.05f), WaterAlpha).Opacity;
		const FRacingRoadSurfaceDecal Surface = RacingRoad::ComposeSurface(Case[0], Case[1], Case[2], Case[3]);
		const float Written = RacingRoad::SubstrateSpecular(Surface.Specular, Surface.Opacity, ColorOpacity);
		TestEqual(TEXT("Substrate : F0"), 0.04f * (1.f - ColorOpacity) + 0.08f * Written * Surface.Opacity,
			0.04f * (1.f - Surface.Opacity) + 0.08f * Surface.Specular * Surface.Opacity, Tolerance);
		TestTrue(TEXT("Substrate : speculaire dans [0 ; 1]"), Written >= 0.f && Written <= 1.f);
	}

	TestEqual(TEXT("sans gomme ni eau : opacite couleur"), RacingRoad::ComposeColor(0.f, FVector3f(0.f), 0.f).Opacity, 0.f, Tolerance);
	TestEqual(TEXT("sans gomme ni eau : opacite surface"), RacingRoad::ComposeSurface(0.f, 0.f, 0.f, 0.f).Opacity, 0.f, Tolerance);
	return true;
}

#endif
