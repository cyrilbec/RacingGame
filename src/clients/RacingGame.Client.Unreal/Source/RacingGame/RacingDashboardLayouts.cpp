#include "RacingGameStrict.h"
// Portages de Gt3DashboardScreen.cs et LapTimerDashboardScreen.cs (Godot) : mêmes positions, tailles et couleurs.
#include "RacingDashboardScreen.h"
#include "rg_host.h"

namespace
{
	using EAlign = FRacingDashPainter::EAlign;

	const FLinearColor InkWhite(0.95f, 0.97f, 1.f);
	const FLinearColor InkGreen(0.18f, 0.9f, 0.4f);
	const FLinearColor InkRed(1.f, 0.2f, 0.12f);
	const FLinearColor InkBlue(0.25f, 0.6f, 1.f);
	const FLinearColor InkCyan(0.3f, 0.9f, 0.95f);
	const FLinearColor InkLabel(0.62f, 0.67f, 0.74f);
	const FLinearColor SlotFill(0.08f, 0.1f, 0.13f);
	const FLinearColor PitGreen(0.02f, 0.38f, 0.12f);
	const FLinearColor PitRed(0.5f, 0.02f, 0.02f);
	const FLinearColor NoticeBlue(0.08f, 0.32f, 0.85f);
	const FString NoValue(TEXT("—"));
	const FLinearColor DashPanel(0.07f, 0.09f, 0.12f);
	const FLinearColor DashDim(0.45f, 0.52f, 0.6f);
	const FLinearColor DashAmber(1.f, 0.69f, 0.05f);
	const FLinearColor DashBackground(0.015f, 0.02f, 0.03f);
	const FLinearColor AmgSlot(0.06f, 0.08f, 0.1f);
	const FLinearColor AmgLitCell(0.35f, 0.24f, 0.f);

	/** Couleur d'un champ publié (octets 0-255 ramenés à 0-1). */
	FLinearColor DashColor(const rg_hud_color& C)
	{
		return FLinearColor(C.r / 255.f, C.g / 255.f, C.b / 255.f, C.a / 255.f);
	}

	/** Barre de remplissage (Bar de Godot) : fond translucide, fraction bornée à 0..1. */
	void DashBar(FRacingDashPainter& P, float X, float Y, float W, float H, float Fraction, const FLinearColor& Color)
	{
		P.Rect(X, Y, W, H, FLinearColor(1.f, 1.f, 1.f, 0.1f));
		P.Rect(X, Y, W * FMath::Clamp(Fraction, 0.f, 1.f), H, Color);
	}

	/** Disque approché par un polygone convexe à 16 côtés (pastilles de pages). */
	void DashDisc(FRacingDashPainter& P, float CenterX, float CenterY, float Radius, const FLinearColor& Color)
	{
		FVector2D Points[16];
		for (int32 i = 0; i < 16; ++i)
		{
			const float Angle = 2.f * PI * i / 16.f;
			Points[i] = FVector2D(CenterX + Radius * FMath::Cos(Angle), CenterY + Radius * FMath::Sin(Angle));
		}
		P.Polygon(MakeArrayView(Points, 16), Color);
	}

	/** Texte UTF-8 d'un champ de 16 octets de l'image (terminé par 0). */
	FString Utf8Text(const uint8 (&Items)[16])
	{
		ANSICHAR Buffer[17] = {};
		FMemory::Memcpy(Buffer, Items, 16);
		return FString(UTF8_TO_TCHAR(Buffer));
	}

	constexpr float Gt3Margin = 10.f;
	constexpr float Gt3LeftWidth = 250.f;
	constexpr float Gt3RightWidth = 250.f;
	constexpr float Gt3RowHeight = 34.f;

	/** Mise en page « gt3 » : colonnes moteur, carburant et aides à gauche, vitesse, rapport et pneus au centre, tour et répartition à droite. */
	class FGt3Layout final : public FRacingDashLayout
	{
	public:
		using FRacingDashLayout::FRacingDashLayout;

	protected:
		virtual void OnPresented() override
		{
			// La barre de répartition s'affiche quelques secondes après un changement du texte publié.
			if (SlotPresent(EDashSlot::BrakeBias))
			{
				const FString Bias = SlotText(EDashSlot::BrakeBias);
				if (!LastBias.IsEmpty() && Bias != LastBias) BiasBarUntil = Clock + RG_GT3_BIAS_BAR_SECONDS;
				LastBias = Bias;
			}
		}

		virtual void DrawLayout(FRacingDashPainter& P) override
		{
			if (SlotPresent(EDashSlot::Pit))
			{
				DrawPitOverlay(P);
				return;
			}
			DrawLeft(P, Gt3Margin, Gt3Margin, Gt3LeftWidth);
			DrawCenter(P, Gt3Margin * 2 + Gt3LeftWidth, Gt3Margin, P.Width - Gt3LeftWidth - Gt3RightWidth - Gt3Margin * 4, P.Height - 2 * Gt3Margin);
			const float RightX = P.Width - Gt3RightWidth - Gt3Margin, RightEnd = P.Height - Gt3Margin;
			DrawRight(P, RightX, Gt3Margin, Gt3RightWidth, RightEnd);
			if (Active(ERacingDashFlag::LowFuel)) DrawLowFuel(P, RightX, Gt3RightWidth, RightEnd);
		}

		/** Valeur changée par le pilote : cadre bleu à droite. */
		virtual void DrawNotice(FRacingDashPainter& P) override
		{
			const float X = P.Width - Gt3RightWidth - Gt3Margin, Y = 120.f, W = Gt3RightWidth, H = 150.f;
			P.Rect(X, Y, W, H, NoticeBlue);
			P.Outline(X, Y, W, H, FLinearColor(1.f, 1.f, 1.f, 0.8f), 3.f);
			P.MultilineCentered(Notice, X + W * 0.5f, Y + 62.f, W - 16.f, 32.f, 3, InkWhite);
		}

