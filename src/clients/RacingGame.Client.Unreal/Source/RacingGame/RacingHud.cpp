#include "RacingGameStrict.h"
#include "RacingHud.h"
#include "RacingHudTexts.h"
#include "Engine/Canvas.h"
#include "Engine/Engine.h"
#include "Engine/Font.h"
#include "Engine/Texture.h"
#include "CanvasItem.h"
#include "GameFramework/PlayerController.h"
#include "Engine/GameInstance.h"
#include "RacingHostSubsystem.h"
#include "RacingCapture.h"
#include "RacingReplayRenderer.h"
#include "RacingPerf.h"
#include "Misc/App.h"
#include "Misc/DateTime.h"
#include "Misc/ScopeExit.h"
#include "Misc/FileHelper.h"
#include "HAL/FileManager.h"
#include "HAL/PlatformMisc.h"
#include "UnrealClient.h"
#include "RacingDashboardScreen.h"
#include "RacingPerfOverlay.h"
#include "RacingRenderSettings.h"
#include "rg_host.h"
#include "Misc/App.h"
#include <limits>

// Portage du client Godot : mêmes éléments, mêmes positions et couleurs.
// Coordonnées de référence en pixels d'un écran 1 080 p, mises à l'échelle par la hauteur de l'écran.

namespace
{
	constexpr float ReferenceHeight = 1080.f;
	constexpr float SideShare = 0.68f, SectionStart = 0.72f;
	constexpr int32 Lanes = 3, Sectors = 8, SidePoints = 9;
	const float SideHalfAngleRad = 80.f * UE_PI / 180.f;

	const FLinearColor ColWhite(1.f, 1.f, 1.f, 1.f);
	const FLinearColor ColYellow(1.f, 0.9f, 0.1f, 1.f);
	const FLinearColor ColAmber(0.90f, 0.76f, 0.50f, 1.f);
	const FLinearColor ColMint(0.78f, 0.93f, 0.72f, 1.f);
	const FLinearColor ColGrey(0.80f, 0.83f, 0.82f, 1.f);
	const FLinearColor ColSky(0.62f, 0.84f, 0.94f, 1.f);
	const FLinearColor ColOrange(1.f, 0.55f, 0.15f, 1.f);
	const FLinearColor ColWear(0.93f, 0.70f, 0.36f, 1.f);
	const FLinearColor ColOptimal(0.52f, 0.91f, 0.56f, 1.f);
	const FLinearColor ColLegend(0.78f, 0.81f, 0.80f, 1.f);
	const FLinearColor ColTireTitle(0.92f, 0.94f, 0.93f, 1.f);
	const FLinearColor ColTireCorner(0.82f, 0.85f, 0.84f, 1.f);
	const FLinearColor ColSteering(0.80f, 0.90f, 0.96f, 1.f);
	const FLinearColor ColSteeringBar(0.40f, 0.75f, 0.95f, 1.f);
	const FLinearColor ColBarBack(0.05f, 0.06f, 0.07f, 0.8f);
	const FLinearColor ColOutline(0.88f, 0.91f, 0.92f, 0.95f);
	const FLinearColor ColGround(0.55f, 0.62f, 0.66f, 0.95f);
	const FLinearColor ColPanel(0.035f, 0.045f, 0.05f, 0.82f);
	const FLinearColor ColTirePanel(0.035f, 0.045f, 0.05f, 0.84f);
	const FLinearColor ColCenterMark(0.85f, 0.88f, 0.88f, 1.f);
	const FLinearColor ColPedal[4] = { FLinearColor(0.40f, 0.82f, 0.50f), FLinearColor(0.91f, 0.43f, 0.36f), FLinearColor(0.45f, 0.68f, 0.91f), FLinearColor(0.91f, 0.70f, 0.36f) };
	const FString PedalNames[4] = { TEXT("GAZ"), TEXT("FREIN"), TEXT("EMBR."), TEXT("MAIN") };
	const FString TireNames[4] = { TEXT("AVG"), TEXT("AVD"), TEXT("ARG"), TEXT("ARD") };
	// Textes fixes : construits une fois (un littéral passé à une fonction qui attend une FString en crée une à chaque appel).
	const FString TransmissionNames[3] = { TEXT("Automatique"), TEXT("Séquentielle"), TEXT("Boîte en H") };
	const FString PhysicsInactiveText(TEXT("Physique inactive"));
	const FString TireTitleText(TEXT("PNEUS · TEMPÉRATURE / USURE"));
	const FString TireLegendText(TEXT("I/C/E int./centre/ext. · max par bande · bleu froid → vert optimal → rouge chaud"));
	const FString SteeringTitleText(TEXT("VOLANT"));
	const FString ReplayEndedTitleText(TEXT("Replay terminé"));
	const FString ReplayEndedHintText(TEXT("Retour arrière ou R pour revoir"));

	enum class EHudAlign : uint8 { Left, Center, Right };

	/** Dessin Canvas à l'échelle de l'écran ; X et Y sont en pixels d'écran, les tailles en pixels de référence. */
	struct FHudPainter
	{
		AHUD& Hud;
		UCanvas* Canvas;
		UFont* Medium;
		UFont* Large;
		float S;

		float Px(float Ref) const { return Ref * S; }
		UFont* FontFor(float Size) const { return Size >= 20.f ? Large : Medium; }

		void Rect(const FLinearColor& C, float X, float Y, float Width, float Height) const { Hud.DrawRect(C, X, Y, Width, Height); }

		void Line(FVector2D A, FVector2D B, const FLinearColor& C, float RefThickness) const
		{
			Hud.DrawLine(A.X, A.Y, B.X, B.Y, C, FMath::Max(1.f, RefThickness * S));
		}

		void Triangle(FVector2D A, FVector2D B, FVector2D Corner, const FLinearColor& C) const
		{
			if (!Canvas) return;
			FCanvasTriangleItem Item(A, B, Corner, GWhiteTexture);
			Item.SetColor(C);
			Canvas->DrawItem(Item);
		}

		/** Découpe aux espaces pour tenir dans MaxWidth (pixels d'écran), comme les lignes à retour automatique de Godot. */
		TArray<FString> Wrap(const FString& Str, float Size, float MaxWidth) const
		{
			TArray<FString> Words, Lines;
			Str.ParseIntoArray(Words, TEXT(" "));
			UFont* Font = FontFor(Size);
			if (!Font || Words.IsEmpty()) return { Str };
			const float Scale = Px(Size) / Font->GetMaxCharHeight();
			FString Current = Words[0];
			for (int32 Index = 1; Index < Words.Num(); ++Index)
			{
				const FString Longer = Current + TEXT(" ") + Words[Index];
				float Width = 0.f, Height = 0.f;
				Hud.GetTextSize(Longer, Width, Height, Font, Scale);
				if (Width <= MaxWidth) { Current = Longer; continue; }
				Lines.Add(Current);
				Current = Words[Index];
			}
			Lines.Add(Current);
			return Lines;
		}

		/** Taille en pixels d'écran d'un texte de Size pixels de référence. */
		FVector2D Measure(const FString& Str, float Size) const
		{
			UFont* Font = FontFor(Size);
			if (!Font || Str.IsEmpty()) return FVector2D::ZeroVector;
			float Width = 0.f, Height = 0.f;
			Hud.GetTextSize(Str, Width, Height, Font, Px(Size) / Font->GetMaxCharHeight());
			return FVector2D(Width, Height);
		}

		void Text(const FString& Str, float X, float Y, float Size, const FLinearColor& C, EHudAlign Align = EHudAlign::Left, bool bOutline = false) const
		{
			UFont* Font = FontFor(Size);
			if (!Font || Str.IsEmpty()) return;
			const float Scale = Px(Size) / Font->GetMaxCharHeight();
			float Width = 0.f, Height = 0.f;
			Hud.GetTextSize(Str, Width, Height, Font, Scale);
			const float Left = Align == EHudAlign::Center ? X - 0.5f * Width : Align == EHudAlign::Right ? X - Width : X;
			if (bOutline)
			{
				const float D = FMath::Max(1.f, 1.5f * S);
				Hud.DrawText(Str, FLinearColor::Black, Left - D, Y, Font, Scale);
				Hud.DrawText(Str, FLinearColor::Black, Left + D, Y, Font, Scale);
				Hud.DrawText(Str, FLinearColor::Black, Left, Y - D, Font, Scale);
				Hud.DrawText(Str, FLinearColor::Black, Left, Y + D, Font, Scale);
			}
			Hud.DrawText(Str, C, Left, Y, Font, Scale);
		}
	};

	/** Texte UTF-8 d'un champ de taille fixe de l'image ; la capacité vient du type, rien n'est tronqué ici. */
	template <int32 Capacity>
	FString Utf8Field(const uint8 (&Items)[Capacity])
	{
		ANSICHAR Buffer[Capacity + 1] = {};
		FMemory::Memcpy(Buffer, Items, Capacity);
		return FString(UTF8_TO_TCHAR(Buffer));
	}

	/** Nombre à la française (virgule), comme les formats fr-FR du client Godot. */
	FString FrNumber(const FString& Number)
	{
		FString Result = Number;
		Result.ReplaceInline(TEXT("."), TEXT(","));
		return Result;
	}

	/** Couleur publiée par l'hôte (octets sRGB déjà décidés par la règle de l'hôte). */
	FLinearColor HudColor(const rg_hud_color& C)
	{
		return FLinearColor(C.r / 255.f, C.g / 255.f, C.b / 255.f, C.a / 255.f);
	}

