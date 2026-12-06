#include "RacingHostSubsystem.h"
#include "RacingHostSettings.h"
#include "Engine/GameInstance.h"
#include "Engine/World.h"
#include "HAL/IConsoleManager.h"

// Relevé des grandeurs brutes de la vue que les autres fonctions n'utilisent qu'après calcul de l'hôte (textes, nombres de particules), même
// contenu que le panneau de télémétrie de Godot (FfbTelemetryHud.PresentReadout). Console : rg.ViewReadout, une ligne de journal par rubrique.
namespace
{
	void LogViewReadout(UWorld* World)
	{
		UGameInstance* Instance = World ? World->GetGameInstance() : nullptr;
		URacingHostSubsystem* Host = Instance ? Instance->GetSubsystem<URacingHostSubsystem>() : nullptr;
		const rg_frame_view* View = Host ? Host->GetLastView() : nullptr;
		if (!View)
		{
			UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW aucune image"));
			return;
		}
		const rg_stage_view& Stage = View->stage;
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW rapport %d, speciale %d (drapeaux %d) %.2f s, ecart %.2f, meilleur %.2f, avancement %.0f %%, controles %d/%d"),
			View->dynamics.gear, Stage.state, Stage.flags, Stage.elapsed_seconds, Stage.delta_seconds, Stage.best_seconds,
			Stage.progress01 * 100.f, Stage.checkpoints_passed, Stage.checkpoint_count);
		const rg_weather_view& Weather = View->weather;
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW meteo air %.1f C, compose %hs, HUD %d tendance %d eau %d"),
			Weather.air_temperature_c, reinterpret_cast<const char*>(Weather.tire_compound.items), Weather.hud_visible, Weather.hud_trend, Weather.hud_water_level);
		const rg_tyres_view& Tyres = View->tyres;
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW pneus pression %.2f %.2f %.2f %.2f bar, disques %.0f %.0f %.0f %.0f C, cellule %.1f"),
			Tyres.pressure_bar.x, Tyres.pressure_bar.y, Tyres.pressure_bar.z, Tyres.pressure_bar.w,
			Tyres.brake_disc_temperature_c.x, Tyres.brake_disc_temperature_c.y, Tyres.brake_disc_temperature_c.z, Tyres.brake_disc_temperature_c.w,
			Tyres.cells.items[0].x);
		for (int32 Wheel = 0; Wheel < 4; ++Wheel)
		{
			const rg_tire_emission_view& E = Tyres.emissions.items[Wheel];
			const rg_spray_wheel_view& Spray = View->spray_cars.items[0].wheels.items[Wheel];
			UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW roue %d gomme %.4f kg, vapeur %.4f, eau %.4f, poussiere %.4f, debris %.4f, gerbe etrave %.3f jet %.3f kg/s, grain %.4f kg"),
				Wheel, E.rubber_smoke_kg, E.steam_kg, E.water_spray_kg, E.soil_dust_kg, E.soil_debris_kg, Spray.bow_kg_per_s, Spray.jet_kg_per_s,
				View->effects.styles.items[Wheel].grain_kg);
		}
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW brume %d bouffee(s), voiture emettrice de la premiere %d"), View->spray_puff_count,
			View->spray_puff_count > 0 ? View->spray_puffs.items[0].car : -1);
	}

	FAutoConsoleCommandWithWorld CmdViewReadout(TEXT("rg.ViewReadout"), TEXT("Journalise les grandeurs brutes de la vue (rapport, chrono, meteo, pneus, emissions, gerbe)."),
		FConsoleCommandWithWorldDelegate::CreateStatic(&LogViewReadout));
}