	private:
		void DrawLeft(FRacingDashPainter& P, float X, float Y, float W)
		{
			const FString Shown = CurrentPage();
			const bool bQual = Shown == TEXT("qual");
			FString Labels[11] = { TEXT("MAP"), TEXT("AC"), TEXT("THR"), TEXT("FC1"), TEXT(""), TEXT(""), TEXT(""), TEXT(""),
				TEXT("TC-LA"), TEXT("TC-LO"), TEXT("ABS") };
			FString Values[11] = { SlotText(EDashSlot::EngineMap), TEXT("0"), SlotText(EDashSlot::Throttle), TEXT("0"), TEXT(""), TEXT(""),
				TEXT(""), TEXT(""), SlotText(EDashSlot::TractionControl), SlotText(EDashSlot::TractionControl), SlotText(EDashSlot::Abs) };
			FLinearColor Colors[11];
			for (FLinearColor& Color : Colors) Color = InkWhite;
			if (Shown == TEXT("race2"))
			{
				Labels[4] = TEXT("FUEL USED"); Labels[5] = TEXT("FUEL P. LAP"); Labels[6] = TEXT("FUEL PRESS"); Labels[7] = TEXT("FUEL LEVEL");
				Values[4] = SlotText(EDashSlot::FuelUsed);
				Values[5] = SlotText(EDashSlot::FuelPerLap);
				Values[6] = NoValue;
				Values[7] = SlotText(EDashSlot::FuelLiters);
				if (Active(ERacingDashFlag::LowFuel)) Colors[7] = InkRed;
			}
			else if (!bQual)
			{
				Labels[4] = TEXT("OIL TEMP"); Labels[5] = TEXT("OIL PRESS"); Labels[6] = TEXT("WATER TEMP"); Labels[7] = TEXT("WATER PRESS");
				Values[4] = SlotText(EDashSlot::OilTemperature); Values[5] = NoValue;
				Values[6] = SlotText(EDashSlot::WaterTemperature); Values[7] = NoValue;
				if (Active(ERacingDashFlag::EngineAlarm) && Blink(3.f)) Colors[4] = Colors[6] = InkRed;
			}
			for (int32 i = 0; i < 11; ++i)
			{
				if (bQual && i >= 4 && i <= 7) continue;
				Row(P, Labels[i], Values[i], X, Y + i * (Gt3RowHeight + 0.2f), W, Gt3RowHeight - 3.f, Colors[i]);
			}
			if (bQual)
			{
				const float Top = Y + 4 * (Gt3RowHeight + 0.2f);
				P.Rect(X, Top, W, 4 * Gt3RowHeight - 3.f, SlotFill);
				P.Text(TEXT("LAPTIME"), X + 10.f, Top + 28.f, 18.f, InkLabel);
				P.Text(SlotText(EDashSlot::LapTime), X + W * 0.5f, Top + 96.f, 36.f, InkWhite, EAlign::Center);
			}
		}

		void DrawCenter(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			const float Cx = X + W * 0.5f;
			P.Text(SlotText(EDashSlot::Speed), Cx - 20.f, 100.f, 96.f, InkWhite, EAlign::Center);
			P.Text(TEXT("km/h"), Cx + 92.f, 100.f, 22.f, InkLabel);
			const FLinearColor GearColor = SlotPresent(EDashSlot::Limiter) && Blink(8.f) ? InkRed : InkWhite;
			P.Text(SlotText(EDashSlot::Gear), Cx, 268.f, 205.f, GearColor, EAlign::Center);
			DrawTyreBox(P, X + 40.f, Y + H - 100.f, W - 80.f, 100.f);
		}

		void DrawRight(FRacingDashPainter& P, float X, float Y, float W, float End)
		{
			if (CurrentPage() == TEXT("qual"))
			{
				DrawSplit(P, X, Y, W, 160.f);
				Row(P, TEXT("LAP"), TEXT("1"), X, Y + 168.f, W, 50.f, InkWhite, 30.f);
			}
			else
			{
				Row(P, TEXT("LAP"), TEXT("1"), X, Y, W, 50.f, InkWhite, 30.f);
				Row(P, TEXT("LAPTIME"), SlotText(EDashSlot::LapTime), X, Y + 54.f, W, 50.f, InkWhite, 30.f);
				Row(P, TEXT("TIME DIFF"), SlotText(EDashSlot::Delta), X, Y + 108.f, W, 50.f, SlotColor(EDashSlot::Delta), 30.f);
				Row(P, TEXT("PRED. TIME"), SlotText(EDashSlot::Predicted), X, Y + 162.f, W, 50.f, InkWhite, 30.f);
			}
			DrawBrakeBias(P, X, End - 140.f, W, 140.f);
		}

		void DrawSplit(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			P.Rect(X, Y, W, H, SlotFill);
			P.Text(TEXT("TIME DIFF"), X + 10.f, Y + 26.f, 18.f, InkLabel);
			P.Text(SlotText(EDashSlot::Delta), X + W * 0.5f, Y + 92.f, 54.f, SlotColor(EDashSlot::Delta), EAlign::Center);
			// Barre d'écart : au milieu le meilleur tour, plus vite à gauche (vert), plus lent à droite (rouge) ; une seconde au bord.
			const float BarX = X + 12.f, BarY = Y + H - 38.f, BarW = W - 24.f, BarH = 16.f, Middle = BarX + BarW * 0.5f;
			P.Rect(BarX, BarY, BarW, BarH, FLinearColor(1.f, 1.f, 1.f, 0.1f));
			if (Data.Screen.delta_present != 0)
			{
				const float Delta = Data.Screen.delta_seconds;
				const float Length = FMath::Clamp(FMath::Abs(Delta), 0.f, 1.f) * BarW * 0.5f;
				P.Rect(Delta <= 0.f ? Middle - Length : Middle, BarY, Length, BarH, SlotColor(EDashSlot::Delta));
			}
			P.Rect(Middle - 1.5f, BarY - 4.f, 3.f, BarH + 8.f, InkWhite);
		}

		void DrawBrakeBias(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			P.Rect(X, Y, W, H, SlotFill);
			P.Text(TEXT("BRAKE BIAS"), X + 10.f, Y + 26.f, 18.f, InkLabel);
			P.Text(SlotText(EDashSlot::BrakeBias), X + W * 0.5f, Y + 76.f, 48.f, InkWhite, EAlign::Center);
			if (Clock < BiasBarUntil && SlotPresent(EDashSlot::BrakeBias))
			{
				// Barre de l'arrière vers l'avant, écarts de 0 à 25 points.
				P.Rect(X + 12.f, Y + H - 38.f, W - 24.f, 16.f, FLinearColor(1.f, 1.f, 1.f, 0.1f));
				P.Rect(X + 12.f, Y + H - 38.f, (W - 24.f) * FMath::Clamp(SlotValue(EDashSlot::BrakeBias), 0.f, 1.f), 16.f, InkCyan);
			}
		}