	/** Dessin du pneu (TireUDisplay) : bande de roulement par voie et secteur, flanc et section, sol. */
	void DrawTire(const FHudPainter& P, const rg_tire_shape_view& Shape, const FLinearColor LaneColor[Lanes], float X, float Y, float Width, float Height)
	{
		const float R = Shape.outer_radius_meters, HalfW = Shape.half_width_meters;
		if (!(R > 0.f && HalfW > 0.f)) return;
		const float Band = FMath::Max(2.4f * P.S, Height * 0.20f);
		const float Baseline = Y + Height - Band - P.Px(1.f);
		const float SideWidth = 2.f * R * FMath::Sin(SideHalfAngleRad);
		const float Scale = FMath::Min(FMath::Min((Height - 2.f * Band - P.Px(2.f)) / (R * (1.f - FMath::Cos(SideHalfAngleRad))),
			SideShare * Width / SideWidth), (1.f - SectionStart) * Width / (2.2f * HalfW));
		const float SideCenter = X + SideShare * Width * 0.5f, SectionCenter = X + (SectionStart + 1.f) * Width * 0.5f;

		FVector2D Side[SidePoints], Section[SidePoints];
		for (int32 I = 0; I < SidePoints; ++I)
		{
			Side[I] = FVector2D(SideCenter + Shape.side.items[I].x * Scale, Baseline + (Shape.side.items[I].y - R) * Scale);
			Section[I] = FVector2D(SectionCenter - Shape.section.items[I].x * Scale, Baseline + (Shape.section.items[I].y - R) * Scale);
		}
		const float LaneWidth = 2.f * Band / Lanes;
		for (int32 Sector = 0; Sector < Sectors; ++Sector)
		{
			const FVector2D Normal = FVector2D(Side[Sector + 1] - Side[Sector]).GetSafeNormal();
			const FVector2D Direction(Normal.Y, -Normal.X);
			for (int32 Lane = 0; Lane < Lanes; ++Lane)
			{
				const float Outer = Band - Lane * LaneWidth, Inner = Band - (Lane + 1) * LaneWidth;
				const FVector2D P0 = Side[Sector] + Direction * Outer, P1 = Side[Sector + 1] + Direction * Outer;
				const FVector2D P2 = Side[Sector + 1] + Direction * Inner, P3 = Side[Sector] + Direction * Inner;
				P.Triangle(P0, P1, P2, LaneColor[Lane]);
				P.Triangle(P0, P2, P3, LaneColor[Lane]);
			}
		}
		for (int32 I = 0; I < Sectors; ++I)
		{
			P.Line(Side[I], Side[I + 1], ColOutline, 1.25f);
			P.Line(Section[I], Section[I + 1], ColOutline, 1.25f);
		}
		const float Reach = 1.1f * HalfW;
		P.Line(FVector2D(SectionCenter + Reach * Scale, Baseline + (Shape.ground_depth_negative_meters - R) * Scale),
			FVector2D(SectionCenter - Reach * Scale, Baseline + (Shape.ground_depth_positive_meters - R) * Scale), ColGround, 1.f);
	}

	// ---- Vue des suspensions : mêmes proportions et constantes de dessin, points publiés seulement ----

	constexpr int32 HubSpringTurns = 7;
	constexpr float HubPanelWidth = 216.f, HubPanelHeight = 170.f, HubGap = 6.f;
	const FLinearColor HubBackground(0.035f, 0.045f, 0.05f, 0.82f);
	const FLinearColor HubOk(0.36f, 0.80f, 0.50f, 1.f), HubWarn(0.95f, 0.68f, 0.30f, 1.f), HubCrit(0.92f, 0.34f, 0.30f, 1.f);
	const FLinearColor HubBody(0.17f, 0.23f, 0.27f, 1.f), HubCabin(0.13f, 0.19f, 0.23f, 1.f), HubOutline(0.34f, 0.41f, 0.47f, 1.f);
	const FLinearColor HubTire(0.04f, 0.05f, 0.06f, 1.f), HubSteel(0.66f, 0.74f, 0.80f, 1.f), HubGround(0.54f, 0.60f, 0.65f, 1.f);
	const FLinearColor HubJoint(0.88f, 0.91f, 0.92f, 1.f), HubRim(0.76f, 0.82f, 0.85f, 1.f), HubArm(0.42f, 0.50f, 0.55f, 1.f);
	const FLinearColor HubSpoke(0.29f, 0.35f, 0.40f, 1.f), HubTieRodDark(0.10f, 0.14f, 0.17f, 1.f);

	enum class EHubView : uint8 { Rear, Top, Side };

	FLinearColor HubLoadColor(float Compression01)
	{
		return Compression01 > 0.9f ? HubCrit : Compression01 > 0.5f ? HubWarn : HubOk;
	}

	/** Roulis et tangage du corps sans le cap, angle multiplié par RG_HUB_ATTITUDE_GAIN (AmplifiedAttitude). */
	FQuat HubAttitude(const rg_quat& Q)
	{
		const FQuat Orientation(Q.x, Q.y, Q.z, Q.w);
		const FVector Forward = Orientation.RotateVector(FVector(1.0, 0.0, 0.0));
		const double Heading = FMath::Atan2(Forward.Y, Forward.X);
		FQuat Level = FQuat(FVector(0.0, 0.0, 1.0), -Heading) * Orientation;
		if (Level.W < 0.0) Level = FQuat(-Level.X, -Level.Y, -Level.Z, -Level.W);
		const double SinHalf = FMath::Sqrt(Level.X * Level.X + Level.Y * Level.Y + Level.Z * Level.Z);
		if (SinHalf < 1e-6) return FQuat::Identity;
		const double Angle = 2.0 * FMath::Atan2(SinHalf, Level.W);
		return FQuat(FVector(Level.X, Level.Y, Level.Z) / SinHalf, Angle * RG_HUB_ATTITUDE_GAIN);
	}

	/** Repère de dessin d'un panneau : origine et échelle en pixels d'écran, projection d'un point de la voiture. */
	struct FHubCanvas
	{
		const FHudPainter& P;
		FQuat Attitude;
		EHubView View;
		FVector2D Origin;
		float PanelTop;
		float HalfPanel;   // demi-largeur du panneau (pixels d'écran)
		float Scale;       // pixels d'écran par mètre

		FVector2D At(const FVector& Point) const
		{
			const FVector A = Attitude.RotateVector(Point);
			switch (View)
			{
			case EHubView::Rear: return FVector2D(Origin.X - A.Y * Scale, Origin.Y - A.Z * Scale);
			case EHubView::Top: return FVector2D(Origin.X - A.Y * Scale, Origin.Y - A.X * Scale);
			case EHubView::Side:
			default: return FVector2D(Origin.X + A.X * Scale, Origin.Y - A.Z * Scale);
			}
		}

		void Link(const FVector& A, const FVector& B, const FLinearColor& C, float Width) const { P.Line(At(A), At(B), C, Width); }

		void Fill(const TArray<FVector2D>& Pts, const FLinearColor& C) const
		{
			if (Pts.Num() < 3) return;
			FVector2D Centre = FVector2D::ZeroVector;
			for (const FVector2D& Pt : Pts) Centre += Pt;
			Centre /= static_cast<double>(Pts.Num());
			for (int32 I = 0; I < Pts.Num(); ++I) P.Triangle(Centre, Pts[I], Pts[(I + 1) % Pts.Num()], C);
		}

		void Path(const TArray<FVector2D>& Pts, const FLinearColor& C, float Width, bool bClosed) const
		{
			for (int32 I = 0; I + 1 < Pts.Num(); ++I) P.Line(Pts[I], Pts[I + 1], C, Width);
			if (bClosed && Pts.Num() > 2) P.Line(Pts.Last(), Pts[0], C, Width);
		}

		/** Contour de cercle ; rayon en pixels d'écran, épaisseur en pixels de référence. */
		void Ring(FVector2D Centre, float Radius, const FLinearColor& C, float Width, int32 Segments) const
		{
			TArray<FVector2D> Pts;
			for (int32 I = 0; I < Segments; ++I)
			{
				const float A = 2.f * UE_PI * I / Segments;
				Pts.Add(Centre + FVector2D(FMath::Cos(A), FMath::Sin(A)) * Radius);
			}
			Path(Pts, C, Width, true);
		}

		/** Disque plein ; rayon en pixels d'écran. */
		void Disc(FVector2D Centre, float Radius, const FLinearColor& C, int32 Segments) const
		{
			TArray<FVector2D> Pts;
			for (int32 I = 0; I < Segments; ++I)
			{
				const float A = 2.f * UE_PI * I / Segments;
				Pts.Add(Centre + FVector2D(FMath::Cos(A), FMath::Sin(A)) * Radius);
			}
			Fill(Pts, C);
		}

		void Dashed(FVector2D From, FVector2D To, const FLinearColor& C, float Width, float DashRef) const
		{
			const FVector2D Delta = To - From;
			const double Length = Delta.Size();
			if (Length < 1e-3) return;
			const FVector2D Unit = Delta / Length;
			const double Dash = P.Px(DashRef);
			for (double T = 0.0; T < Length; T += 2.0 * Dash)
				P.Line(From + Unit * T, From + Unit * FMath::Min(T + Dash, Length), C, Width);
		}

		/** Ressort en zigzag entre deux points écran (SuspensionHubView.DrawSpring). */
		void Spring(FVector2D From, FVector2D To, const FLinearColor& C) const
		{
			const FVector2D Delta = To - From;
			const double Length = Delta.Size();
			const FVector2D Normal = Length > 1e-3 ? FVector2D(-Delta.Y, Delta.X) / Length : FVector2D::ZeroVector;
			TArray<FVector2D> Zig;
			Zig.Add(From);
			for (int32 I = 0; I < HubSpringTurns; ++I)
			{
				const double A = (I + 0.25) / HubSpringTurns, B = (I + 0.75) / HubSpringTurns;
				const double Side = (I & 1) == 0 ? -P.Px(6.f) : P.Px(6.f);
				Zig.Add(From + Delta * A + Normal * Side);
				Zig.Add(From + Delta * B - Normal * Side);
			}
			Zig.Add(To);
			Path(Zig, C, 3.f, false);
		}

		void Joint(const FVector& Point) const
		{
			const FVector2D Centre = At(Point);
			Disc(Centre, P.Px(3.f), HubTire, 12);
			Ring(Centre, P.Px(3.f), HubJoint, 1.2f, 10);
		}

		void Arm(const FVector& Inner0, const FVector& Inner1, const FVector& Outer, const FLinearColor& C, float Width) const
		{
			Link(Inner0, Outer, C, Width);
			Link(Inner1, Outer, C, Width);
		}

		/** Pneu en rectangle : coins centre +- axe * demi-largeur +- autre * rayon (SuspensionHubView.DrawTire). */
		void Tire(const FVector& Centre, const FVector& Axis, const FVector& Other, const FLinearColor& Outline, float Width,
			const rg_suspension_hub_view& Hub) const
		{
			const FVector U = Axis * Hub.tire_half_width_meters, V = Other * Hub.wheel_radius_meters;
			TArray<FVector2D> Quad = { At(Centre - U - V), At(Centre + U - V), At(Centre + U + V), At(Centre - U + V) };
			Fill(Quad, HubTire);
			Path(Quad, Outline, Width, true);
		}
	};

	/** Étendue de la caisse à partir des roues et des coupelles de ressort (SuspensionHubView.BodyExtent). */
	void HubExtent(const rg_suspension_hub_view& Hub, float& FrontX, float& RearX, float& HalfWidth, float& Bottom, float& Top)
	{
		const rg_suspension_hub_wheel_view* W = Hub.wheels.items;
		FrontX = FMath::Max(W[0].wheel_center.x, W[1].wheel_center.x);
		RearX = FMath::Min(W[2].wheel_center.x, W[3].wheel_center.x);
		const float Wheelbase = FrontX - RearX;
		FrontX += 0.30f * Wheelbase * 0.5f;
		RearX -= 0.30f * Wheelbase * 0.5f;
		HalfWidth = FMath::Max(FMath::Abs(W[0].wheel_center.y), FMath::Abs(W[2].wheel_center.y)) - 0.05f;
		const float SpringTop = 0.25f * (W[0].spring_inner.z + W[1].spring_inner.z + W[2].spring_inner.z + W[3].spring_inner.z);
		Bottom = SpringTop - 0.9f * Hub.wheel_radius_meters;
		Top = SpringTop + 0.2f * Hub.wheel_radius_meters;
	}

