#include "RacingGameStrict.h"
#include "RacingDashboardScreen.h"
#include "RacingHostSettings.h"
#include "rg_host.h"
#include "CanvasItem.h"
#include "CanvasTypes.h"
#include "Engine/Canvas.h"
#include "Engine/Font.h"
#include "Engine/Texture2D.h"
#include "Fonts/CompositeFont.h"
#include "Fonts/FontMeasure.h"
#include "Framework/Application/SlateApplication.h"
#include "ImageUtils.h"
#include "Misc/FileHelper.h"
#include "Misc/Paths.h"
#include "Rendering/SlateRenderer.h"
#include "RenderUtils.h"

namespace
{
	/** Jumelle de DashboardPrimitiveKind (rg_dash_element_info.kind). */
	enum class EPrimitive : int32 { Rect = 0, Text = 1, Bar = 2, Arc = 3, Led = 4, Image = 5 };
	/** Jumelle de DashboardFont (rg_dash_element_info.font). */
	constexpr int32 FontSevenSegment = 1;
	/** Jumelle de DashboardBarDirection (rg_dash_element_info.direction). */
	enum class EBarDirection : int32 { Right = 0, Left = 1, Up = 2, Down = 3, Centered = 4 };

	using EAlign = FRacingDashPainter::EAlign;

	EAlign ToAlign(int32 Align) { return Align == 1 ? EAlign::Center : Align == 2 ? EAlign::Right : EAlign::Left; }

	FLinearColor ToColor(const rg_hud_color& C) { return FLinearColor(C.r / 255.f, C.g / 255.f, C.b / 255.f, C.a / 255.f); }

	/** Police du moteur (Roboto) à la taille demandée en pixels (Slate compte en points à 96 ppp), ou police TrueType du paquet. */
	FSlateFontInfo DashFont(float Size, const FString& FontFile)
	{
		if (!FontFile.IsEmpty())
		{
			static TMap<FString, TSharedPtr<const FCompositeFont>> Cache;
			TSharedPtr<const FCompositeFont>& Composite = Cache.FindOrAdd(FontFile);
			if (!Composite.IsValid())
				Composite = MakeShared<FStandaloneCompositeFont>(FName(TEXT("Default")), FontFile, EFontHinting::Default, EFontLoadingPolicy::LazyLoad);
			return FSlateFontInfo(Composite, Size * 0.75f);
		}
		static TWeakObjectPtr<UFont> Roboto;
		if (!Roboto.IsValid()) Roboto = LoadObject<UFont>(nullptr, TEXT("/Engine/EngineFonts/Roboto.Roboto"));
		return FSlateFontInfo(Roboto.Get(), Size * 0.75f, FName(TEXT("Regular")));
	}

	struct FTextBox
	{
		float Width = 0.f;
		float Ascent = 0.f;
		float LineHeight = 0.f;
	};

	FTextBox Measure(const FString& Value, const FSlateFontInfo& Font)
	{
		FTextBox Box;
		if (!FSlateApplication::IsInitialized()) return Box;
		const TSharedRef<FSlateFontMeasure> Service = FSlateApplication::Get().GetRenderer()->GetFontMeasureService();
		Box.Width = static_cast<float>(Service->Measure(Value, Font).X);
		Box.LineHeight = Service->GetMaxCharacterHeight(Font);
		Box.Ascent = Box.LineHeight + Service->GetBaseline(Font);   // GetBaseline : jambage, négatif
		return Box;
	}

	/** Texte UTF-8 d'un champ de 32 octets de l'image (terminé par 0, ou plein). */
	FString Utf8Text(const uint8 (&Items)[32])
	{
		ANSICHAR Buffer[33] = {};
		FMemory::Memcpy(Buffer, Items, 32);
		return FString(UTF8_TO_TCHAR(Buffer));
	}

	// ---- Police sept segments (DashboardSevenSegment.cs) : chiffres italiques en polygones.
	constexpr float Slant = 0.12f;          // italique : décalage horizontal par unité de hauteur
	constexpr float CellWidth = 0.5f;       // largeur d'une cellule, × hauteur
	constexpr float Advance = 0.64f;        // pas d'un chiffre, × hauteur
	constexpr float NarrowAdvance = 0.26f;  // pas de ':' et '.', × hauteur
	constexpr float SegmentThickness = 0.11f;   // épaisseur d'un segment, × hauteur
	constexpr float GhostAlpha = 0.08f;     // segments éteints

