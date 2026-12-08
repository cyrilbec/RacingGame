#include "../RacingGameStrict.h"
#include "Misc/AutomationTest.h"
#include "../RacingRibbons.h"

#if WITH_DEV_AUTOMATION_TESTS

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FRacingRibbonsTest, "RacingGame.Road.Ribbons",
	EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

/** Géométrie d'un ruban rectiligne de trois points : sommets, indices, UV et opacité de RoadRibbons.AddRibbon (Godot). */
bool FRacingRibbonsTest::RunTest(const FString& Parameters)
{
	FRacingRibbon Ribbon;
	Ribbon.Kind = 0;
	Ribbon.Points = { FVector(0, 0, 0), FVector(100, 0, 0), FVector(300, 0, 0) };
	Ribbon.WidthCm = 4.f;
	Ribbon.MeshWidthCm = 12.f;
	Ribbon.LiftCm = 0.2f;
	Ribbon.Opacity = 0.5f;
	Ribbon.Seed = 7.f;
	ARacingRibbons::FBuffers B;
	ARacingRibbons::AppendRibbon(Ribbon, B);
	TestEqual(TEXT("six sommets"), B.Vertices.Num(), 6);
	TestEqual(TEXT("quatre triangles"), B.Indices.Num(), 12);
	TestTrue(TEXT("bord -6 cm en travers, 0,2 cm au-dessus"), B.Vertices[0].Equals(FVector(0.0, 6.0, 0.2), 1e-4) || B.Vertices[0].Equals(FVector(0.0, -6.0, 0.2), 1e-4));
	TestTrue(TEXT("les deux bords sont opposes"), FMath::IsNearlyEqual(static_cast<float>(B.Vertices[0].Y), -static_cast<float>(B.Vertices[1].Y), 1e-4f));
	TestNearlyEqual(TEXT("dernier sommet : long = 1"), static_cast<float>(B.Uv0[5].Y), 1.f, 1e-5f);
	TestNearlyEqual(TEXT("milieu : long = 1/3"), static_cast<float>(B.Uv0[2].Y), 1.f / 3.f, 1e-5f);
	TestNearlyEqual(TEXT("longueur totale en m"), static_cast<float>(B.Uv1[0].X), 3.f, 1e-5f);
	TestNearlyEqual(TEXT("largeur du maillage en m"), static_cast<float>(B.Uv1[0].Y), 0.12f, 1e-5f);
	TestNearlyEqual(TEXT("largeur utile en m"), static_cast<float>(B.Uv2[0].Y), 0.04f, 1e-5f);
	TestEqual(TEXT("opacite dans le rouge"), static_cast<int32>(B.Colors[0].R), 128);

	// Bande wallbase à quatre lignes de trois points : sommet (r, i) = ligne r point i, deux triangles par case, UV.x par ligne.
	FRacingRibbon Wall;
	Wall.Kind = 7;
	Wall.RowCount = 4;
	Wall.WidthCm = 50.f;
	Wall.Tone = 0.25f;
	Wall.Seed = 3.f;
	Wall.Opacity = 1.f;
	for (int32 Row = 0; Row < 4; ++Row)
		for (int32 i = 0; i < 3; ++i) Wall.Points.Add(FVector(i * 100.0, 0.0, Row * 10.0));
	ARacingRibbons::FBuffers W;
	ARacingRibbons::AppendRibbon(Wall, W);
	TestEqual(TEXT("douze sommets"), W.Vertices.Num(), 12);
	TestEqual(TEXT("six cases, douze triangles"), W.Indices.Num(), 36);
	TestTrue(TEXT("sommet (2, 1) = point de la ligne 2"), W.Vertices[2 * 3 + 1].Equals(FVector(100.0, 0.0, 20.0), 1e-4));
	TestNearlyEqual(TEXT("u de la ligne 0"), static_cast<float>(W.Uv0[0].X), 0.057f, 1e-5f);
	TestNearlyEqual(TEXT("u de la ligne 3"), static_cast<float>(W.Uv0[9].X), 1.f, 1e-5f);
	TestNearlyEqual(TEXT("abscisse du dernier point"), static_cast<float>(W.Uv0[2].Y), 1.f, 1e-5f);
	TestNearlyEqual(TEXT("teinte dans UV2"), static_cast<float>(W.Uv2[0].Y), 0.25f, 1e-5f);
	TestNearlyEqual(TEXT("longueur totale en m"), static_cast<float>(W.Uv1[0].X), 2.f, 1e-5f);

	FRacingRibbon Foot = Wall;
	Foot.Kind = 6;
	Foot.RowCount = 3;
	Foot.Points.SetNum(9);
	ARacingRibbons::FBuffers F;
	ARacingRibbons::AppendRibbon(Foot, F);
	TestEqual(TEXT("neuf sommets wallfoot"), F.Vertices.Num(), 9);
	TestNearlyEqual(TEXT("u wallfoot ligne 1"), static_cast<float>(F.Uv0[3].X), 0.5f, 1e-5f);
	TestTrue(TEXT("wallfoot : normale vers le haut"), F.Normals[0].Equals(FVector::UpVector, 1e-6));
	return true;
}

#endif