	void DrawHubBody(const FHubCanvas& C, float FrontX, float RearX, float HalfWidth, float Bottom, float Top, float CabinTop)
	{
		TArray<FVector2D> BodyPts, CabinPts;
		if (C.View == EHubView::Top)
		{
			BodyPts = { C.At(FVector(FrontX, HalfWidth, 0.0)), C.At(FVector(FrontX, -HalfWidth, 0.0)),
				C.At(FVector(RearX, -HalfWidth, 0.0)), C.At(FVector(RearX, HalfWidth, 0.0)) };
			const float CabinFront = FrontX - 0.42f * (FrontX - RearX), CabinRear = RearX + 0.22f * (FrontX - RearX), CabinHalf = HalfWidth * 0.78f;
			CabinPts = { C.At(FVector(CabinFront, CabinHalf, 0.0)), C.At(FVector(CabinFront, -CabinHalf, 0.0)),
				C.At(FVector(CabinRear, -CabinHalf, 0.0)), C.At(FVector(CabinRear, CabinHalf, 0.0)) };
		}
		else
		{
			BodyPts = { C.At(FVector(0.0, HalfWidth, Bottom)), C.At(FVector(0.0, -HalfWidth, Bottom)),
				C.At(FVector(0.0, -HalfWidth, Top)), C.At(FVector(0.0, HalfWidth, Top)) };
			CabinPts = { C.At(FVector(0.0, HalfWidth * 0.72, Top)), C.At(FVector(0.0, -HalfWidth * 0.72, Top)),
				C.At(FVector(0.0, -HalfWidth * 0.48, CabinTop)), C.At(FVector(0.0, HalfWidth * 0.48, CabinTop)) };
		}
		C.Fill(BodyPts, HubBody);
		C.Path(BodyPts, HubOutline, 1.5f, true);
		C.Fill(CabinPts, HubCabin);
		C.Path(CabinPts, HubOutline, 1.f, true);
	}

	/** Vue arrière de l'essieu avant (SuspensionHubView.DrawRear). */
	void DrawHubRear(const FHubCanvas& C, const rg_suspension_hub_view& Hub, const FHudPainter& P)
	{
		const rg_suspension_hub_wheel_view& Left = Hub.wheels.items[0];
		const rg_suspension_hub_wheel_view& Right = Hub.wheels.items[1];
		float FrontX, RearX, HalfWidth, Bottom, Top;
		HubExtent(Hub, FrontX, RearX, HalfWidth, Bottom, Top);
		const FVector2D LeftContact = C.At(FVector(Left.contact.x, Left.contact.y, Left.contact.z));
		const FVector2D RightContact = C.At(FVector(Right.contact.x, Right.contact.y, Right.contact.z));
		TArray<FVector2D> Ground = { FVector2D(C.Origin.X - C.HalfPanel, LeftContact.Y), LeftContact, RightContact,
			FVector2D(C.Origin.X + C.HalfPanel, RightContact.Y) };
		C.Path(Ground, HubGround, 2.f, false);

		DrawHubBody(C, FrontX, RearX, HalfWidth, Bottom, Top, Top + 0.75f * Hub.wheel_radius_meters);
		for (int32 I = 0; I < 2; ++I)
		{
			const rg_suspension_hub_wheel_view& W = Hub.wheels.items[I];
			const FVector Centre(W.wheel_center.x, W.wheel_center.y, W.wheel_center.z);
			const FVector Axis = FVector(W.wheel_axis.x, W.wheel_axis.y, W.wheel_axis.z).GetSafeNormal();
			FVector Up = FVector(0.0, 0.0, 1.0) - Axis * Axis.Z;
			Up = Up.SizeSquared() > 1e-6 ? Up.GetSafeNormal() : FVector(0.0, 0.0, 1.0);
			const FLinearColor Load = HubLoadColor(W.compression01);
			C.Tire(Centre, Axis, Up, HubOutline, 1.5f, Hub);
			const FVector SpringInner(W.spring_inner.x, W.spring_inner.y, W.spring_inner.z);
			const FVector SpringOuter(W.spring_outer.x, W.spring_outer.y, W.spring_outer.z);
			if (W.guided != 0)
			{
				const FVector LowerOuter(W.lower_outer.x, W.lower_outer.y, W.lower_outer.z);
				const FVector UpperOuter(W.upper_outer.x, W.upper_outer.y, W.upper_outer.z);
				const FVector UpperInner = (FVector(W.upper_inner0.x, W.upper_inner0.y, W.upper_inner0.z) + FVector(W.upper_inner1.x, W.upper_inner1.y, W.upper_inner1.z)) * 0.5;
				const FVector LowerInner = (FVector(W.lower_inner0.x, W.lower_inner0.y, W.lower_inner0.z) + FVector(W.lower_inner1.x, W.lower_inner1.y, W.lower_inner1.z)) * 0.5;
				C.Link(LowerOuter, UpperOuter, HubSteel, 4.f);
				C.Link(UpperInner, UpperOuter, HubSteel, 2.5f);
				C.Link(LowerInner, LowerOuter, HubSteel, 2.5f);
				C.Spring(C.At(SpringInner), C.At(SpringOuter), Load);
				C.Joint(UpperInner);
				C.Joint(LowerInner);
				C.Joint(UpperOuter);
				C.Joint(LowerOuter);
			}
			else
			{
				C.Spring(C.At(SpringInner), C.At(SpringOuter), Load);
				C.Dashed(C.At(Centre - FVector(0.0, 0.0, Hub.wheel_radius_meters)), C.At(Centre + FVector(0.0, 0.0, Hub.wheel_radius_meters)), HubSteel, 1.f, 4.f);
			}
			C.Disc(C.At(Centre), P.Px(2.5f), HubSteel, 10);
		}
		// Centre de roulis, sous la caisse sur l'axe médian.
		if (!FMath::IsNaN(Left.roll_center_height_meters))
		{
			const FVector2D Mark = C.At(FVector(0.0, 0.0, Left.roll_center_height_meters));
			C.Ring(Mark, P.Px(5.f), HubOk, 1.5f, 14);
			P.Line(Mark + FVector2D(-P.Px(9.f), 0.0), Mark + FVector2D(P.Px(9.f), 0.0), HubOk, 1.f);
			P.Line(Mark + FVector2D(0.0, -P.Px(9.f)), Mark + FVector2D(0.0, P.Px(9.f)), HubOk, 1.f);
		}
	}

	/** Vue de dessus : crémaillère, biellettes, triangles inférieurs, pneus et flèche avant (SuspensionHubView.DrawTop). */
	void DrawHubTop(const FHubCanvas& C, const rg_suspension_hub_view& Hub, const FHudPainter& P)
	{
		float FrontX, RearX, HalfWidth, Bottom, Top;
		HubExtent(Hub, FrontX, RearX, HalfWidth, Bottom, Top);
		DrawHubBody(C, FrontX, RearX, HalfWidth, Bottom, Top, Top);
		const rg_suspension_hub_wheel_view& FrontLeft = Hub.wheels.items[0];
		const rg_suspension_hub_wheel_view& FrontRight = Hub.wheels.items[1];
		const FVector RackLeft(FrontLeft.tie_rod_inner.x, FrontLeft.tie_rod_inner.y, FrontLeft.tie_rod_inner.z);
		const FVector RackRight(FrontRight.tie_rod_inner.x, FrontRight.tie_rod_inner.y, FrontRight.tie_rod_inner.z);
		if (FrontLeft.guided != 0 && FrontRight.guided != 0)
		{
			C.Link(RackLeft, RackRight, HubTieRodDark, 9.f);
			C.Link(RackLeft, RackRight, HubSteel, 4.f);
		}
		for (int32 I = 0; I < 4; ++I)
		{
			const rg_suspension_hub_wheel_view& W = Hub.wheels.items[I];
			if (W.guided == 0) continue;
			const FVector TieInner(W.tie_rod_inner.x, W.tie_rod_inner.y, W.tie_rod_inner.z);
			const FVector TieOuter(W.tie_rod_outer.x, W.tie_rod_outer.y, W.tie_rod_outer.z);
			C.Link(TieInner, TieOuter, HubSteel, 2.5f);
			C.Joint(TieInner);
			C.Joint(TieOuter);
			C.Arm(FVector(W.lower_inner0.x, W.lower_inner0.y, W.lower_inner0.z), FVector(W.lower_inner1.x, W.lower_inner1.y, W.lower_inner1.z),
				FVector(W.lower_outer.x, W.lower_outer.y, W.lower_outer.z), HubArm, 2.f);
		}
		for (int32 I = 0; I < 4; ++I)
		{
			const rg_suspension_hub_wheel_view& W = Hub.wheels.items[I];
			const FVector Axis = FVector(W.wheel_axis.x, W.wheel_axis.y, 0.0).GetSafeNormal();
			const double Side = Axis.Y >= 0.0 ? 1.0 : -1.0;
			const FVector Forward(Side * Axis.Y, -Side * Axis.X, 0.0);
			C.Tire(FVector(W.wheel_center.x, W.wheel_center.y, W.wheel_center.z), Axis, Forward, HubLoadColor(W.compression01), 2.5f, Hub);
		}
		// Flèche vers l'avant.
		const FVector2D Tip(C.Origin.X, C.PanelTop + P.Px(8.f));
		TArray<FVector2D> Arrow = { Tip, Tip + FVector2D(-P.Px(6.f), P.Px(12.f)), Tip + FVector2D(P.Px(6.f), P.Px(12.f)) };
		C.Fill(Arrow, HubGround);
	}

