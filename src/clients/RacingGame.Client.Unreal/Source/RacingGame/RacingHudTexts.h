#pragma once

#include "CoreMinimal.h"
#include "RacingHostApi.h"

/**
 * Textes du HUD recomposés seulement quand la valeur affichée change : chaque texte garde la clé de ce qu'il montre (entier arrondi tel
 * qu'affiché, ou octets du champ UTF-8) et sa chaîne ; tant que la clé est la même, la même chaîne est rendue, sans reformatage ni
 * allocation. Même règle que MinimalHud côté Godot (valeur arrondie affichée inchangée : rien). Fil du jeu seulement.
 */
class FRacingHudTexts
{
public:
	/** Champs UTF-8 publiés par l'hôte. */
	enum class EField : uint8 { Speed, Rpm, Gear, Stage, Fuel, Weather, GearDiagnostic, Steering, RoadWheels, ReplayStatus, ReplayWarning, ReplayHelp,
		RacePosition, RaceLap, RaceGap, RacePenalty, RaceBanner,
		RaceLine0, RaceLine1, RaceLine2, RaceLine3, RaceLine4, RaceLine5, RaceLine6, RaceLine7, RaceLine8, RaceLine9, Count };
	/** Lignes de la tour du classement de course (rg_race_standing_lines). */
	static constexpr int32 RaceLineCount = 10;
	static EField RaceLine(int32 Index) { return static_cast<EField>(static_cast<int32>(EField::RaceLine0) + Index); }
	/** Textes découpés aux mots (largeur donnée par le dessin). */
	enum class EWrap : uint8 { Status, ReplayWarning, Count };

	/** Texte d'un champ UTF-8 de taille fixe (jusqu'au premier 0) ; la même chaîne tant que les octets utiles ne changent pas. */
	template <int32 Capacity>
	const FString& Utf8(EField Field, const uint8 (&Items)[Capacity]) { return Utf8Bytes(Field, Items, Capacity); }
	const FString& Utf8Bytes(EField Field, const uint8* Items, int32 Capacity);
	/** Même chose pour un emplacement numéroté sans champ nommé (éléments texte d'un écran de bord). */
	const FString& Utf8Indexed(int32 Index, const uint8* Items, int32 Capacity);

	/** Ligne de la spéciale, suivie de l'heure locale (HH:mm) si ClockMinutes >= 0. */
	const FString& StageLine(const rg_utf8_text64& Stage, int32 ClockMinutes);
	/** « volant · roues » de la barre de commande. */
	const FString& SteeringLine(const rg_hud_view& Hud);
	/** Ouvertures d'aéro actives ; vide sans aéro active. */
	const FString& Aero(const rg_tyres_view& Tyres);
	/** Push-to-pass et charge hybride ; vide sans l'un ni l'autre. */
	const FString& Powertrain(const rg_powertrain_view& Power);
	/** Température moyenne d'une roue ; NaN : « —° ». */
	const FString& TyreTemperature(int32 Wheel, float Mean);
	/** Usure (0 à 1, NaN sans donnée) et plat (mm, NaN sans donnée) d'une roue ; bShowFlat : plat affiché (au-delà de 0,1 mm). */
	const FString& TyreWear(int32 Wheel, float Wear01, float FlatMm, bool& bShowFlat);
	/** Fenêtres de température optimale avant et arrière. */
	const FString& OptimalWindows(bool bFront, bool bRear, const float Optimal[4]);
	/** Bandeau de pause : état de la pause (rg_pause_state) et décompte de reprise ; vide en course. */
	const FString& Pause(int32 PauseState, float ResumeCountdown);

	/** Découpage de Text par Compute, refait seulement quand le texte ou la largeur changent. */
	template <typename TCompute>
	const TArray<FString>& Wrapped(EWrap Which, const FString& Text, float Width, TCompute&& Compute)
	{
		FWrap& Slot = Wraps[static_cast<int32>(Which)];
		if (!Slot.bValid || Slot.Width != Width || !Slot.Source.Equals(Text, ESearchCase::CaseSensitive))
		{
			Slot.bValid = true;
			Slot.Width = Width;
			Slot.Source = Text;
			Slot.Lines = Compute();
			++RebuildCount;
		}
		return Slot.Lines;
	}

	/** Nombre de textes recomposés depuis la création : constant tant que rien d'affiché ne change. */
	int32 Rebuilds() const { return RebuildCount; }

private:
	static constexpr int32 KeyMax = 8;
	struct FBytes { TArray<uint8, TInlineAllocator<64>> Bytes; bool bValid = false; int32 Version = 0; FString Text; };
	struct FKeyed { int32 Key[KeyMax] = {}; int32 Count = 0; bool bValid = false; FString Text; };
	struct FWrap { bool bValid = false; float Width = 0.f; FString Source; TArray<FString> Lines; };

	/** Vrai, et clé retenue, si Key diffère de celle du texte (ou n'existe pas encore) : le texte est alors à recomposer. */
	bool Stale(FKeyed& Slot, std::initializer_list<int32> Key);

	const FString& Cached(FBytes& Slot, const uint8* Items, int32 Capacity);

	FBytes Fields[static_cast<int32>(EField::Count)];
	TArray<FBytes> Indexed;
	FKeyed StageComposed, SteeringComposed, AeroText, PowertrainText, OptimalText, PauseText;
	FKeyed Temperatures[4], Wears[4];
	FWrap Wraps[static_cast<int32>(EWrap::Count)];
	int32 RebuildCount = 0;
};
