#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

class UCanvas;

/** Jumelle de DashboardSignalId (FrameView.Dashboard.cs) : indices de rg_dashboard_view.values et bits de available_mask. */
enum class ERacingSignal : int32
{
	EngineRunning = 0, RevLimiter = 1, AbsActive = 2, TcActive = 3, PitLimiter = 4, PitSpeeding = 5, LowFuel = 6, EngineAlarm = 7,
	RainLight = 8, Rpm = 9, Gear = 10, SpeedKph = 11, UpshiftRpm = 12, FuelFraction = 13, FuelKg = 14, WaterTempC = 15, OilTempC = 16,
	TireTempMaxC = 17, TirePressureMaxBar = 18, BrakeTempMaxC = 19, AbsLevel = 20, TcLevel = 21, BrakeBiasFrontPercent = 22,
	ThrottleShape = 23, EngineMap = 24, LapDeltaSeconds = 25, StageState = 26, EngineDamage01 = 27, DamageWarning = 28
};

/** Données d'une image dessinées par les écrans (DashboardScreenData de Godot), copiées de rg_frame_view. */
struct FRacingDashData
{
	rg_dashboard_view Signals = {};
	rg_stage_view Stage = {};
	rg_tyres_view Tyres = {};
};

/** Constantes du véhicule lues par les mises en page (DashboardScreenLimits de Godot), tirées de rg_vehicle_visual_info. */
struct FRacingDashLimits
{
	float FuelDensityKgPerLiter = 0.f;
	float PitLimitKph = 0.f;
};

/**
 * Dessin sur la toile d'un écran avec les primitives de Control (Godot) : pixels de l'écran, couleurs sRGB écrites telles quelles
 * (cible à gamma 1, décodée par M_RgDashScreen), texte placé par sa ligne de base, taille = cadratin en pixels.
 */
class FRacingDashPainter
{
public:
	enum class EAlign { Left, Center, Right };

	FRacingDashPainter(UCanvas& InCanvas, float InWidth, float InHeight) : Width(InWidth), Height(InHeight), Canvas(InCanvas) {}

	void Rect(float X, float Y, float W, float H, const FLinearColor& Color);
	/** Contour d'épaisseur Thickness à cheval sur les bords, comme DrawRect non rempli. */
	void Outline(float X, float Y, float W, float H, const FLinearColor& Color, float Thickness);
	/** Polygone convexe plein. */
	void Polygon(TArrayView<const FVector2D> Points, const FLinearColor& Color);
	/** Center : X = milieu ; Right : X = bord droit. */
	void Text(const FString& Value, float X, float Baseline, float Size, const FLinearColor& Color, EAlign Align = EAlign::Left);
	/** Texte centré coupé aux mots dans MaxWidth, MaxLines lignes au plus. */
	void MultilineCentered(const FString& Value, float CenterX, float FirstBaseline, float MaxWidth, float Size, int32 MaxLines,
		const FLinearColor& Color);

	const float Width, Height;

private:
	UCanvas& Canvas;
};

/** Une mise en page (DashboardScreen de Godot) : pages, état suivi d'une image à l'autre, dessin. */
class FRacingDashLayout
{
public:
	FRacingDashLayout(const TArray<FString>& InPages, const FString& FirstPage, const FRacingDashLimits& InLimits);
	virtual ~FRacingDashLayout() = default;

	/** Portage de la mise en page nommée par rg_display_info.layout ; nul si elle n'est pas portée (amg, generic). */
	static TUniquePtr<FRacingDashLayout> Create(const FString& Layout, const TArray<FString>& Pages, const FString& FirstPage,
		const FRacingDashLimits& Limits);
	/** Diagnostic -rgdashdebug=1 : damier 8×8 numéroté (0 en haut à gauche, par lignes) ; coins rouge, vert, bleu = HG, HD, BG. */
	static TUniquePtr<FRacingDashLayout> CreateChecker();

	void Present(const FRacingDashData& InData, double InClock);
	void StepPage(int32 Delta);
	void Notify(const FString& Text, double InClock);
	void Draw(FRacingDashPainter& Painter);
	FString CurrentPage() const { return Pages.IsValidIndex(Page) ? Pages[Page] : FString(); }

protected:
	virtual void DrawLayout(FRacingDashPainter& Painter) = 0;
	virtual void OnPresented() {}
	virtual void DrawNotice(FRacingDashPainter& Painter) {}

	bool Available(ERacingSignal Id) const { return (Data.Signals.available_mask & (1ull << static_cast<int32>(Id))) != 0; }
	TOptional<float> Signal(ERacingSignal Id) const;
	float SignalOr0(ERacingSignal Id) const { return Signal(Id).Get(0.f); }
	bool Active(ERacingSignal Id) const { return SignalOr0(Id) > 0.5f; }
	bool Blink(float Hertz) const { return static_cast<int64>(Clock * Hertz * 2.0) % 2 == 0; }
	bool StageRunning() const { return Data.Stage.state == 1; }
	bool StageFinished() const { return Data.Stage.state == 2; }
	TOptional<double> StageDelta() const { return (Data.Stage.flags & 1) ? TOptional<double>(Data.Stage.delta_seconds) : TOptional<double>(); }
	TOptional<double> StageBest() const { return (Data.Stage.flags & 2) ? TOptional<double>(Data.Stage.best_seconds) : TOptional<double>(); }
	static FString FormatTime(double Seconds);
	/** Format « +0.00;-0.00;0.00 » de .NET. */
	static FString FormatSplit(double Seconds);

	FRacingDashData Data;
	FRacingDashLimits Limits;
	double Clock = 0.0;
	double NoticeUntil = 0.0;
	FString Notice;

private:
	TArray<FString> Pages;
	int32 Page = 0;
};