	/** Vue de côté (SuspensionHubView.DrawSide) : silhouette, roues avec rayons animés, ressorts, triangle et axe de pivot. */
	void DrawHubSide(const FHubCanvas& C, const rg_suspension_hub_view& Hub, const FHudPainter& P, const float (&Spin)[4])
	{
		float FrontX, RearX, HalfWidth, Bottom, Top;
		HubExtent(Hub, FrontX, RearX, HalfWidth, Bottom, Top);
		const float Length = FrontX - RearX, CabinTop = Top + 0.85f * Hub.wheel_radius_meters;
		const rg_suspension_hub_wheel_view& Front = Hub.wheels.items[0];
		const rg_suspension_hub_wheel_view& Rear = Hub.wheels.items[2];
		const FVector2D RearContact = C.At(FVector(Rear.contact.x, Rear.contact.y, Rear.contact.z));
		const FVector2D FrontContact = C.At(FVector(Front.contact.x, Front.contact.y, Front.contact.z));
		TArray<FVector2D> Ground = { FVector2D(C.Origin.X - C.HalfPanel, RearContact.Y), RearContact, FrontContact,
			FVector2D(C.Origin.X + C.HalfPanel, FrontContact.Y) };
		C.Path(Ground, HubGround, 2.f, false);

		const float R = Hub.wheel_radius_meters;
		TArray<FVector2D> Silhouette = {
			C.At(FVector(RearX, 0.0, Bottom)),
			C.At(FVector(RearX, 0.0, Top)),
			C.At(FVector(RearX + 0.20f * Length, 0.0, Top + 0.08f * R)),
			C.At(FVector(RearX + 0.36f * Length, 0.0, CabinTop)),
			C.At(FVector(RearX + 0.64f * Length, 0.0, CabinTop)),
			C.At(FVector(RearX + 0.78f * Length, 0.0, Top + 0.06f * R)),
			C.At(FVector(FrontX, 0.0, Top - 0.1f * R)),
			C.At(FVector(FrontX, 0.0, Bottom)),
		};
		C.Fill(Silhouette, HubBody);
		const FVector2D SilhouetteStart = Silhouette[0]; // copie : Add(Silhouette[0]) réalloue (ArrayMax 8 = ArrayNum 8) et déclenche l'assertion
		Silhouette.Add(SilhouetteStart);
		C.Path(Silhouette, HubOutline, 1.5f, false);

		for (int32 Slot = 0; Slot < 2; ++Slot)
		{
			const int32 Index = Slot * 2;
			const rg_suspension_hub_wheel_view& W = Hub.wheels.items[Index];
			const FVector2D Centre = C.At(FVector(W.wheel_center.x, W.wheel_center.y, W.wheel_center.z));
			const float Radius = R * C.Scale;
			const FVector SpringInner(W.spring_inner.x, W.spring_inner.y, W.spring_inner.z);
			const FVector SpringOuter(W.spring_outer.x, W.spring_outer.y, W.spring_outer.z);
			// Pneu en anneau, pour que le ressort reste visible.
			C.Ring(Centre, Radius - P.Px(3.f), HubTire, 7.f, 28);
			C.Ring(Centre, Radius - P.Px(7.f), HubRim, 1.5f, 28);
			for (int32 Spoke = 0; Spoke < 5; ++Spoke)
			{
				const float Angle = Spin[Index] + Spoke * 2.f * UE_PI / 5.f;
				P.Line(Centre, Centre + FVector2D(FMath::Cos(Angle), FMath::Sin(Angle)) * (Radius - P.Px(9.f)), HubSpoke, 1.5f);
			}
			C.Spring(C.At(SpringInner), C.At(SpringOuter), HubLoadColor(W.compression01));
			C.Disc(Centre, P.Px(4.f), HubSteel, 12);
			C.Disc(C.At(SpringInner), P.Px(3.f), HubJoint, 10);
			if (W.guided == 0) continue;
			C.Arm(FVector(W.lower_inner0.x, W.lower_inner0.y, W.lower_inner0.z), FVector(W.lower_inner1.x, W.lower_inner1.y, W.lower_inner1.z),
				FVector(W.lower_outer.x, W.lower_outer.y, W.lower_outer.z), HubArm, 1.5f);
			C.Arm(FVector(W.upper_inner0.x, W.upper_inner0.y, W.upper_inner0.z), FVector(W.upper_inner1.x, W.upper_inner1.y, W.upper_inner1.z),
				FVector(W.upper_outer.x, W.upper_outer.y, W.upper_outer.z), HubArm, 1.5f);
			if (Slot != 0) continue;
			// Axe de pivot entre les deux rotules, jusqu'au sol : son pied et la chasse suivent le tangage.
			const FVector2D Lower = C.At(FVector(W.lower_outer.x, W.lower_outer.y, W.lower_outer.z));
			const FVector2D Upper = C.At(FVector(W.upper_outer.x, W.upper_outer.y, W.upper_outer.z));
			const FVector2D Contact = C.At(FVector(W.contact.x, W.contact.y, W.contact.z));
			const FVector2D Direction = Upper - Lower;
			if (FMath::Abs(Direction.Y) > 1e-3)
			{
				const double T = (Contact.Y - Lower.Y) / Direction.Y;
				const FVector2D Foot = Lower + Direction * T;
				C.Dashed(Upper + Direction * -0.4, Foot, HubWarn, 1.5f, 5.f);
				C.Ring(Foot, P.Px(4.f), HubWarn, 1.5f, 12);
				C.Disc(Contact, P.Px(3.5f), HubJoint, 10);
				P.Line(FVector2D(Contact.X, Contact.Y + P.Px(9.f)), FVector2D(Foot.X, Contact.Y + P.Px(9.f)), HubWarn, 1.5f);
			}
		}
	}

	/** Trois panneaux (arrière, dessus, côté) en haut à droite, comme SuspensionHubView ; rotation des roues avancée ici. */
	void DrawHubSuspension(const FHudPainter& P, float W, const rg_frame_view& V, float (&Spin)[4], float Dt)
	{
		const rg_suspension_hub_view& Hub = V.dynamics.hub;
		// Temps de rotation des roues : écoulé, ou figé en pause / rejeu arrêté (SpinSeconds).
		float SpinDt = Dt;
		if (V.replay.active != 0)
		{
			SpinDt = (V.replay.user_paused != 0 || V.replay.ended != 0 || V.replay.awaiting_start != 0 || !FMath::IsFinite(V.replay.time_scale))
				? 0.f : Dt * static_cast<float>(FMath::Clamp(V.replay.time_scale, 0.0, 10.0));
		}
		if (V.dynamics.has_wheel_speeds != 0)
			for (int32 Wheel = 0; Wheel < 4; ++Wheel)
				Spin[Wheel] = FMath::Fmod(Spin[Wheel] + V.wheels.items[Wheel].angular_speed_rad_per_sec * SpinDt, 2.f * UE_PI);

		const FQuat Attitude = HubAttitude(Hub.orientation_iso);
		const float Left = W - P.Px(18.f) - P.Px(3.f * HubPanelWidth + 2.f * HubGap), Top = P.Px(18.f);
		for (int32 Panel = 0; Panel < 3; ++Panel)
		{
			const float PanelLeft = Left + Panel * P.Px(HubPanelWidth + HubGap);
			P.Rect(HubBackground, PanelLeft, Top, P.Px(HubPanelWidth), P.Px(HubPanelHeight));
			const float OriginX = PanelLeft + P.Px(HubPanelWidth * 0.5f);
			FHubCanvas C{ P, Attitude, EHubView::Rear, FVector2D(OriginX, 0.0), Top, P.Px(HubPanelWidth * 0.5f), 0.f };
			switch (Panel)
			{
			case 0:
				C.View = EHubView::Rear; C.Origin = FVector2D(OriginX, Top + P.Px(108.f)); C.Scale = P.Px(96.f);
				DrawHubRear(C, Hub, P);
				break;
			case 1:
				C.View = EHubView::Top; C.Origin = FVector2D(OriginX, Top + P.Px(HubPanelHeight * 0.5f)); C.Scale = P.Px(33.f);
				DrawHubTop(C, Hub, P);
				break;
			default:
				C.View = EHubView::Side; C.Origin = FVector2D(OriginX, Top + P.Px(98.f)); C.Scale = P.Px(43.f);
				DrawHubSide(C, Hub, P, Spin);
				break;
			}
		}
	}

	// ---- Télémétrie FFB : échantillons publiés (API 17 : âge, tentative, saturation, statut) ----

	const FLinearColor FfbClippingColor(1.f, 0.58f, 0.29f, 1.f);

	/** Libellé de l'état du retour de force : la ligne `Status` de rg_session_info.ffb_status_labels, publiée par l'hôte (aucun texte écrit ici). */
	FString FfbStatusLabel(const rg_session_info* Session, uint8 Status)
	{
		if (!Session || Session->struct_size < sizeof(rg_session_info) || !Session->ffb_status_labels) return FString();
		TArray<FString> Lines;
		FString(UTF8_TO_TCHAR(Session->ffb_status_labels)).ParseIntoArray(Lines, TEXT("\n"), false);
		return Lines.IsValidIndex(Status) ? Lines[Status] : FString();
	}

	const FLinearColor FfbPanelColor(0.045f, 0.065f, 0.085f, 0.96f), FfbPlotColor(0.023f, 0.037f, 0.055f, 1.f);
	const FLinearColor FfbGridColor(0.20f, 0.28f, 0.36f, 1.f), FfbAxisColor(0.72f, 0.78f, 0.83f, 1.f);
	const FLinearColor FfbRawColor(0.43f, 0.75f, 1.f, 1.f), FfbProcessedColor(0.45f, 0.94f, 0.71f, 1.f), FfbCommandColor(0.79f, 0.72f, 1.f, 1.f);
	const FLinearColor FfbLateralColor(0.98f, 0.85f, 0.35f, 1.f), FfbVerticalColor(0.55f, 0.85f, 0.40f, 1.f), FfbLongitudinalColor(0.95f, 0.50f, 0.75f, 1.f);

	struct FFfbSeries
	{
		bool bHas = false;
		FVector2D Prev;
	};

	/** Graphe : abscisse = âge publié sur 2,5 s, seuls les échantillons de la tentative du dernier ; la valeur NaN coupe la courbe. Échelle lue du panneau. */
	void DrawFfbGraph(const FHudPainter& P, const rg_ffb_sample* Samples, int32 Count, float X, float Y, float Width, float Height,
		bool bCommand, float Scale)
	{
		P.Rect(FfbPlotColor, X, Y, Width, Height);
		const float PlotX = X + P.Px(48.f), PlotY = Y + P.Px(9.f);
		const float PlotW = FMath::Max(1.f, Width - P.Px(55.f)), PlotH = FMath::Max(1.f, Height - P.Px(29.f));
		const float Center = PlotY + PlotH * 0.5f;
		P.Line(FVector2D(PlotX, Center), FVector2D(PlotX + PlotW, Center), FfbGridColor, 1.4f);
		P.Line(FVector2D(PlotX, PlotY), FVector2D(PlotX, PlotY + PlotH), FfbGridColor, 1.f);
		P.Line(FVector2D(PlotX, PlotY + PlotH), FVector2D(PlotX + PlotW, PlotY + PlotH), FfbGridColor, 1.f);

		const FString Unit = bCommand ? TEXT("%") : TEXT("");
		P.Text(FString::Printf(TEXT("+%g%s"), Scale, *Unit), X + P.Px(5.f), PlotY + P.Px(2.f), 11.f, FfbAxisColor);
		P.Text(TEXT("0"), X + P.Px(5.f), Center, 11.f, FfbAxisColor);
		P.Text(FString::Printf(TEXT("-%g%s"), Scale, *Unit), X + P.Px(5.f), PlotY + PlotH - P.Px(12.f), 11.f, FfbAxisColor);
		P.Text(TEXT("-2,5 s"), PlotX, Y + Height - P.Px(16.f), 11.f, FfbAxisColor);
		P.Text(TEXT("0 s"), PlotX + PlotW - P.Px(22.f), Y + Height - P.Px(16.f), 11.f, FfbAxisColor);

		auto Draw = [&](FFfbSeries& Series, float Value, float Xp, const FLinearColor& Color)
		{
			if (FMath::IsNaN(Value))
			{
				Series.bHas = false;
				return;
			}
			const float Yp = Center - FMath::Clamp(Value / Scale, -1.f, 1.f) * PlotH * 0.5f;
			const FVector2D Point(Xp, Yp);
			if (Series.bHas) P.Line(Series.Prev, Point, Color, 1.35f);
			else P.Rect(Color, Xp - 1.f, Yp - 1.f, 2.f, 2.f);
			Series.Prev = Point;
			Series.bHas = true;
		};

		FFfbSeries Raw, Processed, Lateral, Vertical, Longitudinal, Command;
		for (int32 I = 0; I < Count; ++I)
		{
			const rg_ffb_sample& S = Samples[I];
			if (S.attempt != Samples[Count - 1].attempt || S.age_seconds > static_cast<float>(RG_FFB_GRAPH_WINDOW_SECONDS) || S.age_seconds < 0.f) continue;
			const float Xp = PlotX + PlotW - (S.age_seconds / static_cast<float>(RG_FFB_GRAPH_WINDOW_SECONDS)) * PlotW;
			if (bCommand)
			{
				Draw(Command, S.sent_normalized * 100.f, Xp, FfbCommandColor);
				continue;
			}
			Draw(Lateral, S.lateral_nm, Xp, FfbLateralColor);
			Draw(Vertical, S.vertical_nm, Xp, FfbVerticalColor);
			Draw(Longitudinal, S.longitudinal_nm, Xp, FfbLongitudinalColor);
			Draw(Raw, S.raw_torque_nm, Xp, FfbRawColor);
			Draw(Processed, S.processed_torque_nm, Xp, S.saturated ? FfbClippingColor : FfbProcessedColor);
		}
	}