		void DrawTyreBox(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			P.Rect(X, Y, W, H, SlotFill);
			P.Outline(X, Y, W, H, FLinearColor(InkLabel.R, InkLabel.G, InkLabel.B, 0.5f), 2.f);
			P.Text(TEXT("kPa"), X + W * 0.5f, Y + 16.f, 14.f, InkLabel, EAlign::Center);
			for (int32 Wheel = 0; Wheel < 4; ++Wheel)
			{
				const bool bLeft = Wheel % 2 == 0, bTop = Wheel < 2;
				const rg_dash_wheel_view& View = Data.Screen.wheels.items[Wheel];
				const FLinearColor Color(View.temp_color.r / 255.f, View.temp_color.g / 255.f, View.temp_color.b / 255.f, View.temp_color.a / 255.f);
				P.Text(Utf8Text(View.temp.items), bLeft ? X + 10.f : X + W - 10.f, bTop ? Y + 28.f : Y + H - 12.f, 24.f, Color,
					bLeft ? EAlign::Left : EAlign::Right);
				P.Text(Utf8Text(View.pressure.items), X + W * 0.5f + (bLeft ? -58.f : 58.f), bTop ? Y + 48.f : Y + H - 22.f, 26.f, InkWhite,
					EAlign::Center);
			}
		}

		void DrawPitOverlay(FRacingDashPainter& P)
		{
			P.Rect(0.f, 0.f, P.Width, P.Height, Active(ERacingDashFlag::PitSpeeding) ? PitRed : PitGreen);
			const float Cx = P.Width * 0.5f;
			// Limiteur engagé : l'indicateur du haut montre le régime à la place de la vitesse.
			P.Text(SlotText(EDashSlot::Rpm), Cx, 56.f, 40.f, InkWhite, EAlign::Center);
			P.Text(SlotText(EDashSlot::Gear), Cx, 290.f, 250.f, InkWhite, EAlign::Center);
			P.Text(SlotText(EDashSlot::Speed), 190.f, 200.f, 120.f, InkWhite, EAlign::Center);
			P.Text(TEXT("km/h"), 190.f, 240.f, 26.f, InkWhite, EAlign::Center);
			P.Text(SlotText(EDashSlot::Pit), P.Width - 190.f, 200.f, 120.f, InkWhite, EAlign::Center);
			P.Text(TEXT("PIT LIMIT"), P.Width - 190.f, 240.f, 26.f, InkWhite, EAlign::Center);
		}

		void DrawLowFuel(FRacingDashPainter& P, float X, float W, float End)
		{
			const float Y = End - 140.f;
			P.Rect(X, Y, W, 140.f, InkRed);
			P.Text(TEXT("LOW FUEL"), X + W * 0.5f, Y + 58.f, 38.f, InkWhite, EAlign::Center);
			if (SlotPresent(EDashSlot::FuelLiters))
				P.Text(SlotText(EDashSlot::FuelLiters), X + W * 0.5f, Y + 112.f, 44.f, InkWhite, EAlign::Center);
		}

		void Row(FRacingDashPainter& P, const FString& Name, const FString& Value, float X, float Y, float W, float H, const FLinearColor& Color,
			float ValueSize = 24.f)
		{
			P.Rect(X, Y, W, H, SlotFill);
			if (H > 40.f)
			{
				P.Text(Name, X + 10.f, Y + 17.f, 15.f, InkLabel);
				P.Text(Value, X + W - 10.f, Y + H - 8.f, ValueSize - 4.f, Color, EAlign::Right);
			}
			else
			{
				P.Text(Name, X + 10.f, Y + H * 0.7f, 17.f, InkLabel);
				P.Text(Value, X + W - 10.f, Y + H * 0.78f, ValueSize, Color, EAlign::Right);
			}
		}

		FString LastBias;
		double BiasBarUntil = 0.0;
	};

	/** Mise en page « lapTimer » : boîtier chrono, chiffres à sept segments italiques, segments éteints à peine visibles. */
	class FLapTimerLayout final : public FRacingDashLayout
	{
	public:
		using FRacingDashLayout::FRacingDashLayout;

	protected:
		virtual void DrawLayout(FRacingDashPainter& P) override
		{
			SegmentText(P, SlotText(EDashSlot::TimerTime), P.Width * 0.5f, P.Height * 0.07f, P.Height * 0.56f, P.Width * 0.94f);
			const FString Second = SlotText(EDashSlot::TimerDelta);
			if (!Second.IsEmpty())
				SegmentText(P, Second, P.Width * 0.5f, P.Height * 0.71f, P.Height * 0.22f, P.Width * 0.94f);
		}

	private:
		static constexpr float Slant = 0.12f;          // italique : décalage horizontal par unité de hauteur
		static constexpr float CellWidth = 0.5f;       // largeur d'une cellule, × hauteur
		static constexpr float Advance = 0.64f;        // pas des chiffres, × hauteur
		static constexpr float NarrowAdvance = 0.26f;  // pas de ':' et '.', × hauteur
		static constexpr float Thickness = 0.11f;      // épaisseur d'un segment, × hauteur
		static constexpr float GhostAlpha = 0.08f;     // segments éteints

		static bool IsNarrow(TCHAR C) { return C == TEXT(':') || C == TEXT('.'); }

		// Bits : a (haut) = 1, b = 2, c = 4, d (bas) = 8, e = 16, f = 32, g (milieu) = 64.
		static int32 Mask(TCHAR C)
		{
			switch (C)
			{
			case TEXT('0'): return 63; case TEXT('1'): return 6; case TEXT('2'): return 91; case TEXT('3'): return 79;
			case TEXT('4'): return 102; case TEXT('5'): return 109; case TEXT('6'): return 125; case TEXT('7'): return 7;
			case TEXT('8'): return 127; case TEXT('9'): return 111; case TEXT('-'): case TEXT('+'): return 64;
			case TEXT('P'): return 115; case TEXT('r'): return 80; case TEXT('E'): return 121; case TEXT('t'): return 120;
			case TEXT('F'): return 113; case TEXT('I'): return 6; case TEXT('n'): return 84;
			default: return 0;
			}
		}

		static FVector2D Sheared(float X, float Top, float Height, float LocalX, float LocalY)
		{
			return FVector2D(X + LocalX + (Height - LocalY) * Slant, Top + LocalY);
		}

