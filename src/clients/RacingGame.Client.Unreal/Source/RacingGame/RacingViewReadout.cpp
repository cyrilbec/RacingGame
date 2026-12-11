#include "RacingGameStrict.h"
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
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW rapport %d, speciale %d (drapeaux %d, ecart %d, meilleur %d) %.2f s, ecart %.2f, meilleur %.2f, avancement %.0f %%, controles %d/%d"),
			View->dynamics.gear, Stage.state, Stage.flags, Stage.has_delta, Stage.has_best, Stage.elapsed_seconds, Stage.delta_seconds, Stage.best_seconds,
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
			// Publiés par l'hôte, plus lus pour émettre (les particules viennent de rg_host_particle_spawns) : relus ici pour le contrôle « champs consommés ».
			const rg_emission_spawn_view& Spawns = View->effects.spawns.items[Wheel];
			UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW roue %d apparitions fumee %d vapeur %d poussiere %d debris %d, ejection %.2f %.2f %.2f m/s"),
				Wheel, Spawns.smoke, Spawns.steam, Spawns.dust, Spawns.debris, E.ejection_velocity.x, E.ejection_velocity.y, E.ejection_velocity.z);
		}
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW brume %d bouffee(s), voiture emettrice de la premiere %d"), View->spray_puff_count,
			View->spray_puff_count > 0 ? View->spray_puffs.items[0].car : -1);
		// Autres grandeurs brutes de la vue (aucune règle : valeurs publiées par l'hôte, lues telles quelles) : le contrôle « champs consommés (Unreal) » les exige lues.
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW dynamique regime %.0f tr/min, postcombustion %d, feu stop %d, vitesse caisse %.2f %.2f %.2f m/s, force specifique %.2f %.2f %.2f m/s2 (valide %d), braquage roue 0 %.3f rad"),
			View->dynamics.engine_rpm, View->dynamics.backfire_active, View->dynamics.brake_light_on,
			View->dynamics.motion.velocity.x, View->dynamics.motion.velocity.y, View->dynamics.motion.velocity.z,
			View->dynamics.motion.specific_force.x, View->dynamics.motion.specific_force.y, View->dynamics.motion.specific_force.z, View->dynamics.motion.is_valid, View->wheels.items[0].steer_radians);
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW ancre capot %.1f %.1f %.1f (valide %d)"),
			View->body_anchors.hood.x, View->body_anchors.hood.y, View->body_anchors.hood.z, View->body_anchors.valid);
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW camera libre vol %d, distance %.2f m, elevation %.1f deg, pivot %.2f %.2f %.2f ; retroviseur 0 personnalise %d, mouvement de vue %.0f %%"),
			View->camera.free_flying, View->camera.free_distance_meters, View->camera.free_elevation_degrees,
			View->camera.free_pivot.x, View->camera.free_pivot.y, View->camera.free_pivot.z, View->view.mirrors.items[0].custom, View->view.view_motion_percent);
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW ciel pluie %.2f mm/h, couverture %.2f, facteur soleil %.2f, ambiance %.2f (poids couleur %.2f), fond %.2f, nuages %.2f, reglage %d, traits de pluie %.2f m, panneau de telemetrie %d"),
			View->weather.rain_rate_mm_per_hour, View->weather.cloud_cover01, View->weather.look.sun_factor, View->weather.look.ambient_energy_factor,
			View->weather.look.ambient_color_weight, View->weather.look.background_factor, View->weather.look.cloud_weight,
			View->weather.look.adjustment_enabled, View->weather_fx.rain_streak_meters, View->telemetry_panel_visible);
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW divers avancement du rejeu %.2f, direction %.3f, lots FFB hors budget %d, film d'eau gains pluie %.3f ecoulement %.3f fusion %.3f, billes %d debris %d pavés %d"),
			View->replay.stage_progress, View->inputs.steering01, View->ffb.over_budget_batches, View->surface.water_film.rain_gain,
			View->surface.water_film.flow_gain, View->surface.water_film.merge_gain, View->scatter.marble_count, View->scatter.debris_count, View->scatter.chunk_count);
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW ecran %d pages, case 0 '%hs' %.2f (%d) ; emissions roue 0 surface %d ; apparitions herbe %d feuilles %d mottes %d, brume %d, proue %d jet %d, flux voiture 0 %.1f %.1f %.1f ; style taille %.3f herbe %.4f kg"),
			View->dash_screen.page_count, reinterpret_cast<const char*>(View->dash_screen.slots.items[0].text.items), View->dash_screen.slots.items[0].value,
			View->dash_screen.slots.items[0].present, View->tyres.emissions.items[0].surface, View->effects.spawns.items[0].grass,
			View->effects.spawns.items[0].sheets, View->effects.spawns.items[0].clods, View->effects.spray_puff_spawn,
			View->effects.spray_bow_spawns.items[0], View->effects.spray_jet_spawns.items[0],
			View->spray_cars.items[0].velocity.x, View->spray_cars.items[0].velocity.y, View->spray_cars.items[0].velocity.z, View->effects.styles.items[0].size_meters, View->effects.styles.items[0].grass_grain_kg);
		UE_LOG(LogRacingHost, Log, TEXT("RG_VIEW ciel jour local %d, %d min, temps %hs ; photo nettete %.2f a %.2f m"),
			View->sky.local_day_number, static_cast<int32>(View->sky.local_minutes), View->sky.time_advancing ? "avance" : "fige",
			View->photo.near_sharp_meters, View->photo.far_sharp_meters);
	}

	FAutoConsoleCommandWithWorld CmdViewReadout(TEXT("rg.ViewReadout"), TEXT("Journalise les grandeurs brutes de la vue (rapport, chrono, meteo, pneus, emissions, gerbe)."),
		FConsoleCommandWithWorldDelegate::CreateStatic(&LogViewReadout));
}