	/** Panneau de télémétrie FFB, haut droite (FfbTelemetryHud.PresentHistory), sur les échantillons et le diagnostic publiés. */
	void DrawFfbPanel(const FHudPainter& P, float W, const rg_frame_view& V, const rg_session_info* Session, const rg_ffb_sample* Samples, int32 Count)
	{
		const float PanelW = P.Px(604.f), Left = W - P.Px(16.f) - PanelW, Top = P.Px(16.f);
		const float Pad = P.Px(16.f), Inner = PanelW - 2.f * Pad;
		const rg_ffb_view& M = V.ffb;

		FString Cadence;
		switch (M.loop_state)
		{
		case 2:
			Cadence = FString::Printf(TEXT("Physique %.0f/%d Hz · lots %.0f Hz · calcul %.2f ms (max %.2f, hors budget %d) · retard de réveil moy. %.3f / max %.2f ms · rattrapages %d · lots abandonnés %d · publication→envoi %.3f / max %.2f ms"),
				M.achieved_hz, M.requested_hz, M.achieved_batch_hz, M.average_calculation_ms, M.max_calculation_ms, M.over_budget_batches,
				M.average_lateness_ms, M.max_lateness_ms, M.catch_up_batches, M.dropped_batches,
				M.publish_to_send_average_ms, M.publish_to_send_max_ms);
			break;
		case 1:
			Cadence = FString::Printf(TEXT("Physique %d Hz · mesure en cours"), M.requested_hz);
			break;
		default:
			Cadence = FString::Printf(TEXT("Sim arrêtée (%d Hz, FFB %d Hz)"), M.simulation_hz, M.feedback_hz);
			break;
		}
		const rg_ffb_sample* Last = Count > 0 ? &Samples[Count - 1] : nullptr;
		const bool bOutdated = Last && Last->age_seconds > static_cast<float>(RG_FFB_MAX_SAMPLE_AGE_SECONDS);
		const FString Head = !Last ? FString(TEXT("En attente du premier échantillon"))
			: bOutdated ? FString(TEXT("Diagnostic périmé")) : FfbStatusLabel(Session, Last->status);
		const FString Latency = M.loop_state == 2
			? FString::Printf(TEXT("   ·   Latence logicielle moy./p99/max (ms) : volant→physique %.2f/%.1f/%.1f · →couple envoyé %.2f/%.1f/%.1f · →image construite %.2f/%.1f/%.1f (écran et actionneur non compris)"),
				M.wheel_to_physics_average_ms, M.wheel_to_physics_p99_ms, M.wheel_to_physics_max_ms,
				M.wheel_to_torque_average_ms, M.wheel_to_torque_p99_ms, M.wheel_to_torque_max_ms,
				M.wheel_to_image_average_ms, M.wheel_to_image_p99_ms, M.wheel_to_image_max_ms)
			: FString();
		const FString Status = FrNumber(Head + TEXT("   ·   ") + Cadence + Latency + FString::Printf(TEXT("   ·   FFB cible %d Hz"), M.effective_feedback_hz)
			+ (Last ? FString::Printf(TEXT("   ·   Pas FFB sautés %lld"), static_cast<long long>(Last->missed_samples)) : FString())
			+ FString::Printf(TEXT("   ·   Peluche %.2f m/s"), FVector(V.keychain.velocity_mps.x, V.keychain.velocity_mps.y, V.keychain.velocity_mps.z).Size()));
		const TArray<FString> StatusLines = P.Wrap(Status, 12.f, Inner);

		float RawPeak = 0.f, ProcessedPeak = 0.f;
		int32 Valid = 0, Clipping = 0;
		for (int32 I = 0; I < Count; ++I)
		{
			if (Samples[I].attempt != Last->attempt || Samples[I].age_seconds > static_cast<float>(RG_FFB_GRAPH_WINDOW_SECONDS)) continue;
			if (FMath::IsNaN(Samples[I].raw_torque_nm)) continue;
			if (Samples[I].saturated) ++Clipping;
			RawPeak = FMath::Max(RawPeak, FMath::Abs(Samples[I].raw_torque_nm));
			const float Processed = Samples[I].processed_torque_nm;
			ProcessedPeak = FMath::Max(ProcessedPeak, FMath::IsNaN(Processed) ? 0.f : FMath::Abs(Processed));
			++Valid;
		}
		const FString Stats = Valid > 0
			? FrNumber(FString::Printf(TEXT("Pics  %.2f brut / %.2f traité N·m   ·   Saturation  %.1f %%"), RawPeak, ProcessedPeak, 100.f * Clipping / Valid))
			: TEXT("Pics et saturation en attente d’un couple valide");
		const float TorqueScale = FMath::Max(1.f, FMath::CeilToFloat(FMath::Max(RawPeak, ProcessedPeak)));

		const FString Command = Last && !bOutdated && !FMath::IsNaN(Last->sent_normalized)
			? FrNumber(FString::Printf(TEXT("Consigne envoyée  %+.1f %%"), Last->sent_normalized * 100.f))
			: FString(TEXT("Consigne envoyée  —  (indisponible ou périmée)"));
		const FString Measured = Last && !bOutdated && !FMath::IsNaN(Last->measured_torque_nm)
			? FrNumber(FString::Printf(TEXT("Couple mesuré à la base  %+.2f N·m"), Last->measured_torque_nm))
			: FString(TEXT("Couple réel à la base indisponible avec cette sortie."));

		// Relevé des dégâts (FfbTelemetryHud.PresentDamage) : valeurs brutes du bloc damage de la vue, même texte que Godot.
		const rg_damage_view& D = V.damage;
		const FString DamageLine = FrNumber(FString::Printf(TEXT("Dégâts  moteur %.0f %%   ·   liquide %.0f %%   ·   crémaillère %.1f°   ·   roues cassées %d   ·   moteur serré %s   ·   voyant %s"),
			D.engine_damage01 * 100.f, D.coolant_fraction01 * 100.f, FMath::RadiansToDegrees(D.rack_offset_rad), static_cast<int32>(D.broken_wheel_mask),
			D.engine_seized != 0 ? TEXT("oui") : TEXT("non"), D.damage_warning != 0 ? TEXT("oui") : TEXT("non")));
		FString CrushLine = TEXT("Écrasement (m) ");
		for (int32 Zone = 0; Zone < 10; ++Zone) CrushLine += FString::Printf(TEXT("  %.3f"), D.crush_meters.items[Zone]);
		CrushLine = FrNumber(CrushLine);

		const float TorqueH = P.Px(145.f), CommandH = P.Px(92.f);
		const float Height = P.Px(12.f) + P.Px(32.f) + StatusLines.Num() * P.Px(17.f) + P.Px(17.f) + P.Px(17.f) + P.Px(17.f) + P.Px(17.f) + P.Px(17.f) + P.Px(6.f)
			+ TorqueH + P.Px(6.f) + P.Px(17.f) + P.Px(6.f) + CommandH + P.Px(12.f);
		P.Rect(FfbPanelColor, Left, Top, PanelW, Height);

		float Y = Top + P.Px(12.f);
		P.Text(TEXT("Télémétrie FFB"), Left + Pad, Y, 21.f, ColWhite);
		Y += P.Px(32.f);
		for (const FString& Line : StatusLines)
		{
			P.Text(Line, Left + Pad, Y, 12.f, ColGrey);
			Y += P.Px(17.f);
		}
		P.Text(Stats, Left + Pad, Y, 12.f, ColGrey);
		Y += P.Px(17.f);
		P.Text(Measured, Left + Pad, Y, 12.f, ColGrey);
		Y += P.Px(17.f);
		P.Text(DamageLine, Left + Pad, Y, 12.f, ColGrey);
		Y += P.Px(17.f);
		P.Text(CrushLine, Left + Pad, Y, 12.f, ColGrey);
		Y += P.Px(17.f);
		P.Text(TEXT("Couple (N·m)   ·   brut en bleu, traité en vert   ·   efforts latéraux en jaune, charge et route en vert clair, freinage et motricité en rose"),
			Left + Pad, Y, 11.f, ColLegend);
		Y += P.Px(23.f);
		DrawFfbGraph(P, Samples, Count, Left + Pad, Y, Inner, TorqueH, false, TorqueScale);		Y += TorqueH + P.Px(6.f);
		P.Text(Command, Left + Pad, Y, 12.f, ColGrey);
		Y += P.Px(23.f);
		DrawFfbGraph(P, Samples, Count, Left + Pad, Y, Inner, CommandH, true, 100.f);
	}