		/** Segment hexagonal centré sur Axis (ligne ou colonne), de From à To en coordonnées de cellule. */
		static void SegmentBar(FRacingDashPainter& P, float X, float Top, float Height, float Axis, float From, float To, bool bVertical,
			const FLinearColor& Color)
		{
			const float H = Height * Thickness * 0.5f;
			const FVector2D Vertical[6] = { { Axis, From }, { Axis + H, From + H }, { Axis + H, To - H }, { Axis, To }, { Axis - H, To - H }, { Axis - H, From + H } };
			const FVector2D Horizontal[6] = { { From, Axis }, { From + H, Axis - H }, { To - H, Axis - H }, { To, Axis }, { To - H, Axis + H }, { From + H, Axis + H } };
			FVector2D Points[6];
			for (int32 i = 0; i < 6; ++i)
			{
				const FVector2D& Local = bVertical ? Vertical[i] : Horizontal[i];
				Points[i] = Sheared(X, Top, Height, Local.X, Local.Y);
			}
			P.Polygon(MakeArrayView(Points, 6), Color);
		}

		static void Segment(FRacingDashPainter& P, int32 Index, float X, float Top, float Height, const FLinearColor& Color)
		{
			const float W = Height * CellWidth, T = Height * Thickness, Gap = T * 0.15f, Mid = Height * 0.5f;
			switch (Index)
			{
			case 0: SegmentBar(P, X, Top, Height, T / 2, T / 2 + Gap, W - T / 2 - Gap, false, Color); break;
			case 1: SegmentBar(P, X, Top, Height, W - T / 2, T / 2 + Gap, Mid - Gap, true, Color); break;
			case 2: SegmentBar(P, X, Top, Height, W - T / 2, Mid + Gap, Height - T / 2 - Gap, true, Color); break;
			case 3: SegmentBar(P, X, Top, Height, Height - T / 2, T / 2 + Gap, W - T / 2 - Gap, false, Color); break;
			case 4: SegmentBar(P, X, Top, Height, T / 2, Mid + Gap, Height - T / 2 - Gap, true, Color); break;
			case 5: SegmentBar(P, X, Top, Height, T / 2, T / 2 + Gap, Mid - Gap, true, Color); break;
			default: SegmentBar(P, X, Top, Height, Mid, T / 2 + Gap, W - T / 2 - Gap, false, Color); break;
			}
		}

		static void Dot(FRacingDashPainter& P, float X, float Top, float Height, float CenterY, float Size)
		{
			const FVector2D Square[4] = { Sheared(X, Top, Height, 0.f, CenterY - Size / 2), Sheared(X, Top, Height, Size, CenterY - Size / 2),
				Sheared(X, Top, Height, Size, CenterY + Size / 2), Sheared(X, Top, Height, 0.f, CenterY + Size / 2) };
			P.Polygon(MakeArrayView(Square, 4), InkWhite);
		}

		/** Texte centré à sept segments, chiffres de hauteur Height, réduit pour tenir dans MaxWidth. */
		static void SegmentText(FRacingDashPainter& P, const FString& Value, float CenterX, float Top, float Height, float MaxWidth)
		{
			float Measured = 0.f;
			for (const TCHAR C : Value) Measured += IsNarrow(C) ? NarrowAdvance : Advance;
			Measured = (Measured - (Advance - CellWidth)) * Height + Height * Slant;
			if (Measured > MaxWidth)
			{
				Top += Height * (1.f - MaxWidth / Measured) / 2.f;
				Height *= MaxWidth / Measured;
				Measured = MaxWidth;
			}
			float X = CenterX - Measured / 2.f;
			const FLinearColor Ghost(InkWhite.R, InkWhite.G, InkWhite.B, GhostAlpha);
			for (const TCHAR C : Value)
			{
				if (IsNarrow(C))
				{
					const float Size = Height * Thickness, DotX = X + (Height * NarrowAdvance - Size) / 2.f - Height * 0.04f;
					if (C == TEXT(':'))
					{
						Dot(P, DotX, Top, Height, Height * 0.3f, Size);
						Dot(P, DotX, Top, Height, Height * 0.7f, Size);
					}
					else Dot(P, DotX, Top, Height, Height - Size / 2.f, Size);
					X += Height * NarrowAdvance;
					continue;
				}
				const int32 Bits = Mask(C);
				for (int32 i = 0; i < 7; ++i) Segment(P, i, X, Top, Height, (Bits & (1 << i)) != 0 ? InkWhite : Ghost);
				if (C == TEXT('+'))
					SegmentBar(P, X, Top, Height, Height * CellWidth / 2.f, Height * 0.22f, Height * 0.78f, true, InkWhite);
				X += Height * Advance;
			}
		}
	};

	constexpr float AmgMargin = 12.f;
	constexpr float AmgStripHeight = 74.f;

	/** Mise en page « amg » (Godot : AmgDashboardScreen.cs) : bandeau d'état, rapport très grand, vitesse dessous, chrono et écart sur les côtés, eau, huile et carburant en bas. Pages : drive, tyres, timing. */
	class FAmgLayout final : public FRacingDashLayout
	{
	public:
		using FRacingDashLayout::FRacingDashLayout;

	protected:
		virtual void DrawLayout(FRacingDashPainter& P) override
		{
			if (SlotPresent(EDashSlot::Pit))
			{
				DrawPitOverlay(P);
				return;
			}
			DrawStrip(P, AmgMargin, AmgMargin, P.Width - 2 * AmgMargin, AmgStripHeight);
			const float BodyX = AmgMargin, BodyY = AmgMargin * 2 + AmgStripHeight, BodyW = P.Width - 2 * AmgMargin;
			const float BodyH = P.Height - AmgStripHeight - 3 * AmgMargin;
			const FString Shown = CurrentPage();
			if (Shown == TEXT("tyres")) DrawTyres(P, BodyX, BodyY, BodyW, BodyH);
			else if (Shown == TEXT("timing")) DrawTiming(P, BodyX, BodyY, BodyW, BodyH);
			else DrawDrive(P, BodyX, BodyY, BodyW, BodyH);
			if (Active(ERacingDashFlag::EngineAlarm) && Blink(3.f)) DrawBanner(P, TEXT("ENGINE"), InkRed);
			else if (Active(ERacingDashFlag::LowFuel)) DrawBanner(P, FString(TEXT("LOW FUEL  ")) + SlotText(EDashSlot::FuelLiters), DashAmber);
		}

