#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"
#include "RacingHudTexts.h"
#include "UObject/GCObject.h"

class UCanvas;
class UTexture2D;

/**
 * Dessin sur la toile d'un écran avec les primitives du contrat (docs/ARCHITECTURE.md, « Écrans de bord ») : pixels de l'écran,
 * couleurs sRGB écrites telles quelles (cible à gamma 1, décodée par M_RgDashScreen), texte placé par sa ligne de base,
 * taille = cadratin en pixels.
 */
class FRacingDashPainter
{
public:
	enum class EAlign { Left, Center, Right };

	/** FontFile : police TrueType déjà résolue (chemin complet) ; vide = police du moteur. */
	FRacingDashPainter(UCanvas& InCanvas, float InWidth, float InHeight, const FString& InFontFile = FString())
		: Width(InWidth), Height(InHeight), FontFile(InFontFile), Canvas(InCanvas) {}

	void Rect(float X, float Y, float W, float H, const FLinearColor& Color);
	/** Contour d'épaisseur Thickness à cheval sur les bords, comme DrawRect non rempli. */
	void Outline(float X, float Y, float W, float H, const FLinearColor& Color, float Thickness);
	/** Polygone convexe plein. */
	void Polygon(TArrayView<const FVector2D> Points, const FLinearColor& Color);
	/** Disque plein (polygone convexe). */
	void Disc(float CenterX, float CenterY, float Radius, const FLinearColor& Color);
	/** Arc de cercle d'épaisseur Thickness centrée sur Radius ; angles en degrés, 0 à droite, sens horaire (Y vers le bas). */
	void Arc(float CenterX, float CenterY, float Radius, float StartDegrees, float EndDegrees, float Thickness, const FLinearColor& Color);
	/** Image étirée sur la boîte, teintée par Tint. */
	void Image(UTexture2D* Texture, float X, float Y, float W, float H, const FLinearColor& Tint);
	/** Left : X = bord gauche ; Center : X = milieu ; Right : X = bord droit. */
	void Text(const FString& Value, float X, float Baseline, float Size, const FLinearColor& Color, EAlign Align = EAlign::Left);
	/** Texte coupé aux mots dans MaxWidth, MaxLines lignes au plus ; X comme pour Text, lignes espacées de la hauteur de ligne. */
	void Multiline(const FString& Value, float X, float FirstBaseline, float MaxWidth, float Size, int32 MaxLines, const FLinearColor& Color,
		EAlign Align);
	/** Police sept segments (chiffres italiques en polygones) : Top = haut des chiffres, réduits pour tenir dans MaxWidth si positif. */
	void SevenSegment(const FString& Value, float X, float Top, float Height, float MaxWidth, EAlign Align, const FLinearColor& Color);
	/** Transformation animée : rotation et échelle autour de Pivot, puis décalage ; à défaire par PopTransform. */
	void PushTransform(float PivotX, float PivotY, float OffsetX, float OffsetY, float Scale, float RotationDegrees);
	void PopTransform();

	const float Width, Height;

private:
	FString FontFile;
	UCanvas& Canvas;
};

/** Une primitive résolue par l'hôte (rg_dash_element_info), copiée à la création : le bloc de l'hôte n'est pas gardé. */
struct FRacingDashElement
{
	int32 Kind = 0;
	int32 Slot = -1;
	float X = 0.f, Y = 0.f, Width = 0.f, Height = 0.f;
	bool bFixedText = false;
	FString FixedText;
	float FontSize = 0.f;
	int32 Align = 0, Font = 0, MaxLines = 1;
	float StrokeWidth = 0.f;
	int32 Direction = 0;
	float StartDegrees = 0.f, EndDegrees = 0.f, Thickness = 0.f;
	TArray<FString> ImagePaths;
	float PivotX = 0.f, PivotY = 0.f;
};

/** Cadre de la notification d'une valeur changée (rg_dash_notice_info). */
struct FRacingDashNotice
{
	float X = 0.f, Y = 0.f, Width = 0.f, Height = 0.f;
	FLinearColor Fill = FLinearColor::Black, Stroke = FLinearColor::Black, TextColor = FLinearColor::White;
	float StrokeWidth = 0.f, FontSize = 0.f, TextBaseline = 0.f, Padding = 0.f;
	int32 Align = 0, MaxLines = 1;
	bool bFade = false;
};

/**
 * Un écran décrit en JSON (rg_display_info.screen) : dessine les éléments de la page affichée puis ceux des calques avec les valeurs
 * publiées par l'hôte (rg_dashboard_screen_view.elements[slot]). Aucune règle : texte, couleur, fraction, visibilité et transformation
 * viennent de l'hôte ; le même code sert tous les véhicules. Portage du client Godot.
 */
class FRacingDashScreen : public FGCObject
{
public:
	/** PackageDirectory : dossier du paquet du véhicule, base de la police et des images. */
	FRacingDashScreen(const rg_display_info& Info, const FString& PackageDirectory);
	virtual ~FRacingDashScreen() override;
	virtual void AddReferencedObjects(FReferenceCollector& Collector) override;
	virtual FString GetReferencerName() const override { return TEXT("FRacingDashScreen"); }

	/** Diagnostic -rgdashdebug=1 : damier 8×8 numéroté (0 en haut à gauche, par lignes) ; coins rouge, vert, bleu = HG, HD, BG. */
	static TUniquePtr<FRacingDashScreen> CreateChecker();

	/** Retient l'image de l'hôte ; bSecond : écran du chrono, dont la page est lap_timer_page. */
	void Present(const rg_dashboard_screen_view& InScreen, bool bSecond, double InClock);
	void Notify(const FString& Text, double InClock);
	void Draw(UCanvas& Canvas, float Width, float Height);

	int32 PageCount() const { return PageIds.Num(); }

private:
	void DrawElement(FRacingDashPainter& P, const FRacingDashElement& E);
	void DrawNotice(FRacingDashPainter& P);
	void DrawChecker(FRacingDashPainter& P);
	UTexture2D* LoadImage(const FString& RelativePath);

	FRacingDashScreen() = default;

	TArray<FString> PageIds;
	TArray<TArray<FRacingDashElement>> PageElements;
	TArray<FRacingDashElement> Layers;
	TOptional<FRacingDashNotice> NoticeFrame;
	FLinearColor Background = FLinearColor::Black;
	FString PackageDirectory;
	/** Chemin complet de la police TrueType du paquet ; vide = police du moteur. */
	FString FontFile;
	int32 Page = 0;
	bool bChecker = false;
	rg_dashboard_screen_view Screen = {};
	/** Texte de chaque élément : recomposé seulement quand ses octets changent. */
	FRacingHudTexts ElementTexts;
	double Clock = 0.0;
	double NoticeUntil = 0.0;
	FString Notice;
	TMap<FString, TObjectPtr<UTexture2D>> Images;
	TSet<FString> MissingImages;
};
