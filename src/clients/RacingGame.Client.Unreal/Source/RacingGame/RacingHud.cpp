#include "RacingHud.h"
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
#include "RacingDashboardScreen.h"
#include <limits>

// Portage de MinimalHud.cs et MinimalHud.Fault.cs (client Godot) : mêmes éléments, mêmes positions et couleurs.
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

	/** Valeur absente (équivalent du null de la publication du solveur côté Godot). */
	const float NotANumber = std::numeric_limits<float>::quiet_NaN();
}

void ARacingHud::DrawHUD()
{
	Super::DrawHUD();
	if (RacingCapture::IsRequested() || RacingReplayRender::IsRequested()) return;   // capture et rendu de rejeu : rien dessiné
	if (!Canvas || !GEngine) return;

	const FHudPainter P{ *this, Canvas, GEngine->GetMediumFont(), GEngine->GetLargeFont(), Canvas->SizeY / ReferenceHeight };
	const float W = Canvas->SizeX, H = Canvas->SizeY;
	const URacingHostSubsystem* Host = nullptr;
	if (const UGameInstance* Instance = GetWorld() ? GetWorld()->GetGameInstance() : nullptr)
		Host = Instance->GetSubsystem<URacingHostSubsystem>();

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

	// Bandeau de pause (MinimalHud.PresentPause).
	FString Pause;
	if (V.pause_state == RG_PAUSE_PAUSED) Pause = TEXT("Pause — Échap : reprendre · Maj+Échap : quitter");
	else if (V.pause_state == RG_PAUSE_RESUMING) Pause = FString::Printf(TEXT("Reprise dans %d"), FMath::CeilToInt(V.resume_countdown));
	else if (V.pause_state == RG_PAUSE_IN_LAUNCHER) Pause = TEXT("Pause — réglages dans le launcher");
	P.Text(Pause, W * 0.5f, P.Px(160.f), 28.f, ColWhite, EHudAlign::Center, true);

	// Bandeau de panne (MinimalHud.ShowFault) : état de la simulation arrêtée.
	if (V.health.faulted != 0)
	{
		const FString Step = V.health.fault_tick >= 0 ? FString::Printf(TEXT(" (pas %lld)"), V.health.fault_tick) : FString();
		P.Text(FString(TEXT("Simulation arrêtée — Maj+Échap : quitter")) + Step, W * 0.5f, P.Px(90.f), 20.f, ColOrange, EHudAlign::Center, true);
		const FString Detail = Host->GetFaultDetail();
		if (!Detail.IsEmpty()) P.Text(Detail, W * 0.5f, P.Px(116.f), 20.f, ColOrange, EHudAlign::Center, true);
	}

	// Panneau de télémétrie, haut gauche (MinimalHud.Present, PresentWeather, PresentFuel).
	{
		const rg_stage_view& Stage = V.stage;
		const bool bSimulation = (Stage.flags & 4) != 0;
		const FString Transmission = V.transmission == 1 ? TEXT("Séquentielle") : V.transmission == 2 ? TEXT("Boîte en H") : TEXT("Automatique");
		const FString Diagnostic = Utf8Field(V.gear_diagnostic.items);
		const FString Status = !bSimulation ? TEXT("Physique inactive") : Diagnostic.IsEmpty() ? Transmission : Diagnostic;

		const float Openings[4] = { V.tyres.aero_openings.x, V.tyres.aero_openings.y, V.tyres.aero_openings.z, V.tyres.aero_openings.w };
		FString Aero;
		if (V.tyres.aero_count > 0)
		{
			Aero = FString::Printf(TEXT("AÉRO  %.0f %%"), Openings[0] * 100.f);
			for (int32 Index = 1; Index < V.tyres.aero_count && Index < 4; ++Index)
				Aero += FString::Printf(TEXT("  ·  %.0f %%"), Openings[Index] * 100.f);
		}

		const FString Fuel = Utf8Field(V.hud.fuel.items);
		const FString Weather = V.hud.weather_visible != 0 ? Utf8Field(V.hud.weather.items) : FString();

		struct FRow { FString Text; float Size; FLinearColor Color; };
		TArray<FRow> Rows;
		Rows.Add({ Utf8Field(V.hud.speed.items), 28.f, ColWhite });
		Rows.Add({ Utf8Field(V.hud.rpm.items), 16.f, ColAmber });
		Rows.Add({ Utf8Field(V.hud.gear.items), 16.f, ColAmber });
		Rows.Add({ Utf8Field(V.hud.stage.items), 16.f, ColMint });
		for (const FString& Part : P.Wrap(Status, 12.f, P.Px(282.f))) Rows.Add({ Part, 12.f, ColGrey });
		if (!Aero.IsEmpty()) Rows.Add({ Aero, 11.f, ColSky });
		if (!Fuel.IsEmpty()) Rows.Add({ Fuel, 12.f, HudColor(V.hud.fuel_color) });
		if (!Weather.IsEmpty()) Rows.Add({ Weather, 12.f, ColSky });

		const float PanelX = P.Px(18.f), PanelY = P.Px(18.f);
		float Content = 0.f;
		for (const FRow& Row : Rows) Content += P.Px(Row.Size + 5.f);
		Content += P.Px(4.f) * (Rows.Num() - 1);
		const float PanelHeight = FMath::Max(P.Px(142.f), Content + P.Px(18.f));
		P.Rect(ColPanel, PanelX, PanelY, P.Px(310.f), PanelHeight);
		float RowY = PanelY + P.Px(9.f);
		for (const FRow& Row : Rows)
		{
			P.Text(Row.Text, PanelX + P.Px(14.f), RowY, Row.Size, Row.Color);
			RowY += P.Px(Row.Size + 5.f + 4.f);
		}
	}

	// Panneau des pneus, bas droite (MinimalHud.PresentTireShape, TireUDisplay, PresentTireTemperatures).
	{
		const float PanelX = W - P.Px(292.f), PanelY = H - P.Px(214.f);
		P.Rect(ColTirePanel, PanelX, PanelY, P.Px(274.f), P.Px(196.f));
		P.Text(TEXT("PNEUS · TEMPÉRATURE / USURE"), PanelX + P.Px(10.f), PanelY + P.Px(7.f), 11.f, ColTireTitle);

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
			P.Text(bMeanValid ? FString::Printf(TEXT("%.0f°"), Mean) : TEXT("—°"), PanelX + P.Px(148.f), RowY + P.Px(9.f), 9.f, MeanColor, EHudAlign::Right);

			const float Wear = bWear && FMath::IsFinite(Wears[Wheel]) ? FMath::Clamp(Wears[Wheel], 0.f, 1.f) : NotANumber;
			const float FlatMm = bFlat && FMath::IsFinite(Flats[Wheel]) ? Flats[Wheel] : NotANumber;
			const bool bShowFlat = FlatMm > 0.1f;
			FString WearText = FMath::IsFinite(Wear) ? FString::Printf(TEXT("%d%%"), FMath::RoundToInt(Wear * 100.f)) : TEXT("—%");
			if (bShowFlat) WearText += FrNumber(FString::Printf(TEXT(" · plat %.1f"), FlatMm));
			P.Text(WearText, PanelX + P.Px(192.f), RowY + P.Px(9.f), 9.f, bShowFlat ? ColOrange : ColWear, EHudAlign::Right);
		}

		const float OptimalY = PanelY + P.Px(162.f);
		const FString Front = bFrontWindow ? FString::Printf(TEXT("%.0f–%.0f"), Optimal[0], Optimal[1]) : FString(TEXT("—"));
		const FString Rear = bRearWindow ? FString::Printf(TEXT("%.0f–%.0f"), Optimal[2], Optimal[3]) : FString(TEXT("—"));
		P.Text(FString::Printf(TEXT("AV %s · AR %s °C"), *Front, *Rear), PanelX + P.Px(10.f), OptimalY, 8.f, ColOptimal);
		P.Text(TEXT("I/C/E int./centre/ext. · max par bande · bleu froid → vert optimal → rouge chaud"), PanelX + P.Px(10.f), OptimalY + P.Px(14.f), 7.f, ColLegend);
	}

	// Barres de commande, bas centre (InputBars) : volant, pédales. Visibles seulement avec l'aide aux commandes.
	if (V.inputs.input_hud_visible != 0)
	{
		const float CenterX = W * 0.5f, TopY = H - P.Px(132.f);
		const float Fraction = V.hud.steering_fraction * 100.f;
		const float StartX = CenterX - P.Px(77.f);

		P.Text(TEXT("VOLANT"), StartX, TopY + P.Px(2.f), 9.f, ColWhite);
		const float LeftBarX = StartX + P.Px(48.f), RightBarX = StartX + P.Px(106.f);
		P.Rect(ColBarBack, LeftBarX, TopY + P.Px(4.f), P.Px(48.f), P.Px(10.f));
		P.Rect(ColBarBack, RightBarX, TopY + P.Px(4.f), P.Px(48.f), P.Px(10.f));
		const float LeftFill = FMath::Max(0.f, Fraction) * 0.48f, RightFill = FMath::Max(0.f, -Fraction) * 0.48f;
		P.Rect(ColSteeringBar, LeftBarX + P.Px(48.f) - P.Px(LeftFill), TopY + P.Px(4.f), P.Px(LeftFill), P.Px(10.f));
		P.Rect(ColSteeringBar, RightBarX, TopY + P.Px(4.f), P.Px(RightFill), P.Px(10.f));
		P.Rect(ColCenterMark, StartX + P.Px(100.f), TopY + P.Px(2.f), P.Px(2.f), P.Px(14.f));

		P.Text(Utf8Field(V.hud.steering.items) + TEXT(" · ") + Utf8Field(V.hud.road_wheels.items),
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