		/** Valeur changée par le pilote : bandeau bleu au milieu de l'écran. */
		virtual void DrawNotice(FRacingDashPainter& P) override
		{
			const float X = P.Width * 0.1f, Y = P.Height * 0.38f, W = P.Width * 0.8f, H = 150.f;
			P.Rect(X, Y, W, H, NoticeBlue);
			P.Outline(X, Y, W, H, FLinearColor(1.f, 1.f, 1.f, 0.8f), 3.f);
			P.Text(Notice, X + W * 0.5f, Y + H * 0.5f + 22.f, 56.f, InkWhite, EAlign::Center);
		}

	private:
		void DrawStrip(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			const float Cell = (W - 3 * 8.f) / 4.f;
			const bool bAbs = Active(ERacingDashFlag::AbsActive), bTc = Active(ERacingDashFlag::TcActive);
			DrawCell(P, X, Y, Cell, H, TEXT("ABS"), SlotText(EDashSlot::Abs), bAbs ? DashAmber : InkWhite, bAbs);
			DrawCell(P, X + (Cell + 8.f), Y, Cell, H, TEXT("TC"), SlotText(EDashSlot::TractionControl), bTc ? DashAmber : InkWhite, bTc);
			DrawCell(P, X + 2 * (Cell + 8.f), Y, Cell, H, TEXT("MAP"), SlotText(EDashSlot::EngineMap), InkWhite, false);
			DrawCell(P, X + 3 * (Cell + 8.f), Y, Cell, H, TEXT("BB"), SlotText(EDashSlot::BrakeBias), InkWhite, false);
		}

		void DrawCell(FRacingDashPainter& P, float X, float Y, float W, float H, const TCHAR* Label, const FString& Value,
			const FLinearColor& Color, bool bLit)
		{
			P.Rect(X, Y, W, H, bLit ? AmgLitCell : AmgSlot);
			P.Text(Label, X + 10.f, Y + 24.f, 18.f, InkLabel);
			P.Text(Value, X + W - 10.f, Y + H - 12.f, 34.f, Color, EAlign::Right);
		}

		void DrawDrive(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			const float Cx = X + W * 0.5f, EndX = X + W, EndY = Y + H;
			const FLinearColor GearColor = SlotPresent(EDashSlot::Limiter) && Blink(8.f) ? InkRed : InkWhite;
			P.Text(SlotText(EDashSlot::Gear), Cx, Y + 300.f, 340.f, GearColor, EAlign::Center);
			P.Text(SlotText(EDashSlot::Speed), Cx, EndY - 70.f, 120.f, InkWhite, EAlign::Center);
			P.Text(TEXT("km/h"), Cx + 150.f, EndY - 70.f, 24.f, InkLabel);

			P.Rect(X, Y + 20.f, 250.f, 150.f, AmgSlot);
			P.Text(TEXT("LAP TIME"), X + 10.f, Y + 46.f, 18.f, InkLabel);
			P.Text(SlotText(EDashSlot::LapTime), X + 10.f, Y + 120.f, 40.f, InkWhite);

			P.Rect(EndX - 250.f, Y + 20.f, 250.f, 150.f, AmgSlot);
			P.Text(TEXT("DELTA"), EndX - 240.f, Y + 46.f, 18.f, InkLabel);
			P.Text(SlotText(EDashSlot::Delta), EndX - 10.f, Y + 120.f, 52.f, SlotColor(EDashSlot::Delta), EAlign::Right);

			P.Rect(EndX - 250.f, EndY - 110.f, 250.f, 100.f, AmgSlot);
			P.Text(TEXT("FUEL"), EndX - 240.f, EndY - 84.f, 18.f, InkLabel);
			P.Text(SlotText(EDashSlot::FuelLiters), EndX - 10.f, EndY - 26.f, 40.f,
				Active(ERacingDashFlag::LowFuel) ? DashAmber : InkWhite, EAlign::Right);

			P.Rect(X, EndY - 110.f, 250.f, 100.f, AmgSlot);
			P.Text(TEXT("WATER / OIL"), X + 10.f, EndY - 84.f, 18.f, InkLabel);
			P.Text(SlotText(EDashSlot::WaterTemperature) + TEXT(" / ") + SlotText(EDashSlot::OilTemperature), X + 10.f, EndY - 26.f, 34.f,
				Active(ERacingDashFlag::EngineAlarm) ? InkRed : InkWhite);
		}

		void DrawTyres(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			const float Half = (W - 12.f) / 2.f, High = (H - 12.f) / 2.f;
			const TCHAR* Names[4] = { TEXT("FL"), TEXT("FR"), TEXT("RL"), TEXT("RR") };
			for (int32 Wheel = 0; Wheel < 4; ++Wheel)
			{
				const float Cx = X + (Wheel % 2) * (Half + 12.f), Cy = Y + (Wheel / 2) * (High + 12.f);
				P.Rect(Cx, Cy, Half, High, AmgSlot);
				P.Text(Names[Wheel], Cx + 12.f, Cy + 30.f, 22.f, InkLabel);
				const rg_dash_wheel_view& View = Data.Screen.wheels.items[Wheel];
				P.Text(Utf8Text(View.temp.items), Cx + Half * 0.5f, Cy + High * 0.5f + 20.f, 84.f, DashColor(View.temp_color), EAlign::Center);
				P.Text(Utf8Text(View.pressure.items), Cx + Half * 0.5f, Cy + High - 20.f, 32.f, InkWhite, EAlign::Center);
			}
		}

		void DrawTiming(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			P.Rect(X, Y, W, H, AmgSlot);
			P.Text(TEXT("LAP TIME"), X + 16.f, Y + 34.f, 22.f, InkLabel);
			P.Text(SlotText(EDashSlot::LapTime), X + 16.f, Y + 130.f, 96.f, InkWhite);
			P.Text(TEXT("BEST"), X + 16.f, Y + 220.f, 22.f, InkLabel);
			P.Text(SlotText(EDashSlot::BestLap), X + 16.f, Y + 290.f, 64.f, InkWhite);
			P.Text(TEXT("DELTA"), X + 16.f, Y + 380.f, 22.f, InkLabel);
			P.Text(SlotText(EDashSlot::Delta), X + 16.f, Y + 460.f, 80.f, SlotColor(EDashSlot::Delta));
		}