	/**
	 * Relevé des grandeurs brutes de la vue (FfbTelemetryHud.PresentReadout) que les autres panneaux n'affichent qu'après calcul de l'hôte :
	 * rapport, régime, braquage, chrono de spéciale, météo, pneus, masses émises et débits de gerbe par roue, caisse, cadran du tableau de bord.
	 * Affiché avec le panneau de télémétrie, sous le panneau de gauche.
	 */
	void DrawViewReadout(const FHudPainter& P, const rg_frame_view& V)
	{
		TArray<FString> Lines;
		const rg_stage_view& Stage = V.stage;
		Lines.Add(FString::Printf(TEXT("Vue  rapport %d   ·   régime %.0f   ·   braquage %.2f   ·   volant %.1f°   ·   échappement %d   ·   feu stop %d   ·   spéciale %d (drapeaux %d, écart %d, meilleur %d)  %.2f s"),
			V.dynamics.gear, V.dynamics.engine_rpm, V.inputs.steering01, FMath::RadiansToDegrees(V.wheels.items[0].steer_radians),
			static_cast<int32>(V.dynamics.backfire_active), static_cast<int32>(V.dynamics.brake_light_on),
			Stage.state, static_cast<int32>(Stage.flags), static_cast<int32>(Stage.has_delta), static_cast<int32>(Stage.has_best), Stage.elapsed_seconds));
		Lines.Add(FString::Printf(TEXT("Spéciale  écart %.2f   meilleur %.2f   avancement %.0f %%   contrôles %d/%d   rejeu %.0f %%"),
			Stage.delta_seconds, Stage.best_seconds, Stage.progress01 * 100.f, Stage.checkpoints_passed, Stage.checkpoint_count, V.replay.stage_progress * 100.f));
		const rg_weather_view& Weather = V.weather;
		Lines.Add(FString::Printf(TEXT("Météo  air %.1f °C   pluie %.1f mm/h   ciel couvert %.2f   composé %s   HUD %d  tendance %d  eau %d   strie %.2f m   film : pluie %.2f flux %.2f fusion %.2f"),
			Weather.air_temperature_c, Weather.rain_rate_mm_per_hour, Weather.cloud_cover01, *Utf8Field(Weather.tire_compound.items),
			static_cast<int32>(Weather.hud_visible), Weather.hud_trend, Weather.hud_water_level, V.weather_fx.rain_streak_meters,
			V.surface.water_film.rain_gain, V.surface.water_film.flow_gain, V.surface.water_film.merge_gain));
		const rg_tyres_view& Tyres = V.tyres;
		Lines.Add(FString::Printf(TEXT("Pneus  pression %.2f %.2f %.2f %.2f bar   disques %.0f %.0f %.0f %.0f °C   cellule %.1f"),
			Tyres.pressure_bar.x, Tyres.pressure_bar.y, Tyres.pressure_bar.z, Tyres.pressure_bar.w,
			Tyres.brake_disc_temperature_c.x, Tyres.brake_disc_temperature_c.y, Tyres.brake_disc_temperature_c.z, Tyres.brake_disc_temperature_c.w,
			Tyres.cells.items[0].x));
		for (int32 Wheel = 0; Wheel < 4; ++Wheel)
		{
			const rg_tire_emission_view& Emitted = V.tyres.emissions.items[Wheel];
			const rg_emission_spawn_view& Spawned = V.effects.spawns.items[Wheel];
			const rg_soil_style_view& Style = V.effects.styles.items[Wheel];
			const rg_spray_wheel_view& Spray = V.spray_cars.items[0].wheels.items[Wheel];
			Lines.Add(FString::Printf(TEXT("Roue %d  gomme %.4f kg  vapeur %.4f  eau %.4f  poussière %.4f  débris %.4f   gerbe étrave %.3f jet %.3f kg/s   grain %.4f kg"),
				Wheel, Emitted.rubber_smoke_kg, Emitted.steam_kg, Emitted.water_spray_kg, Emitted.soil_dust_kg, Emitted.soil_debris_kg,
				Spray.bow_kg_per_s, Spray.jet_kg_per_s, Style.grain_kg));
			Lines.Add(FString::Printf(TEXT("        nombres  fumée %d vapeur %d poussière %d débris %d herbe %d nappes %d mottes %d proue %d jet %d brume %d   style  motte %.3f brin %.4f kg   éjection %.1f %.1f %.1f m/s  sol %d"),
				Spawned.smoke, Spawned.steam, Spawned.dust, Spawned.debris, Spawned.grass, Spawned.sheets, Spawned.clods,
				V.effects.spray_bow_spawns.items[Wheel], V.effects.spray_jet_spawns.items[Wheel], V.effects.spray_puff_spawn,
				Style.size_meters, Style.grass_grain_kg, Emitted.ejection_velocity.x, Emitted.ejection_velocity.y, Emitted.ejection_velocity.z, Emitted.surface));
		}
		const rg_body_motion_view& Motion = V.dynamics.motion;
		const rg_vec3& Flow = V.spray_cars.items[0].velocity;
		Lines.Add(FString::Printf(TEXT("Caisse  force spécifique %.2f %.2f %.2f m/s² (valide %d)   vitesse %.1f %.1f %.1f m/s   flux %.1f %.1f %.1f   ancre capot %.2f %.2f %.2f"),
			Motion.specific_force.x, Motion.specific_force.y, Motion.specific_force.z, static_cast<int32>(Motion.is_valid),
			Motion.velocity.x, Motion.velocity.y, Motion.velocity.z, Flow.x, Flow.y, Flow.z,
			V.body_anchors.hood.x, V.body_anchors.hood.y, V.body_anchors.hood.z));
		Lines.Add(FString::Printf(TEXT("Brume  %d bouffée(s), voiture émettrice de la première %d   semis  blocs %d billes %d débris %d   vue  mouvement %.0f %%  rétroviseur personnalisé %d"),
			V.spray_puff_count, V.spray_puff_count > 0 ? V.spray_puffs.items[0].car : -1, V.scatter.chunk_count, V.scatter.marble_count, V.scatter.debris_count,
			V.view.view_motion_percent, static_cast<int32>(V.view.mirrors.items[0].custom)));
		FString Dash = FString::Printf(TEXT("Tableau de bord  %d page(s) :"), static_cast<int32>(V.dash_screen.page_count));
		for (int32 Slot = 0, Shown = 0; Slot < 32 && Shown < 8; ++Slot)
		{
			const rg_dash_slot_view& Item = V.dash_screen.slots.items[Slot];
			if (Item.present == 0) continue;
			Dash += FString::Printf(TEXT("  %s=%.1f"), *Utf8Field(Item.text.items), Item.value);
			++Shown;
		}
		Lines.Add(Dash);
		FString DashWheelLine = FString::Printf(TEXT("        écart %.2f s (présent %d)  roues :"), V.dash_screen.delta_seconds, static_cast<int32>(V.dash_screen.delta_present));
		for (int32 Wheel = 0; Wheel < 4; ++Wheel)
		{
			const rg_dash_wheel_view& Tyre = V.dash_screen.wheels.items[Wheel];
			DashWheelLine += FString::Printf(TEXT("  %s/%s/%s usure %.2f (%d) plat %d"), *Utf8Field(Tyre.temp.items), *Utf8Field(Tyre.pressure.items), *Utf8Field(Tyre.brake.items),
				Tyre.wear_bar01, static_cast<int32>(Tyre.wear_present), static_cast<int32>(Tyre.flat_spot));
		}
		Lines.Add(DashWheelLine);
		FString Signals = FString::Printf(TEXT("Signaux  masque %llx :"), static_cast<unsigned long long>(V.dashboard.available_mask));
		for (int32 Signal = 0; Signal < static_cast<int32>(UE_ARRAY_COUNT(V.dashboard.values.items)); ++Signal)
			if ((V.dashboard.available_mask >> Signal) & 1) Signals += FString::Printf(TEXT(" %.0f"), V.dashboard.values.items[Signal]);
		Lines.Add(Signals);

		const float Left = P.Px(18.f), Top = P.Px(360.f), Step = P.Px(15.f), Width = P.Px(1180.f);
		P.Rect(FfbPanelColor, Left, Top, Width, Step * Lines.Num() + P.Px(12.f));
		float Y = Top + P.Px(6.f);
		for (const FString& Line : Lines)
		{
			P.Text(FrNumber(Line), Left + P.Px(8.f), Y, 11.f, ColGrey);
			Y += Step;
		}
	}

	/** Bandeau du rejeu : état, avertissement et aide ; fin de rejeu au centre. Textes publiés par l'hôte. */
	void DrawReplayBanner(const FHudPainter& P, float W, float H, const rg_frame_view& V, FRacingHudTexts& Texts)
	{
		if (V.replay.active == 0) return;
		const FString& Status = Texts.Utf8(FRacingHudTexts::EField::ReplayStatus, V.hud.replay_status.items);
		const FString& Warning = Texts.Utf8(FRacingHudTexts::EField::ReplayWarning, V.hud.replay_warning.items);
		const FString& Help = Texts.Utf8(FRacingHudTexts::EField::ReplayHelp, V.hud.replay_help.items);
		const float Width = P.Px(600.f), Left = (W - Width) * 0.5f, Top = P.Px(12.f), Pad = P.Px(14.f);
		static const TArray<FString> NoLines;
		const TArray<FString>& WarningLines = Warning.IsEmpty() ? NoLines
			: Texts.Wrapped(FRacingHudTexts::EWrap::ReplayWarning, Warning, P.Px(560.f), [&] { return P.Wrap(Warning, 13.f, P.Px(560.f)); });
		const float Height = P.Px(8.f) + P.Px(26.f) + WarningLines.Num() * P.Px(18.f) + (Help.IsEmpty() ? 0.f : P.Px(18.f)) + P.Px(8.f);
		P.Rect(ColPanel, Left, Top, Width, Height);
		float Y = Top + P.Px(8.f);
		P.Text(Status, Left + Pad, Y, 18.f, FLinearColor(0.78f, 0.93f, 0.72f, 1.f));
		Y += P.Px(26.f);
		for (const FString& Line : WarningLines)
		{
			P.Text(Line, Left + Pad, Y, 13.f, FLinearColor(1.f, 0.76f, 0.61f, 1.f));
			Y += P.Px(18.f);
		}
		if (!Help.IsEmpty()) P.Text(Help, Left + Pad, Y, 12.f, ColGrey);
		if (V.hud.replay_ended != 0)
		{
			P.Text(ReplayEndedTitleText, W * 0.5f, H * 0.5f - P.Px(42.f), 34.f, ColWhite, EHudAlign::Center, true);
			P.Text(ReplayEndedHintText, W * 0.5f, H * 0.5f + P.Px(4.f), 34.f, ColWhite, EHudAlign::Center, true);
		}
	}

	/** Disque plein (feux de départ) : éventail de triangles. */
	void DrawDisc(const FHudPainter& P, float Cx, float Cy, float Radius, const FLinearColor& C)
	{
		constexpr int32 Segments = 24;
		FVector2D Previous(Cx + Radius, Cy);
		for (int32 I = 1; I <= Segments; ++I)
		{
			const float Angle = 2.f * UE_PI * I / Segments;
			const FVector2D Next(Cx + Radius * FMath::Cos(Angle), Cy + Radius * FMath::Sin(Angle));
			P.Triangle(FVector2D(Cx, Cy), Previous, Next, C);
			Previous = Next;
		}
	}