	bool IsNarrow(TCHAR C) { return C == TEXT(':') || C == TEXT('.'); }

	// Bits : a (haut) = 1, b = 2, c = 4, d (bas) = 8, e = 16, f = 32, g (milieu) = 64.
	int32 SegmentMask(TCHAR C)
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

	FVector2D Sheared(float X, float Top, float Height, float LocalX, float LocalY)
	{
		return FVector2D(X + LocalX + (Height - LocalY) * Slant, Top + LocalY);
	}

	/** Segment hexagonal centré sur Axis (ligne ou colonne), de From à To en coordonnées de cellule. */
	void SegmentBar(FRacingDashPainter& P, float X, float Top, float Height, float Axis, float From, float To, bool bVertical, const FLinearColor& Color)
	{
		const float H = Height * SegmentThickness * 0.5f;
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

	void Segment(FRacingDashPainter& P, int32 Index, float X, float Top, float Height, const FLinearColor& Color)
	{
		const float W = Height * CellWidth, T = Height * SegmentThickness, Gap = T * 0.15f, Mid = Height * 0.5f;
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

	void Dot(FRacingDashPainter& P, float X, float Top, float Height, float CenterY, float Size, const FLinearColor& Color)
	{
		const FVector2D Square[4] = { Sheared(X, Top, Height, 0.f, CenterY - Size / 2), Sheared(X, Top, Height, Size, CenterY - Size / 2),
			Sheared(X, Top, Height, Size, CenterY + Size / 2), Sheared(X, Top, Height, 0.f, CenterY + Size / 2) };
		P.Polygon(MakeArrayView(Square, 4), Color);
	}
}

void FRacingDashPainter::Rect(float X, float Y, float W, float H, const FLinearColor& Color)
{
	if (W <= 0.f || H <= 0.f) return;
	FCanvasTileItem Item(FVector2D(X, Y), FVector2D(W, H), Color);
	Item.BlendMode = SE_BLEND_Translucent;
	Canvas.DrawItem(Item);
}

void FRacingDashPainter::Outline(float X, float Y, float W, float H, const FLinearColor& Color, float Thickness)
{
	const float Half = Thickness * 0.5f;
	Rect(X - Half, Y - Half, W + Thickness, Thickness, Color);
	Rect(X - Half, Y + H - Half, W + Thickness, Thickness, Color);
	Rect(X - Half, Y + Half, Thickness, H - Thickness, Color);
	Rect(X + W - Half, Y + Half, Thickness, H - Thickness, Color);
}

void FRacingDashPainter::Polygon(TArrayView<const FVector2D> Points, const FLinearColor& Color)
{
	for (int32 i = 2; i < Points.Num(); ++i)
	{
		FCanvasTriangleItem Item(Points[0], Points[i - 1], Points[i], GWhiteTexture);
		Item.SetColor(Color);
		Item.BlendMode = SE_BLEND_Translucent;
		Canvas.DrawItem(Item);
	}
}

void FRacingDashPainter::Disc(float CenterX, float CenterY, float Radius, const FLinearColor& Color)
{
	if (Radius <= 0.f) return;
	constexpr int32 Sides = 32;
	FVector2D Points[Sides];
	for (int32 i = 0; i < Sides; ++i)
	{
		const float Angle = 2.f * PI * i / Sides;
		Points[i] = FVector2D(CenterX + Radius * FMath::Cos(Angle), CenterY + Radius * FMath::Sin(Angle));
	}
	Polygon(MakeArrayView(Points, Sides), Color);
}

void FRacingDashPainter::Arc(float CenterX, float CenterY, float Radius, float StartDegrees, float EndDegrees, float Thickness, const FLinearColor& Color)
{
	if (Thickness <= 0.f || Radius <= 0.f || Color.A <= 0.f) return;
	const float Start = FMath::DegreesToRadians(StartDegrees), End = FMath::DegreesToRadians(EndDegrees);
	const int32 Steps = FMath::Max(2, FMath::CeilToInt(64.f * FMath::Abs(End - Start) / (2.f * PI)));
	const float Outer = Radius + Thickness * 0.5f, Inner = FMath::Max(0.f, Radius - Thickness * 0.5f);
	for (int32 i = 0; i < Steps; ++i)
	{
		const float A0 = Start + (End - Start) * i / Steps, A1 = Start + (End - Start) * (i + 1) / Steps;
		const FVector2D Quad[4] = {
			{ CenterX + Outer * FMath::Cos(A0), CenterY + Outer * FMath::Sin(A0) }, { CenterX + Outer * FMath::Cos(A1), CenterY + Outer * FMath::Sin(A1) },
			{ CenterX + Inner * FMath::Cos(A1), CenterY + Inner * FMath::Sin(A1) }, { CenterX + Inner * FMath::Cos(A0), CenterY + Inner * FMath::Sin(A0) } };
		Polygon(MakeArrayView(Quad, 4), Color);
	}
}

void FRacingDashPainter::Image(UTexture2D* Texture, float X, float Y, float W, float H, const FLinearColor& Tint)
{
	if (!Texture || !Texture->GetResource() || W <= 0.f || H <= 0.f) return;
	FCanvasTileItem Item(FVector2D(X, Y), Texture->GetResource(), FVector2D(W, H), Tint);
	Item.BlendMode = SE_BLEND_Translucent;
	Canvas.DrawItem(Item);
}

void FRacingDashPainter::Text(const FString& Value, float X, float Baseline, float Size, const FLinearColor& Color, EAlign Align)
{
	if (Value.IsEmpty()) return;
	const FSlateFontInfo Font = DashFont(Size, FontFile);
	const FTextBox Box = Measure(Value, Font);
	const float Left = Align == EAlign::Center ? X - Box.Width * 0.5f : Align == EAlign::Right ? X - Box.Width : X;
	// Mélange par défaut de l'élément (alpha des glyphes) : ne pas le remplacer.
	FCanvasTextItem Item(FVector2D(FMath::RoundToFloat(Left), FMath::RoundToFloat(Baseline - Box.Ascent)), FText::FromString(Value), Font, Color);
	Canvas.DrawItem(Item);
}

void FRacingDashPainter::Multiline(const FString& Value, float X, float FirstBaseline, float MaxWidth, float Size, int32 MaxLines,
	const FLinearColor& Color, EAlign Align)
{
	const FSlateFontInfo Font = DashFont(Size, FontFile);
	TArray<FString> Paragraphs, Lines;
	Value.ParseIntoArray(Paragraphs, TEXT("\n"), false);
	for (const FString& Paragraph : Paragraphs)
	{
		TArray<FString> Words;
		Paragraph.ParseIntoArrayWS(Words);
		FString Line;
		for (const FString& Word : Words)
		{
			const FString Candidate = Line.IsEmpty() ? Word : Line + TEXT(" ") + Word;
			if (!Line.IsEmpty() && Measure(Candidate, Font).Width > MaxWidth)
			{
				Lines.Add(Line);
				Line = Word;
			}
			else Line = Candidate;
		}
		Lines.Add(Line);
	}
	const float LineHeight = Measure(Value, Font).LineHeight;
	for (int32 i = 0; i < FMath::Min(Lines.Num(), MaxLines); ++i)
		Text(Lines[i], X, FirstBaseline + i * LineHeight, Size, Color, Align);
}

void FRacingDashPainter::SevenSegment(const FString& Value, float X, float Top, float SegHeight, float MaxWidth, EAlign Align, const FLinearColor& Color)
{
	if (Value.IsEmpty() || SegHeight <= 0.f) return;
	float Measured = 0.f;
	for (const TCHAR C : Value) Measured += IsNarrow(C) ? NarrowAdvance : Advance;
	Measured = (Measured - (Advance - CellWidth)) * SegHeight + SegHeight * Slant;
	if (MaxWidth > 0.f && Measured > MaxWidth)
	{
		Top += SegHeight * (1.f - MaxWidth / Measured) / 2.f;
		SegHeight *= MaxWidth / Measured;
		Measured = MaxWidth;
	}
	X = Align == EAlign::Center ? X - Measured / 2.f : Align == EAlign::Right ? X - Measured : X;
	const FLinearColor Ghost(Color.R, Color.G, Color.B, Color.A * GhostAlpha);
	for (const TCHAR C : Value)
	{
		if (IsNarrow(C))
		{
			const float Size = SegHeight * SegmentThickness, DotX = X + (SegHeight * NarrowAdvance - Size) / 2.f - SegHeight * 0.04f;
			if (C == TEXT(':'))
			{
				Dot(*this, DotX, Top, SegHeight, SegHeight * 0.3f, Size, Color);
				Dot(*this, DotX, Top, SegHeight, SegHeight * 0.7f, Size, Color);
			}
			else Dot(*this, DotX, Top, SegHeight, SegHeight - Size / 2.f, Size, Color);
			X += SegHeight * NarrowAdvance;
			continue;
		}
		const int32 Bits = SegmentMask(C);
		for (int32 i = 0; i < 7; ++i) Segment(*this, i, X, Top, SegHeight, (Bits & (1 << i)) != 0 ? Color : Ghost);
		if (C == TEXT('+')) SegmentBar(*this, X, Top, SegHeight, SegHeight * CellWidth / 2.f, SegHeight * 0.22f, SegHeight * 0.78f, true, Color);
		X += SegHeight * Advance;
	}
}

void FRacingDashPainter::PushTransform(float PivotX, float PivotY, float OffsetX, float OffsetY, float Scale, float RotationDegrees)
{
	// Un point p devient R(S(p - pivot)) + pivot + décalage ; rotation positive = sens horaire (Y vers le bas).
	const FMatrix Matrix = FTranslationMatrix(FVector(-PivotX, -PivotY, 0.0)) * FScaleMatrix(FVector(Scale, Scale, 1.0))
		* FRotationMatrix(FRotator(0.0, RotationDegrees, 0.0)) * FTranslationMatrix(FVector(PivotX + OffsetX, PivotY + OffsetY, 0.0));
	Canvas.Canvas->PushRelativeTransform(Matrix);
}

void FRacingDashPainter::PopTransform()
{
	Canvas.Canvas->PopTransform();
}

FRacingDashScreen::~FRacingDashScreen() = default;

void FRacingDashScreen::AddReferencedObjects(FReferenceCollector& Collector)
{
	Collector.AddReferencedObjects(Images);
}

FRacingDashScreen::FRacingDashScreen(const rg_display_info& Info, const FString& InPackageDirectory)
	: PackageDirectory(InPackageDirectory)
{
	for (int32 i = 0; i < Info.page_count; ++i) PageIds.Add(UTF8_TO_TCHAR(Info.pages && Info.pages[i] ? Info.pages[i] : ""));
	const FString First = UTF8_TO_TCHAR(Info.first_page ? Info.first_page : "");
	Page = FMath::Max(0, PageIds.IndexOfByKey(First));
	const rg_display_screen* Description = Info.screen;
	if (!Description) return;
	Background = ToColor(Description->background);
	auto ReadElements = [](const rg_dash_element_info* Source, int32 Count)
	{
		TArray<FRacingDashElement> Result;
		for (int32 i = 0; Source && i < Count; ++i)
		{
			const rg_dash_element_info& S = Source[i];
			FRacingDashElement& E = Result.AddDefaulted_GetRef();
			E.Kind = S.kind; E.Slot = S.slot;
			E.X = S.x; E.Y = S.y; E.Width = S.width; E.Height = S.height;
			E.bFixedText = S.fixed_text != nullptr;
			if (S.fixed_text) E.FixedText = UTF8_TO_TCHAR(S.fixed_text);
			E.FontSize = S.font_size; E.Align = S.align; E.Font = S.font; E.MaxLines = S.max_lines;
			E.StrokeWidth = S.stroke_width; E.Direction = S.direction;
			E.StartDegrees = S.start_degrees; E.EndDegrees = S.end_degrees; E.Thickness = S.thickness;
			for (int32 k = 0; S.image_paths && k < S.image_count; ++k) E.ImagePaths.Add(UTF8_TO_TCHAR(S.image_paths[k] ? S.image_paths[k] : ""));
			E.PivotX = S.pivot_x; E.PivotY = S.pivot_y;
		}
		return Result;
	};
	for (int32 i = 0; Description->page_layouts && i < Description->page_layout_count; ++i)
		PageElements.Add(ReadElements(Description->page_layouts[i].elements, Description->page_layouts[i].element_count));
	Layers = ReadElements(Description->layers, Description->layer_count);
	if (Description->has_notice)
	{
		const rg_dash_notice_info& N = Description->notice;
		FRacingDashNotice Frame;
		Frame.X = N.x; Frame.Y = N.y; Frame.Width = N.width; Frame.Height = N.height;
		Frame.Fill = ToColor(N.fill); Frame.Stroke = ToColor(N.stroke); Frame.TextColor = ToColor(N.text_color);
		Frame.StrokeWidth = N.stroke_width; Frame.FontSize = N.font_size; Frame.TextBaseline = N.text_baseline; Frame.Padding = N.padding;
		Frame.Align = N.align; Frame.MaxLines = N.max_lines; Frame.bFade = N.fade != 0;
		NoticeFrame = Frame;
	}
	if (Description->font_file && *Description->font_file && !PackageDirectory.IsEmpty())
	{
		FString Full = FPaths::Combine(PackageDirectory, UTF8_TO_TCHAR(Description->font_file));
		FPaths::CollapseRelativeDirectories(Full);
		if (FPaths::FileExists(Full)) FontFile = Full;
		else UE_LOG(LogRacingHost, Warning, TEXT("RG_DASH police absente, police du moteur utilisee : %s"), *Full);
	}
}

TUniquePtr<FRacingDashScreen> FRacingDashScreen::CreateChecker()
{
	TUniquePtr<FRacingDashScreen> Result(new FRacingDashScreen());
	Result->bChecker = true;
	Result->Background = FLinearColor(0.015f, 0.02f, 0.03f);
	return Result;
}

void FRacingDashScreen::Present(const rg_dashboard_screen_view& InScreen, bool bSecond, double InClock)
{
	Screen = InScreen;
	Clock = InClock;
	if (PageIds.Num() > 0) Page = FMath::Clamp<int32>(bSecond ? InScreen.lap_timer_page : InScreen.page, 0, PageIds.Num() - 1);
}

void FRacingDashScreen::Notify(const FString& Text, double InClock)
{
	Notice = Text;
	NoticeUntil = InClock + RG_DASHBOARD_NOTICE_SECONDS;
}

void FRacingDashScreen::Draw(UCanvas& Canvas, float Width, float Height)
{
	FRacingDashPainter P(Canvas, Width, Height, FontFile);
	P.Rect(0.f, 0.f, Width, Height, Background);
	if (bChecker)
	{
		DrawChecker(P);
		return;
	}
	if (PageElements.IsValidIndex(Page))
		for (const FRacingDashElement& E : PageElements[Page]) DrawElement(P, E);
	for (const FRacingDashElement& E : Layers) DrawElement(P, E);
	if (NoticeFrame && Clock < NoticeUntil) DrawNotice(P);
}

void FRacingDashScreen::DrawElement(FRacingDashPainter& P, const FRacingDashElement& E)
{
	if (E.Slot < 0 || E.Slot >= static_cast<int32>(sizeof(rg_dash_elements) / sizeof(rg_dash_element_view))) return;
	const rg_dash_element_view& View = Screen.elements.items[E.Slot];
	if (View.visible == 0 || View.opacity <= 0.f) return;
	FLinearColor Color = ToColor(View.color), Secondary = ToColor(View.secondary);
	Color.A *= View.opacity;
	Secondary.A *= View.opacity;
	// Transformation reçue de l'hôte : décalage, puis rotation et échelle autour du pivot.
	const bool bTransformed = View.offset_x != 0.f || View.offset_y != 0.f || View.scale != 1.f || View.rotation_degrees != 0.f;
	if (bTransformed) P.PushTransform(E.PivotX, E.PivotY, View.offset_x, View.offset_y, View.scale, View.rotation_degrees);
	switch (static_cast<EPrimitive>(E.Kind))
	{
	case EPrimitive::Rect:
		if (Color.A > 0.f) P.Rect(E.X, E.Y, E.Width, E.Height, Color);
		if (E.StrokeWidth > 0.f && Secondary.A > 0.f) P.Outline(E.X, E.Y, E.Width, E.Height, Secondary, E.StrokeWidth);
		break;
	case EPrimitive::Text:
	{
		const FString Value = E.bFixedText ? E.FixedText : Utf8Text(View.text.items);
		if (Value.IsEmpty()) break;
		// x = bord gauche, centre ou bord droit de la boîte de largeur w ; sans largeur, le texte part de x (comme Godot).
		const EAlign Align = E.Width > 0.f ? ToAlign(E.Align) : EAlign::Left;
		if (E.Font == FontSevenSegment) P.SevenSegment(Value, E.X, E.Y, E.FontSize, E.Width, ToAlign(E.Align), Color);
		else if (E.MaxLines > 1 && E.Width > 0.f)
			P.Multiline(Value, E.X, E.Y, E.Width, static_cast<float>(FMath::Max(1, FMath::RoundToInt(E.FontSize))), E.MaxLines, Color, Align);
		else P.Text(Value, E.X, E.Y, static_cast<float>(FMath::Max(1, FMath::RoundToInt(E.FontSize))), Color, Align);
		break;
	}
	case EPrimitive::Bar:
	{
		if (Secondary.A > 0.f) P.Rect(E.X, E.Y, E.Width, E.Height, Secondary);
		if (E.Direction == static_cast<int32>(EBarDirection::Centered))
		{
			const float Half = FMath::Clamp(View.value, -1.f, 1.f) * E.Width * 0.5f, Middle = E.X + E.Width * 0.5f;
			if (Half != 0.f) P.Rect(FMath::Min(Middle, Middle + Half), E.Y, FMath::Abs(Half), E.Height, Color);
			break;
		}
		const float F = FMath::Clamp(View.value, 0.f, 1.f);
		if (F <= 0.f) break;
		switch (static_cast<EBarDirection>(E.Direction))
		{
		case EBarDirection::Left: P.Rect(E.X + E.Width - E.Width * F, E.Y, E.Width * F, E.Height, Color); break;
		case EBarDirection::Up: P.Rect(E.X, E.Y + E.Height - E.Height * F, E.Width, E.Height * F, Color); break;
		case EBarDirection::Down: P.Rect(E.X, E.Y, E.Width, E.Height * F, Color); break;
		case EBarDirection::Right:
			case EBarDirection::Centered:
			default: P.Rect(E.X, E.Y, E.Width * F, E.Height, Color); break;
		}
		break;
	}
	case EPrimitive::Arc:
	{
		const float CenterX = E.X + E.Width * 0.5f, CenterY = E.Y + E.Height * 0.5f;
		const float Radius = FMath::Min(E.Width, E.Height) * 0.5f - E.Thickness * 0.5f;
		P.Arc(CenterX, CenterY, Radius, E.StartDegrees, E.EndDegrees, E.Thickness, Secondary);
		const float F = FMath::Clamp(View.value, 0.f, 1.f);
		if (F > 0.f) P.Arc(CenterX, CenterY, Radius, E.StartDegrees, E.StartDegrees + (E.EndDegrees - E.StartDegrees) * F, E.Thickness, Color);
		break;
	}
	case EPrimitive::Led:
	{
		const float CenterX = E.X + E.Width * 0.5f, CenterY = E.Y + E.Height * 0.5f, Radius = FMath::Min(E.Width, E.Height) * 0.5f;
		if (Color.A > 0.f) P.Disc(CenterX, CenterY, Radius, Color);
		if (E.StrokeWidth > 0.f && Secondary.A > 0.f) P.Arc(CenterX, CenterY, Radius, 0.f, 360.f, E.StrokeWidth, Secondary);
		break;
	}
	case EPrimitive::Image:
		if (E.ImagePaths.Num() > 0)
			P.Image(LoadImage(E.ImagePaths[View.frame % E.ImagePaths.Num()]), E.X, E.Y, E.Width, E.Height, Color);
		break;
	default:
		break;
	}
	if (bTransformed) P.PopTransform();
}

void FRacingDashScreen::DrawNotice(FRacingDashPainter& P)
{
	const FRacingDashNotice& N = *NoticeFrame;
	const float Fade = !N.bFade ? 1.f : FMath::Clamp(static_cast<float>((NoticeUntil - Clock) / RG_DASHBOARD_NOTICE_FADE_SECONDS), 0.f, 1.f);
	auto Faded = [Fade](FLinearColor Color) { Color.A *= Fade; return Color; };
	P.Rect(N.X, N.Y, N.Width, N.Height, Faded(N.Fill));
	if (N.StrokeWidth > 0.f) P.Outline(N.X, N.Y, N.Width, N.Height, Faded(N.Stroke), N.StrokeWidth);
	// Texte dans la largeur utile du cadre, ligne de base à TextBaseline du haut.
	const float Width = N.Width - 2.f * N.Padding;
	const EAlign Align = ToAlign(N.Align);
	const float Anchor = N.X + N.Padding + (Align == EAlign::Center ? Width * 0.5f : Align == EAlign::Right ? Width : 0.f);
	const float Size = static_cast<float>(FMath::Max(1, FMath::RoundToInt(N.FontSize)));
	if (N.MaxLines > 1) P.Multiline(Notice, Anchor, N.Y + N.TextBaseline, Width, Size, N.MaxLines, Faded(N.TextColor), Align);
	else P.Text(Notice, Anchor, N.Y + N.TextBaseline, Size, Faded(N.TextColor), Align);
}

void FRacingDashScreen::DrawChecker(FRacingDashPainter& P)
{
	const float W = P.Width / 8.f, H = P.Height / 8.f;
	const float Size = FMath::Min(H * 0.9f, W * 0.55f);
	for (int32 Row = 0; Row < 8; ++Row)
		for (int32 Column = 0; Column < 8; ++Column)
		{
			const int32 Number = Row * 8 + Column;
			const bool bLight = ((Row + Column) & 1) == 0;
			FLinearColor Fill = bLight ? FLinearColor(0.85f, 0.85f, 0.85f) : FLinearColor(0.08f, 0.08f, 0.08f);
			if (Number == 0) Fill = FLinearColor(0.9f, 0.05f, 0.05f);
			if (Number == 7) Fill = FLinearColor(0.05f, 0.75f, 0.1f);
			if (Number == 56) Fill = FLinearColor(0.1f, 0.25f, 0.95f);
			P.Rect(Column * W, Row * H, W, H, Fill);
			P.Text(FString::FromInt(Number), (Column + 0.5f) * W, Row * H + H * 0.5f + Size * 0.36f, Size,
				bLight && Number != 0 && Number != 56 ? FLinearColor::Black : FLinearColor::White, EAlign::Center);
		}
}

UTexture2D* FRacingDashScreen::LoadImage(const FString& RelativePath)
{
	if (PackageDirectory.IsEmpty() || MissingImages.Contains(RelativePath)) return nullptr;
	if (const TObjectPtr<UTexture2D>* Found = Images.Find(RelativePath)) return Found->Get();
	FString Full = FPaths::Combine(PackageDirectory, RelativePath);
	FPaths::CollapseRelativeDirectories(Full);
	UTexture2D* Texture = FPaths::FileExists(Full) ? FImageUtils::ImportFileAsTexture2D(Full) : nullptr;
	if (!Texture)
	{
		UE_LOG(LogRacingHost, Warning, TEXT("RG_DASH image absente ou illisible : %s"), *Full);
		MissingImages.Add(RelativePath);
		return nullptr;
	}
	// Couleurs sRGB écrites telles quelles sur la toile à gamma 1 : pas de décodage à l'échantillonnage.
	Texture->SRGB = false;
	Texture->UpdateResource();
	Images.Add(RelativePath, Texture);
	return Texture;
}