		void DrawPitOverlay(FRacingDashPainter& P)
		{
			P.Rect(0.f, 0.f, P.Width, P.Height, Active(ERacingDashFlag::PitSpeeding) ? PitRed : PitGreen);
			const float Cx = P.Width * 0.5f;
			P.Text(TEXT("PIT LIMITER"), Cx, 90.f, 52.f, InkWhite, EAlign::Center);
			P.Text(SlotText(EDashSlot::Gear), Cx, 420.f, 300.f, InkWhite, EAlign::Center);
			P.Text(SlotText(EDashSlot::Speed) + TEXT(" / ") + SlotText(EDashSlot::Pit) + TEXT(" km/h"), Cx, P.Height - 50.f, 56.f, InkWhite,
				EAlign::Center);
		}

		void DrawBanner(FRacingDashPainter& P, const FString& Text, const FLinearColor& Color)
		{
			const float X = AmgMargin, Y = P.Height * 0.5f - 50.f, W = P.Width - 2 * AmgMargin, H = 100.f;
			P.Rect(X, Y, W, H, Color);
			P.Text(Text, X + W * 0.5f, Y + H * 0.5f + 20.f, 56.f, DashBackground, EAlign::Center);
		}
	};

	/** Mise en page « generic » (Godot : GenericDashboardScreen.cs) : cinq pages construites seulement à partir des signaux. Pied de page avec le nom et les pastilles de pages. */
	class FGenericLayout final : public FRacingDashLayout
	{
	public:
		using FRacingDashLayout::FRacingDashLayout;

	protected:
		virtual void DrawLayout(FRacingDashPainter& P) override
		{
			const float W = P.Width, H = P.Height - GenericFooterHeight;
			if (SlotPresent(EDashSlot::EngineOff))
			{
				DrawEngineOff(P, W, H);
			}
			else
			{
				const FString Shown = CurrentPage();
				if (Shown == TEXT("tyres")) DrawTyres(P, W, H);
				else if (Shown == TEXT("engine")) DrawEngine(P, W, H);
				else if (Shown == TEXT("timing")) DrawTiming(P, W, H);
				else if (Shown == TEXT("setup")) DrawSetup(P, W, H);
				else DrawRace(P, W, H);
			}
			DrawFooter(P);
		}

		/** Valeur changée par le pilote : cadre noir, contour cyan, fondu sur les 0,3 dernières secondes. */
		virtual void DrawNotice(FRacingDashPainter& P) override
		{
			const float Fade = FMath::Clamp(static_cast<float>((NoticeUntil - Clock) / RG_DASHBOARD_NOTICE_FADE_SECONDS), 0.f, 1.f);
			const float X = P.Width * 0.12f, Y = P.Height * 0.3f, W = P.Width * 0.76f, H = P.Height * 0.32f;
			P.Rect(X, Y, W, H, FLinearColor(0.f, 0.f, 0.f, 0.88f * Fade));
			P.Outline(X, Y, W, H, FLinearColor(InkCyan.R, InkCyan.G, InkCyan.B, Fade), 3.f);
			P.Text(Notice, X + W * 0.5f, Y + H * 0.5f + 22.f, 56.f, FLinearColor(InkWhite.R, InkWhite.G, InkWhite.B, Fade), EAlign::Center);
		}

	private:
		static constexpr float GenericFooterHeight = 30.f;

		void DrawEngineOff(FRacingDashPainter& P, float W, float H)
		{
			P.Text(TEXT("MOTEUR COUPÉ"), W * 0.5f, H * 0.5f - 10.f, 64.f, DashAmber, EAlign::Center);
			P.Text(TEXT("Commande « Démarrer le moteur » (embrayage débrayé ou point mort)"), W * 0.5f, H * 0.5f + 40.f, 24.f, DashDim,
				EAlign::Center);
		}

		void DrawRace(FRacingDashPainter& P, float W, float H)
		{
			DrawRevBar(P, 16.f, 10.f, W - 32.f, 34.f);
			const FLinearColor GearColor = SlotPresent(EDashSlot::Limiter) ? InkRed : InkWhite;
			P.Text(SlotText(EDashSlot::Gear), 150.f, 250.f, 230.f, GearColor, EAlign::Center);
			P.Text(TEXT("RAPPORT"), 150.f, 292.f, 20.f, DashDim, EAlign::Center);
			P.Text(SlotText(EDashSlot::Speed), 520.f, 200.f, 140.f, InkWhite, EAlign::Center);
			P.Text(TEXT("km/h"), 520.f, 235.f, 26.f, DashDim, EAlign::Center);
			P.Text(SlotText(EDashSlot::Rpm), 520.f, 285.f, 32.f, InkCyan, EAlign::Center);

			// Colonne des aides et réglages.
			const float X = W - 290.f, Y = 60.f;
			DrawChip(P, TEXT("ABS"), SlotText(EDashSlot::Abs), X, Y, 134.f, 70.f, Active(ERacingDashFlag::AbsActive), false);
			DrawChip(P, TEXT("TC"), SlotText(EDashSlot::TractionControl), X + 146.f, Y, 134.f, 70.f, Active(ERacingDashFlag::TcActive), false);
			DrawChip(P, TEXT("BB"), SlotText(EDashSlot::BrakeBias), X, Y + 82.f, 134.f, 70.f, false, false);
			DrawChip(P, TEXT("MAP"), SlotText(EDashSlot::EngineMap), X + 146.f, Y + 82.f, 134.f, 70.f, false, false);
			if (SlotPresent(EDashSlot::Pit))
				DrawChip(P, TEXT("STAND"), SlotText(EDashSlot::Pit), X, Y + 164.f, 280.f, 62.f, true,
					Active(ERacingDashFlag::PitSpeeding) && Blink(6.f));
			else
				DrawStageLine(P, X, Y + 164.f, 280.f);

			// Rangée du bas : carburant et températures.
			const float BaseY = H - 18.f;
			DrawFuelMini(P, 16.f, BaseY - 36.f);
			const bool bAlarm = Active(ERacingDashFlag::EngineAlarm) && Blink(3.f);
			P.Text(SlotText(EDashSlot::WaterTemperature), 380.f, BaseY - 6.f, 28.f, bAlarm ? InkRed : InkWhite);
			P.Text(SlotText(EDashSlot::OilTemperature), 560.f, BaseY - 6.f, 28.f, bAlarm ? InkRed : InkWhite);
		}