	/**
	 * Course (FrameView.Race) : feux, bandeau, position, tour, écarts et tour du classement, tous textes publiés par l'hôte.
	 * Disposition en proportion de la hauteur H, identique à celle de l'autre client.
	 */
	void DrawRace(const FHudPainter& P, float W, float H, const rg_race_hud_view& R, FRacingHudTexts& Texts)
	{
		if (R.visible == 0) return;
		const float RefH = ReferenceHeight;   // fractions de h exprimées en pixels de référence (le dessin multiplie par S)
		if (R.lights_visible != 0)
		{
			const float Diameter = 0.05f * H, Pitch = 0.065f * H, CenterY = 0.12f * H;
			const FLinearColor Lit(0.92f, 0.08f, 0.06f, 1.f), Off(0.14f, 0.14f, 0.15f, 1.f);
			for (int32 I = 0; I < 5; ++I)
				DrawDisc(P, W * 0.5f + (I - 2) * Pitch, CenterY, Diameter * 0.5f, I < R.lights_on ? Lit : Off);
		}
		if (R.banner_visible != 0)
		{
			const FString& Banner = Texts.Utf8(FRacingHudTexts::EField::RaceBanner, R.banner.items);
			const float Size = 0.04f * RefH;
			const FVector2D Extent = P.Measure(Banner, Size);
			const float PadX = P.Px(14.f), PadY = P.Px(4.f), Top = 0.22f * H - Extent.Y * 0.5f;
			if (!Banner.IsEmpty()) P.Rect(FLinearColor(0.f, 0.f, 0.f, 0.5f), (W - Extent.X) * 0.5f - PadX, Top - PadY, Extent.X + 2.f * PadX, Extent.Y + 2.f * PadY);
			P.Text(Banner, W * 0.5f, Top, Size, HudColor(R.banner_color), EHudAlign::Center);
		}
		{
			const float Margin = 0.02f * H;
			float Y = Margin;
			const FString* Rows[4] = {
				&Texts.Utf8(FRacingHudTexts::EField::RacePosition, R.position.items), &Texts.Utf8(FRacingHudTexts::EField::RaceLap, R.lap.items),
				&Texts.Utf8(FRacingHudTexts::EField::RaceGap, R.gap_ahead.items), &Texts.Utf8(FRacingHudTexts::EField::RacePenalty, R.penalty.items) };
			const float Sizes[4] = { 0.045f * RefH, 0.045f * RefH, 0.025f * RefH, 0.025f * RefH };
			const FLinearColor Colors[4] = { ColWhite, ColWhite, ColSteering, ColOrange };
			for (int32 I = 0; I < 4; ++I)
			{
				if (Rows[I]->IsEmpty()) continue;
				P.Text(*Rows[I], W - Margin, Y, Sizes[I], Colors[I], EHudAlign::Right, true);
				Y += Sizes[I] * P.S * 1.3f;
			}
		}
		const int32 Count = FMath::Min<int32>(R.standings_count, FRacingHudTexts::RaceLineCount);
		if (R.standings_visible != 0 && Count > 0)
		{
			// Police monospace simulée : chaque caractère dans sa cellule (les polices du canvas sont proportionnelles).
			const float Size = 0.022f * RefH, Pad = P.Px(8.f);
			const float Cell = P.Measure(TEXT("0"), Size).X, LineHeight = P.Measure(TEXT("0"), Size).Y * 1.1f;
			int32 Columns = 0;
			for (int32 I = 0; I < Count; ++I)
				Columns = FMath::Max(Columns, Texts.Utf8(FRacingHudTexts::RaceLine(I), R.standings_lines.items[I].items).Len());
			const float Left = 0.02f * H, Top = 0.25f * H;
			P.Rect(FLinearColor(0.f, 0.f, 0.f, 0.4f), Left, Top, Columns * Cell + 2.f * Pad, Count * LineHeight + 2.f * Pad);
			for (int32 I = 0; I < Count; ++I)
			{
				const FString& Line = Texts.Utf8(FRacingHudTexts::RaceLine(I), R.standings_lines.items[I].items);
				const FLinearColor& C = I == R.standings_highlight ? ColYellow : ColTireTitle;
				static FString Glyph(TEXT(" "));   // un seul caractère réécrit sur place : aucune allocation par image
				for (int32 Column = 0; Column < Line.Len(); ++Column)
				{
					if (Line[Column] == TEXT(' ')) continue;
					Glyph[0] = Line[Column];
					P.Text(Glyph, Left + Pad + Column * Cell, Top + Pad + I * LineHeight, Size, C);
				}
			}
		}
	}

	/** Valeur absente (équivalent du null de la publication du solveur côté Godot). */
	const float NotANumber = std::numeric_limits<float>::quiet_NaN();
}

namespace
{
	/** Vitesses de lecture proposées, dans l'ordre des touches Page bas (plus lent) et Page haut (plus rapide). */
	constexpr double ReplaySpeeds[] = {0.25, 0.5, 1.0, 2.0, 4.0};
	constexpr int32 ReplayPause = 0, ReplayFaster = 1, ReplaySlower = 2, ReplayRestartKind = 4;
}

void ARacingHud::ReplayTogglePause()
{
	if (const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr)
		if (URacingHostSubsystem* Host = Instance->GetSubsystem<URacingHostSubsystem>()) Host->SendReplayCommand(ReplayPause);
}

void ARacingHud::ReplaySetSpeed(int32 Index)
{
	const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr;
	URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
	const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
	if (!View) return;
	Index = FMath::Clamp(Index, 0, UE_ARRAY_COUNT(ReplaySpeeds) - 1);
	int32 Current = INDEX_NONE;
	for (int32 I = 0; I < UE_ARRAY_COUNT(ReplaySpeeds); ++I)
		if (FMath::Abs(ReplaySpeeds[I] - View->replay.time_scale) < 1e-9) Current = I;
	for (; Current >= 0 && Current < Index; ++Current) Host->SendReplayCommand(ReplayFaster);
	for (; Current > Index; --Current) Host->SendReplayCommand(ReplaySlower);
}

void ARacingHud::ReplayRestart()
{
	if (const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr)
		if (URacingHostSubsystem* Host = Instance->GetSubsystem<URacingHostSubsystem>()) Host->SendReplayCommand(ReplayRestartKind);
}