		void DrawStageLine(FRacingDashPainter& P, float X, float Y, float W)
		{
			P.Rect(X, Y, W, 62.f, DashPanel);
			const int32 State = static_cast<int32>(SlotValue(EDashSlot::StageState));
			if (State == 2)
				P.Text(SlotText(EDashSlot::LapTime), X + W * 0.5f, Y + 44.f, 38.f, SlotColor(EDashSlot::LapTime), EAlign::Center);
			else if (State == 1)
			{
				P.Text(SlotText(EDashSlot::LapTime), X + 12.f, Y + 44.f, 38.f, SlotColor(EDashSlot::LapTime));
				if (SlotPresent(EDashSlot::Delta))
					P.Text(SlotText(EDashSlot::Delta), X + W - 10.f, Y + 44.f, 30.f, SlotColor(EDashSlot::Delta), EAlign::Right);
			}
			else
				P.Text(SlotText(EDashSlot::LapTime), X + W * 0.5f, Y + 44.f, 34.f, SlotColor(EDashSlot::LapTime), EAlign::Center);
		}

		void DrawFuelMini(FRacingDashPainter& P, float X, float Y)
		{
			const bool bLow = Active(ERacingDashFlag::LowFuel);
			P.Text(TEXT("CARB"), X, Y + 26.f, 24.f, DashDim);
			DashBar(P, X + 80.f, Y + 8.f, 150.f, 18.f, SlotValue(EDashSlot::FuelLiters), bLow ? InkRed : InkGreen);
			P.Text(SlotText(EDashSlot::FuelLiters), X + 240.f, Y + 28.f, 28.f, bLow && Blink(2.f) ? InkRed : InkWhite);
		}

		void DrawChip(FRacingDashPainter& P, const TCHAR* Label, const FString& Value, float X, float Y, float W, float H, bool bAlert,
			bool bFlash)
		{
			const FLinearColor& Base = bFlash ? InkRed : DashAmber;
			P.Rect(X, Y, W, H, bAlert ? FLinearColor(Base.R, Base.G, Base.B, 0.9f) : DashPanel);
			const FLinearColor ValueColor = bAlert ? FLinearColor(0.05f, 0.05f, 0.05f) : InkWhite;
			P.Text(Label, X + 10.f, Y + 24.f, 20.f, bAlert ? ValueColor : DashDim);
			P.Text(Value, X + W * 0.5f, Y + H - 12.f, H > 64.f ? 40.f : 34.f, ValueColor, EAlign::Center);
		}

		void DrawGauge(FRacingDashPainter& P, const TCHAR* Label, EDashSlot Slot, float X, float Y, float W, float H)
		{
			P.Rect(X, Y, W, H, DashPanel);
			P.Text(Label, X + 14.f, Y + 30.f, 24.f, DashDim);
			const FLinearColor Color = SlotColor(Slot);
			P.Text(SlotText(Slot), X + W - 14.f, Y + 76.f, 52.f, Color, EAlign::Right);
			DashBar(P, X + 14.f, Y + H - 22.f, W - 28.f, 12.f, SlotPresent(Slot) ? SlotValue(Slot) : 0.f, Color == InkRed ? InkRed : InkGreen);
		}

		void DrawRevBar(FRacingDashPainter& P, float X, float Y, float W, float H)
		{
			constexpr int32 Segments = 30;
			constexpr float Gap = 3.f;
			const float Fraction = SlotValue(EDashSlot::Rpm), Upshift = SlotValue(EDashSlot::Limiter);
			const bool bLimiter = SlotPresent(EDashSlot::Limiter);
			const float SegmentWidth = (W - Gap * (Segments - 1)) / Segments;
			for (int32 i = 0; i < Segments; ++i)
			{
				const float Position = (i + 0.5f) / Segments;
				const FLinearColor Base = Position > Upshift ? InkRed : Position > Upshift - 0.12f ? DashAmber : InkGreen;
				const bool bLit = Position <= Fraction && (!bLimiter || Blink(8.f));
				P.Rect(X + i * (SegmentWidth + Gap), Y, SegmentWidth, H, bLit ? Base : FLinearColor(Base.R, Base.G, Base.B, 0.12f));
			}
		}

		void DrawTyres(FRacingDashPainter& P, float W, float H)
		{
			P.Text(TEXT("PNEUS · FREINS"), 16.f, 36.f, 28.f, InkCyan);
			const TCHAR* Names[4] = { TEXT("AVG"), TEXT("AVD"), TEXT("ARG"), TEXT("ARD") };
			const float CellW = (W - 48.f) / 2.f, CellH = (H - 60.f) / 2.f;
			for (int32 Wheel = 0; Wheel < 4; ++Wheel)
			{
				const float Cx = 16.f + (Wheel % 2) * (CellW + 16.f), Cy = 50.f + (Wheel / 2) * (CellH + 8.f);
				const rg_dash_wheel_view& View = Data.Screen.wheels.items[Wheel];
				P.Rect(Cx, Cy, CellW, CellH, DashPanel);
				P.Text(Names[Wheel], Cx + 12.f, Cy + 34.f, 28.f, DashDim);
				P.Text(Utf8Text(View.temp.items), Cx + CellW * 0.5f, Cy + 92.f, 64.f, DashColor(View.temp_color), EAlign::Center);
				P.Text(Utf8Text(View.pressure.items), Cx + 12.f, Cy + CellH - 14.f, 26.f, InkWhite);
				P.Text(Utf8Text(View.brake.items), Cx + CellW - 10.f, Cy + CellH - 14.f, 26.f, DashColor(View.brake_color), EAlign::Right);
				if (View.wear_present != 0)
				{
					const float BarX = Cx + CellW - 160.f, BarY = Cy + 12.f, BarW = 148.f, BarH = 12.f;
					DashBar(P, BarX, BarY, BarW, BarH, View.wear_bar01, DashColor(View.wear_color));
					if (View.flat_spot != 0) P.Rect(BarX + BarW - 6.f, BarY - 6.f, 6.f, BarH + 12.f, InkRed);
				}
			}
		}

		void DrawEngine(FRacingDashPainter& P, float W, float H)
		{
			P.Text(TEXT("MOTEUR · CARBURANT"), 16.f, 36.f, 28.f, InkCyan);
			const float Half = (W - 48.f) / 2.f;
			DrawGauge(P, TEXT("EAU"), EDashSlot::WaterTemperature, 16.f, 56.f, Half, 110.f);
			DrawGauge(P, TEXT("HUILE"), EDashSlot::OilTemperature, 32.f + Half, 56.f, Half, 110.f);

			P.Rect(16.f, 180.f, W - 32.f, H - 190.f, DashPanel);
			const bool bLow = Active(ERacingDashFlag::LowFuel);
			P.Text(TEXT("CARBURANT"), 32.f, 214.f, 24.f, DashDim);
			P.Text(SlotText(EDashSlot::FuelLiters), 32.f, 292.f, 84.f, bLow && Blink(2.f) ? InkRed : InkWhite);
			DashBar(P, 32.f, H - 50.f, 420.f, 22.f, SlotValue(EDashSlot::FuelLiters), bLow ? InkRed : InkGreen);
			const float X = 520.f;
			P.Text(TEXT("MASSE"), X, 206.f, 24.f, DashDim);
			P.Text(SlotText(EDashSlot::FuelMass), X, 244.f, 36.f, InkWhite);
			P.Text(TEXT("DÉBIT"), X + 200.f, 206.f, 24.f, DashDim);
			P.Text(SlotText(EDashSlot::LitersPerMinute), X + 200.f, 244.f, 36.f, InkWhite);
			P.Text(TEXT("AUTONOMIE"), X, 288.f, 24.f, DashDim);
			P.Text(SlotText(EDashSlot::FuelRange), X, 326.f, 36.f, InkWhite);
			P.Text(TEXT("RÉGIME MAX"), X + 200.f, 288.f, 24.f, DashDim);
			P.Text(SlotText(EDashSlot::Redline), X + 200.f, 326.f, 36.f, InkWhite);
		}

		void DrawTiming(FRacingDashPainter& P, float W, float H)
		{
			P.Text(TEXT("CHRONO"), 16.f, 36.f, 28.f, InkCyan);
			const int32 State = static_cast<int32>(SlotValue(EDashSlot::StageState));
			const FString Label = State == 2 ? TEXT("TERMINÉ") : State == 1 ? TEXT("EN COURS") : TEXT("EN ATTENTE DU DÉPART");
			const FLinearColor StateColor = SlotColor(EDashSlot::StageState);
			P.Text(Label, W - 16.f, 36.f, 26.f, StateColor, EAlign::Right);
			P.Text(SlotText(EDashSlot::LapTime), W * 0.5f, 150.f, 110.f, StateColor, EAlign::Center);
			P.Text(TEXT("MEILLEUR"), 40.f, 220.f, 24.f, DashDim);
			P.Text(SlotText(EDashSlot::BestLap), 40.f, 262.f, 46.f, InkWhite);
			P.Text(TEXT("ÉCART"), W - 40.f, 220.f, 24.f, DashDim, EAlign::Right);
			P.Text(SlotText(EDashSlot::Delta), W - 40.f, 262.f, 46.f, SlotColor(EDashSlot::Delta), EAlign::Right);
			P.Text(TEXT("PROGRESSION"), 40.f, 312.f, 22.f, DashDim);
			DashBar(P, 40.f, 322.f, W - 80.f, 16.f, SlotValue(EDashSlot::Checkpoints), InkCyan);
			P.Text(FString(TEXT("Points de passage ")) + SlotText(EDashSlot::Checkpoints), W - 40.f, 312.f, 22.f, DashDim, EAlign::Right);
		}

		void DrawSetup(FRacingDashPainter& P, float W, float H)
		{
			P.Text(TEXT("RÉGLAGES"), 16.f, 36.f, 28.f, InkCyan);
			const TCHAR* Labels[5] = { TEXT("ABS"), TEXT("ANTIPATINAGE (TC)"), TEXT("RÉPARTITION DE FREINAGE"), TEXT("CARTOGRAPHIE MOTEUR"),
				TEXT("LIMITEUR DE STAND") };
			const EDashSlot Slots[5] = { EDashSlot::Abs, EDashSlot::TractionControl, EDashSlot::BrakeBias, EDashSlot::EngineMap, EDashSlot::Pit };
			const float RowH = (H - 56.f) / 5.f;
			for (int32 Row = 0; Row < 5; ++Row)
			{
				const float Y = 52.f + Row * RowH;
				P.Rect(16.f, Y, W - 32.f, RowH - 6.f, DashPanel);
				P.Text(Labels[Row], 32.f, Y + RowH * 0.62f, 26.f, DashDim);
				P.Text(SlotText(Slots[Row]), 560.f, Y + RowH * 0.66f, 34.f, InkWhite);
				// La limite de stand n'a pas de barre.
				if (Row < 4) DashBar(P, 32.f + 360.f, Y + RowH * 0.5f - 8.f, 150.f, 12.f, SlotValue(Slots[Row]), InkCyan);
			}
		}

		void DrawFooter(FRacingDashPainter& P)
		{
			const float Y = P.Height - GenericFooterHeight;
			P.Rect(0.f, Y, P.Width, GenericFooterHeight, DashPanel);
			const FString Shown = CurrentPage();
			const TCHAR* Title = Shown == TEXT("tyres") ? TEXT("PNEUS") : Shown == TEXT("engine") ? TEXT("MOTEUR")
				: Shown == TEXT("timing") ? TEXT("CHRONO") : Shown == TEXT("setup") ? TEXT("RÉGLAGES") : TEXT("COURSE");
			P.Text(Title, 16.f, Y + 22.f, 20.f, DashDim);
			const int32 Count = PageCount();
			for (int32 i = 0; i < Count; ++i)
				DashDisc(P, P.Width - 24.f - (Count - 1 - i) * 22.f, Y + GenericFooterHeight * 0.5f, 6.f,
					i == Data.Screen.page ? InkCyan : FLinearColor(DashDim.R, DashDim.G, DashDim.B, 0.5f));
		}
	};
}

TUniquePtr<FRacingDashLayout> FRacingDashLayout::Create(const FString& Layout, const TArray<FString>& Pages, const FString& FirstPage,
	const FRacingDashLimits& Limits)
{
	if (Layout == TEXT("gt3")) return MakeUnique<FGt3Layout>(Pages, FirstPage, Limits);
	if (Layout == TEXT("lapTimer")) return MakeUnique<FLapTimerLayout>(Pages, FirstPage, Limits);
	if (Layout == TEXT("amg")) return MakeUnique<FAmgLayout>(Pages, FirstPage, Limits);
	// Comme DashboardScreen.Create de Godot : « generic » est aussi la mise en page de repli.
	return MakeUnique<FGenericLayout>(Pages, FirstPage, Limits);
}