void ARacingHud::DrawHUD()
{
	Super::DrawHUD();
	if (RacingCapture::IsRequested() || RacingReplayRender::IsRequested()) return;   // capture et rendu de rejeu : rien dessiné
	if (!Canvas || !GEngine) return;
	// Dessiné en sortie de fonction, donc par-dessus le HUD (télémétrie FFB, suspensions en haut à droite), mode photo compris.
	ON_SCOPE_EXIT
	{
		if (RacingRender::Setting(RG_HOST_RENDER_SETTING_PERF_OVERLAY) != 1) return;
		RacingPerfOverlay::Tick(FApp::GetDeltaTime());
		RacingPerfOverlay::Draw(Canvas, Canvas->SizeY / ReferenceHeight);
	};

	const FHudPainter P{ *this, Canvas, GEngine->GetMediumFont(), GEngine->GetLargeFont(), Canvas->SizeY / ReferenceHeight };
	const float W = Canvas->SizeX, H = Canvas->SizeY;
	const URacingHostSubsystem* Host = nullptr;
	if (const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr)
		Host = Instance->GetSubsystem<URacingHostSubsystem>();

	// Mode photo : HUD entièrement masqué, une seule ligne en bas ; capture à chaque changement de CaptureSerial.
	if (Host)
		if (const rg_frame_view* PhotoView = Host->GetLastView(); PhotoView && PhotoView->photo.active != 0)
		{
			const rg_photo_view& Ph = PhotoView->photo;
			if (!bPhotoWasActive) { bPhotoWasActive = true; PhotoSerial = Ph.capture_serial; }
			const double Now = FPlatformTime::Seconds();
			if (Ph.capture_serial != PhotoSerial)
			{
				PhotoSerial = Ph.capture_serial;
				const FString Dir = FPlatformMisc::GetEnvironmentVariable(TEXT("USERPROFILE")) / TEXT("Pictures") / TEXT("RacingGame");
				IFileManager::Get().MakeDirectory(*Dir, true);
				FScreenshotRequest::RequestScreenshot(Dir / (TEXT("racinggame-") + FDateTime::Now().ToString(TEXT("%Y%m%d-%H%M%S")) + TEXT(".png")), false, false);   // sans interface : la ligne n'est pas capturée
				PhotoSavedUntil = Now + 2.0;
				return;   // ligne masquée pour cette image
			}
			// F11 : touche du mode photo, absente du contrat de frontière (FrameView.Photo) : texte fixe côté client.
			FString Line = FString::Printf(TEXT("Photo · %.0f mm · f/%.1f · %+.1f IL — Entrée : capturer · F11 : quitter"), Ph.focal_mm, Ph.f_number, Ph.exposure_ev);
			if (Now < PhotoSavedUntil) Line += TEXT(" · Enregistré");
			P.Text(Line, W * 0.5f, H - P.Px(40.f), 20.f, ColWhite, EHudAlign::Center, true);
			return;
		}
		else bPhotoWasActive = false;

	// Messages de l'hôte (hors maquette Godot) : état natif, avis, en haut puis en bas.
	if (Host && !Host->GetStatusMessage().IsEmpty())
		P.Text(Host->GetStatusMessage(), W * 0.5f, P.Px(20.f), 24.f, ColYellow, EHudAlign::Center, true);
	if (Host)
	{
		const FString Notice = Host->GetNotice();
		if (!Notice.IsEmpty()) P.Text(Notice, W * 0.5f, H - P.Px(110.f), 20.f, ColWhite, EHudAlign::Center, true);
	}

	const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
	if (!View) return;
	const rg_frame_view& V = *View;
	if (V.pause_state == RG_PAUSE_RUNNING) RacingPerf::ForceCockpit(Host, V);   // -rgcockpit=1 (diagnostic)
	if (V.pause_state == RG_PAUSE_RUNNING) RacingPerf::Sample(static_cast<float>(FApp::GetDeltaTime()));   // conduite seule

	// Bandeau de pause (MinimalHud.PresentPause).
	P.Text(Texts.Pause(V.pause_state, V.resume_countdown), W * 0.5f, P.Px(160.f), 28.f, ColWhite, EHudAlign::Center, true);

	// Bandeau de panne (MinimalHud.ShowFault) : état de la simulation arrêtée.
	if (V.health.faulted != 0)
	{
		const FString Step = V.health.fault_tick >= 0 ? FString::Printf(TEXT(" (pas %lld)"), V.health.fault_tick) : FString();
		P.Text(FString(TEXT("Simulation arrêtée — Maj+Échap : quitter")) + Step, W * 0.5f, P.Px(90.f), 20.f, ColOrange, EHudAlign::Center, true);
		const FString Detail = Host->GetFaultDetail();
		if (!Detail.IsEmpty()) P.Text(Detail, W * 0.5f, P.Px(116.f), 20.f, ColOrange, EHudAlign::Center, true);
	}

	// Course : feux, bandeau, position, tour, écarts, classement (FrameView.Race).
	DrawRace(P, W, H, V.race, Texts);

	// Rejeu, suspensions, télémétrie FFB : données publiées seulement.
	DrawReplayBanner(P, W, H, V, Texts);
	if (V.inputs.suspension_hub_visible != 0 && V.dynamics.hub.present != 0)
		DrawHubSuspension(P, W, V, SpinRadians, GetWorld() ? GetWorld()->GetDeltaSeconds() : 0.f);
	if (V.telemetry_panel_visible != 0)
	{
		if (FfbSamples.Num() != RG_FFB_TELEMETRY_CAPACITY) FfbSamples.SetNumUninitialized(RG_FFB_TELEMETRY_CAPACITY);
		const int32 Count = FMath::Max(0, Host->CopyFfbTelemetry(FfbSamples.GetData(), FfbSamples.Num()));
		DrawFfbPanel(P, W, V, Host->GetSessionInfo(), FfbSamples.GetData(), Count);
		DrawViewReadout(P, V);
	}

	// Panneau de télémétrie, haut gauche (MinimalHud.Present, PresentWeather, PresentFuel).
	{
		const rg_stage_view& Stage = V.stage;
		const bool bSimulation = (Stage.flags & 4) != 0;
		const FString& Diagnostic = Texts.Utf8(FRacingHudTexts::EField::GearDiagnostic, V.gear_diagnostic.items);
		const FString& Transmission = TransmissionNames[V.transmission == 1 || V.transmission == 2 ? V.transmission : 0];
		const FString& Status = !bSimulation ? PhysicsInactiveText : Diagnostic.IsEmpty() ? Transmission : Diagnostic;

		const FString& Aero = Texts.Aero(V.tyres);
		const FString& Fuel = Texts.Utf8(FRacingHudTexts::EField::Fuel, V.hud.fuel.items);
		static const FString NoText;
		const FString& Weather = V.hud.weather_visible != 0 ? Texts.Utf8(FRacingHudTexts::EField::Weather, V.hud.weather.items) : NoText;

		// Lignes par référence : aucune copie de chaîne par image ; pas de tas pour une dizaine de lignes.
		struct FRow { const FString* Text; float Size; FLinearColor Color; };
		TArray<FRow, TInlineAllocator<16>> Rows;
		Rows.Add({ &Texts.Utf8(FRacingHudTexts::EField::Speed, V.hud.speed.items), 28.f, ColWhite });
		Rows.Add({ &Texts.Utf8(FRacingHudTexts::EField::Rpm, V.hud.rpm.items), 16.f, ColAmber });
		Rows.Add({ &Texts.Utf8(FRacingHudTexts::EField::Gear, V.hud.gear.items), 16.f, ColAmber });
		// Heure locale du circuit (mode Date seulement), même ligne que la spéciale : HH:mm arrondi à la minute.
		Rows.Add({ &Texts.StageLine(V.hud.stage, V.sky.mode == 1 ? FMath::RoundToInt(V.sky.local_minutes) % 1440 : -1), 16.f, ColMint });
		for (const FString& Part : Texts.Wrapped(FRacingHudTexts::EWrap::Status, Status, P.Px(282.f), [&] { return P.Wrap(Status, 12.f, P.Px(282.f)); }))
			Rows.Add({ &Part, 12.f, ColGrey });
		if (!Aero.IsEmpty()) Rows.Add({ &Aero, 11.f, ColSky });
		if (!Fuel.IsEmpty()) Rows.Add({ &Fuel, 12.f, HudColor(V.hud.fuel_color) });
		// Push-to-pass et charge hybride publiés par l'hôte ; ligne absente sans ces blocs.
		const FString& Powertrain = Texts.Powertrain(V.powertrain);
		if (!Powertrain.IsEmpty()) Rows.Add({ &Powertrain, 11.f, ColAmber });
		if (!Weather.IsEmpty()) Rows.Add({ &Weather, 12.f, ColSky });

		const float PanelX = P.Px(18.f), PanelY = P.Px(18.f);
		float Content = 0.f;
		for (const FRow& Row : Rows) Content += P.Px(Row.Size + 5.f);
		Content += P.Px(4.f) * (Rows.Num() - 1);
		const float PanelHeight = FMath::Max(P.Px(142.f), Content + P.Px(18.f));
		P.Rect(ColPanel, PanelX, PanelY, P.Px(310.f), PanelHeight);
		float RowY = PanelY + P.Px(9.f);
		for (const FRow& Row : Rows)
		{
			P.Text(*Row.Text, PanelX + P.Px(14.f), RowY, Row.Size, Row.Color);
			RowY += P.Px(Row.Size + 5.f + 4.f);
		}
	}

	// Panneau des pneus, bas droite (MinimalHud.PresentTireShape, TireUDisplay, PresentTireTemperatures), masqué par l'option « hud.tyres ».
	if (V.inputs.tyres_hud_visible != 0)
	{
		const float PanelX = W - P.Px(292.f), PanelY = H - P.Px(214.f);
		P.Rect(ColTirePanel, PanelX, PanelY, P.Px(274.f), P.Px(196.f));
		P.Text(TireTitleText, PanelX + P.Px(10.f), PanelY + P.Px(7.f), 11.f, ColTireTitle);

		const bool bMeans = (V.tyres.presence & 1) != 0, bWear = (V.tyres.presence & (1 << 2)) != 0;
		const bool bCells = (V.tyres.presence & (1 << 4)) != 0, bFlat = (V.tyres.presence & (1 << 5)) != 0;
		const float Optimal[4] = { V.tyres.optimal_temperature_c.x, V.tyres.optimal_temperature_c.y, V.tyres.optimal_temperature_c.z, V.tyres.optimal_temperature_c.w };
		const bool bFrontWindow = bCells && FMath::IsFinite(Optimal[0]) && FMath::IsFinite(Optimal[1]) && Optimal[0] < Optimal[1];
		const bool bRearWindow = bCells && FMath::IsFinite(Optimal[2]) && FMath::IsFinite(Optimal[3]) && Optimal[2] < Optimal[3];
		const float Temps[4] = { V.tyres.temperature_c.x, V.tyres.temperature_c.y, V.tyres.temperature_c.z, V.tyres.temperature_c.w };
		const float Wears[4] = { V.tyres.wear01.x, V.tyres.wear01.y, V.tyres.wear01.z, V.tyres.wear01.w };
		const float Flats[4] = { V.tyres.flat_spot_depth_mm.x, V.tyres.flat_spot_depth_mm.y, V.tyres.flat_spot_depth_mm.z, V.tyres.flat_spot_depth_mm.w };

		for (int32 Wheel = 0; Wheel < 4; ++Wheel)
		{
			const float RowY = PanelY + P.Px(24.f) + P.Px(34.f) * Wheel;

			P.Text(TireNames[Wheel], PanelX + P.Px(10.f), RowY + P.Px(9.f), 9.f, ColTireCorner);

			FLinearColor LaneColor[Lanes];
			for (int32 Lane = 0; Lane < Lanes; ++Lane)
				LaneColor[Lane] = HudColor(V.hud.tire_bands.items[Wheel * Lanes + Lane]);
			DrawTire(P, V.tyres.shapes.items[Wheel], LaneColor, PanelX + P.Px(42.f), RowY + P.Px(2.f), P.Px(65.f), P.Px(28.f));

			const float Mean = bMeans ? Temps[Wheel] : NotANumber;
			const bool bMeanValid = FMath::IsFinite(Mean);
			const FLinearColor MeanColor = HudColor(V.hud.tire_tiles.items[Wheel]);
			P.Text(Texts.TyreTemperature(Wheel, bMeanValid ? Mean : NotANumber), PanelX + P.Px(148.f), RowY + P.Px(9.f), 9.f, MeanColor, EHudAlign::Right);

			const float Wear = bWear && FMath::IsFinite(Wears[Wheel]) ? FMath::Clamp(Wears[Wheel], 0.f, 1.f) : NotANumber;
			const float FlatMm = bFlat && FMath::IsFinite(Flats[Wheel]) ? Flats[Wheel] : NotANumber;
			const bool bShowFlat = FlatMm > 0.1f;
			bool bShowFlatText = false;
			const FString& WearText = Texts.TyreWear(Wheel, Wear, FlatMm, bShowFlatText);
			P.Text(WearText, PanelX + P.Px(192.f), RowY + P.Px(9.f), 9.f, bShowFlat ? ColOrange : ColWear, EHudAlign::Right);
		}

		const float OptimalY = PanelY + P.Px(162.f);
		P.Text(Texts.OptimalWindows(bFrontWindow, bRearWindow, Optimal), PanelX + P.Px(10.f), OptimalY, 8.f, ColOptimal);
		P.Text(TireLegendText, PanelX + P.Px(10.f), OptimalY + P.Px(14.f), 7.f, ColLegend);
	}

	// Barres de commande, bas centre (InputBars) : volant, pédales. Visibles seulement avec l'aide aux commandes.
	if (V.inputs.input_hud_visible != 0)
	{
		const float CenterX = W * 0.5f, TopY = H - P.Px(132.f);
		const float Fraction = V.hud.steering_fraction * 100.f;
		const float StartX = CenterX - P.Px(77.f);

		P.Text(SteeringTitleText, StartX, TopY + P.Px(2.f), 9.f, ColWhite);
		const float LeftBarX = StartX + P.Px(48.f), RightBarX = StartX + P.Px(106.f);
		P.Rect(ColBarBack, LeftBarX, TopY + P.Px(4.f), P.Px(48.f), P.Px(10.f));
		P.Rect(ColBarBack, RightBarX, TopY + P.Px(4.f), P.Px(48.f), P.Px(10.f));
		const float LeftFill = FMath::Max(0.f, Fraction) * 0.48f, RightFill = FMath::Max(0.f, -Fraction) * 0.48f;
		P.Rect(ColSteeringBar, LeftBarX + P.Px(48.f) - P.Px(LeftFill), TopY + P.Px(4.f), P.Px(LeftFill), P.Px(10.f));
		P.Rect(ColSteeringBar, RightBarX, TopY + P.Px(4.f), P.Px(RightFill), P.Px(10.f));
		P.Rect(ColCenterMark, StartX + P.Px(100.f), TopY + P.Px(2.f), P.Px(2.f), P.Px(14.f));

		P.Text(Texts.SteeringLine(V.hud),
			CenterX, TopY + P.Px(23.f), 9.f, ColSteering, EHudAlign::Center);

		const float PedalValues[4] = { V.inputs.throttle01, V.inputs.brake01, V.inputs.clutch01, V.inputs.handbrake01 };
		const float PedalsX = CenterX - P.Px(74.f), PedalsY = TopY + P.Px(42.f);
		for (int32 Index = 0; Index < 4; ++Index)
		{
			const float ItemX = PedalsX + P.Px(38.f) * Index;
			P.Rect(ColBarBack, ItemX + P.Px(8.f), PedalsY, P.Px(18.f), P.Px(70.f));
			const float Level = FMath::Clamp(PedalValues[Index], 0.f, 1.f);
			P.Rect(ColPedal[Index], ItemX + P.Px(8.f), PedalsY + P.Px(70.f) * (1.f - Level), P.Px(18.f), P.Px(70.f) * Level);
			P.Text(PedalNames[Index], ItemX + P.Px(17.f), PedalsY + P.Px(75.f), 8.f, ColGrey, EHudAlign::Center);
		}
	}
}
