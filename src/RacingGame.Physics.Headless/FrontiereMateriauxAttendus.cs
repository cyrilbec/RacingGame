// Valeurs attendues du plan 74 : relevées par un script jetable qui applique aux noms du GLB de chaque circuit les expressions et
// les bornes du client Godot d'avant le plan (Track/SurfaceFamilies.cs, StageMaterials.*.cs, Assembly/WorldEnvironmentBuilder.cs,
// VegetationField.Look.cs). Figées au prompt 02 du plan 74 ; ne pas les modifier ensuite.
namespace RacingGame.Physics.Headless;

internal static class FrontiereMateriauxAttendus
{
    /// <summary>Rôles : circuit, rôle, liste ordonnée de noms ; l'eau est « matériau|genre ».</summary>
    public static readonly Dictionary<string, Dictionary<string, string[]>> Roles = new()
    {
        ["sebring"] = new()
        {
            ["opaque"] = [],
            ["road"] = [],
            ["fullDetail"] = [],
            ["soilLook"] = [],
            ["matte"] = [],
            ["water"] = [],
            ["walls"] = [],
            ["posters"] = [],
            ["streaks"] = ["SEBRING_CONCBARRIERS_ADVERTS_1", "CONCBARRENDS", "SEBRING_CONCBARRIERS_1", "SEBRING_PITBUILDING_MAIN_2"],
            ["underpassCasters"] = [],
            ["hiddenNodes"] = [],
            ["flagNodes"] = ["Us_flags_waving sebring _1.017", "sebring_flags_waving  _1", "sebring_flags_waving  _1.001", "sebring_flags_waving  _1.002", "sebring_flags_waving  _1.003", "Us_flags_waving sebring _1.019", "sebring_flags_waving  _1.004", "sebring_flags_waving  _1.005", "sebring_flags_waving  _1.006", "sebring_flags_waving  _1.007", "Us_flags_waving sebring _1.020", "Us_flags_waving sebring _1.022", "Us_flags_waving sebring _1.004", "Us_flags_waving sebring _1.005", "Us_flags_waving sebring _1", "Us_flags_waving sebring _1.001", "Us_flags_waving sebring _1.002", "Us_flags_waving sebring _1.003", "Us_flags_waving sebring _1.010", "Us_flags_waving sebring _1.011", "Us_flags_waving sebring _1.012", "Us_flags_waving sebring _1.013", "Us_flags_waving sebring _1.014", "Us_flags_waving sebring _1.015", "Us_flags_waving sebring _1.016", "Us_flags_waving sebring _1.006", "Us_flags_waving sebring _1.018", "Us_flags_waving sebring _1.007", "Us_flags_waving sebring _1.008", "Us_flags_waving sebring _1.021", "Us_flags_waving sebring _1.009"],
        },
        ["road_atlanta"] = new()
        {
            ["opaque"] = [],
            ["road"] = ["RATL_CONC_PITS"],
            ["fullDetail"] = ["RATL_FENCE2", "RATL_FENCE"],
            ["soilLook"] = ["RATL_DIRT"],
            ["matte"] = ["outside_satmap", "RATL_GRASS_DAMAGE2", "RATL_GRASS_DAMAGE"],
            ["water"] = [],
            ["walls"] = ["WALLS", "WALLS3", "WALLS2", "walls4"],
            ["posters"] = ["RATL_winning_cars_1", "RATL_winning_cars_2", "RATL_SIGNAGE2", "RATL_SIGNAGE_3", "RATL_Signage_4", "RATL_SIGNAGE1", "grass_ad_boards", "WALLS_SPONSORS"],
            ["streaks"] = [],
            ["underpassCasters"] = ["RATL_bridge_conc", "RATL_bridges"],
            ["hiddenNodes"] = ["TREESHADOWS", "TREESHADOWS.002", "TREESHADOWS.001"],
            ["flagNodes"] = ["ballon_string_flags", "ballon_string_flags.002", "ballon_string_flags.003"],
        },
        ["daytona"] = new()
        {
            ["opaque"] = ["rgbaffffffff", "pitlits", "musco_mirror", "veh_na_firetruck_01_diff", "veh_tvbroadcast_002_fict_diff", "rgba969da6ff", "veh_trailer_001_diff", "veh_semi_fict_001_tintable_diff", "veh_safety_001_diff", "veh_rv_awning_a_mirrored_001_diff", "veh_rv_a_001_diff", "veh_news_a_lod00_001_diff", "veh_na_camper_d_001_diff", "veh_na_camper_c_001_diff", "veh_na_camper_a_002_diff", "veh_na_camper_a_001_diff", "veh_na_ambulance_a_001_diff", "veh_maz_mazdaspeed3_09_fict_metalness_001_diff", "veh_lr_rangerover_08_fict_metalness_001_diff", "veh_che_express2500cargo_05_fict_metalness_001_diff", "veh_cameracrane_002_diff", "veh_bmw_135icoupe_09_fict_metalness_001_diff", "veh_rv_awning_a_mirrored_001_details_diff", "veh_rv_a_packgloss_001_diff", "veh_rv_rearpanel_001_diff", "veh_news_a_decal_diff", "veh_na_camper_d_packgloss_001_diff", "veh_na_camper_c_packedgloss_001_diff", "veh_na_camper_a_packgloss_001_diff", "veh_generic_wheel_metalness_003_diff", "veh_generic_wheel_metalness_002_diff", "veh_generic_wheel_004_diff", "veh_eu_minivan_fict_001_diff", "veh_generic_wheel_metalness_001_diff", "veh_na_camper_b_tires_001_diff", "HEALTHLOGOGROUND", "MONSTERLOGOGROUND", "GEKOLOGOGROUND", "UNOHLOGOGROUND"],
            ["road"] = ["road_dayt_rumbconcrete_001_diff", "road_dayt_concrete_001_diff"],
            ["fullDetail"] = [],
            ["soilLook"] = ["terr_dayt_redtile_001_diff", "shldr_dayt_drymud_002_diff", "terr_dayt_lakerubble_001_diff"],
            ["matte"] = ["satbg"],
            ["water"] = [],
            ["walls"] = ["terr_dayt_lakewall_001_diff", "barr_dayt_impact_cement_002_diff", "barr_dayt_impact_001_diff", "barr_dayt_cement_001_diff", "barr_dayt_concreteblock_001_diff", "bldg_dayt_infield_wall_redwhite_001_diff", "barr_jersey_default_001_diff4"],
            ["posters"] = ["barr_dayt_rolexbanner_001_diff", "sing_dayt_rolex_001_diff", "BILLBOARD_SHEETS", "sign_dayt_timerlap_001_clubbed_diff", "sign_dayt_tram_001_diff", "sign_dayt_timerlap_002_diff", "sign_dayt_ledclocknumbers_002_diff", "sign_dayt_timerlap_001_paintedmetal_white_diff", "sign_dayt_sunoco_002_signage_diff", "sign_dayt_sunoco_002_diff", "sign_dayt_sprintfanzone_001_clubbed_diff", "sign_dayt_foxsports_001_diff", "sign_dayt_advertising_001_diff", "HEALTHLOGOGROUND", "MONSTERLOGOGROUND", "GEKOLOGOGROUND", "UNOHLOGOGROUND", "daytonalogosbarrier"],
            ["streaks"] = [],
            ["underpassCasters"] = [],
            ["hiddenNodes"] = ["BBgrass-01", "BBgrass-02", "BBgrass-03", "BBgrass-04", "BBgrass-05", "BBgrass-06", "BBgrass-07", "BBgrass-08", "BBgrass-09", "BBgrass-10", "BBgrass-11", "BBgrass-12", "BBgrass-13", "BBgrass-14", "BBgrass-15", "BBgrass-16", "BBgrass-17", "BBgrass-18", "BBgrass-19", "BBgrass-20", "BBgrass-21", "BBgrass-22", "BBgrass-23", "BBgrass-24", "BBgrass-25", "BBgrass-26", "BBgrass-27", "BBgrass-28", "BBgrass-29", "BBgrass-30", "BBgrass-31", "BBgrass-32", "BBgrass-33", "BBgrass-34", "BBgrass-35", "SKIDS-00", "SKIDS-01", "SKIDS-02", "SKIDS-03", "SKIDS-04", "SKIDS-05", "SKIDS-06", "SKIDS-07", "SKIDS-08", "SKIDS-09", "SKIDS-10", "SKIDS-11", "SKIDS-12", "SKIDS-13", "SKIDS-14", "SKIDS-15", "SKIDS-16", "SKIDS-17", "SKIDS-18", "SKIDS-19", "SKIDS-20", "SKIDS-21", "SKIDS-22", "SKIDS-23", "SKIDS-24", "SKIDS-25", "SKIDS-26", "SKIDS-27", "SKIDS-28", "SKIDS-29", "SKIDS-30", "SKIDS-31", "SKIDS-32", "SKIDS-33", "SKIDS-34", "SKIDS-35", "SKIDS-36", "SKIDS-37", "SKIDS-38", "SKIDS-39", "SKIDS-40", "SKIDS-41", "SKIDS-42", "SKIDS-43", "SKIDS-44", "SKIDS-45", "SKIDS-46", "SKIDS-47", "SKIDS-48", "SKIDS-49", "SKIDS-50", "SKIDS-51", "SKIDS-52", "SKIDS-53", "SKIDS-54", "SKIDS-55", "SKIDS-56", "SKIDS-57", "SKIDS-58", "SKIDS-59", "SKIDS-60", "SKIDS-61", "SKIDS-62", "SKIDS-63", "SKIDS-64", "SKIDS-65", "SKIDS-66", "SKIDS-67", "SKIDS-68", "SKIDS-69", "SKIDS-70", "SKIDS-71", "SKIDS-72", "SKIDS-73", "SKIDS-74", "SKIDS-75", "SKIDS-76", "SKIDS-77", "SKIDS-78", "SKIDS-79", "SKIDS-80", "SKIDS-81", "SKIDS-82", "SKIDS-83", "SKIDS-84", "SKIDS-85", "SKIDS-86", "SKIDS-87", "SKIDS-88", "SKIDS-89", "SKIDS-90", "SKIDS-91", "SKIDS-92", "SKIDS-93", "SKIDS-94", "SKIDS-95", "SKIDS-96", "SKIDS-97", "SKIDS-98", "SKIDS-99", "SKIDS-100", "SKIDS-101", "SKIDS-102", "SKIDS-103", "SKIDS-104", "SKIDS-105", "SKIDS-106", "SKIDS-107", "SKIDS-108", "SKIDS-109", "SKIDS-110", "SKIDS-111", "SKIDS-112", "SKIDS-113", "SKIDS-114", "SKIDS-115", "SKIDS-116", "SKIDS-117", "SKIDS-118", "SKIDS-119", "SKIDS-120", "SKIDS-121", "SKIDS-122", "SKIDS-123", "SKIDS-124", "SKIDS-125", "SKIDS-126", "SKIDS-127", "SKIDS-128", "SKIDS-129", "SKIDS-130", "SKIDS-131", "SKIDS-132", "SKIDS-133", "SKIDS-134", "SKIDS-135", "SKIDS-136", "SKIDS-137", "SKIDS-138", "SKIDS-139", "SKIDS-140", "SKIDS-141", "SKIDS-142", "SKIDS-143", "SKIDS-144", "SKIDS-145", "SKIDS-146", "SKIDS-147", "SKIDS-148", "SKIDS-149", "SKIDS-150", "SKIDS-151", "SKIDS-152", "SKIDS-153", "SKIDS-154", "SKIDS-155", "SKIDS-156", "SKIDS-157", "SKIDS-158", "SKIDS-159", "SKIDS-160", "SKIDS-161", "SKIDS-162", "SKIDS-163", "SKIDS-164", "SKIDS-165", "SKIDS-166", "SKIDS-167", "SKIDS-168", "SKIDS-169", "SKIDS-170", "SKIDS-171", "SKIDS-172", "SKIDS-173", "SKIDS-174", "SKIDS-175", "SKIDS-176", "SKIDS-177", "SKIDS-178", "SKIDS-179", "SKIDS-180", "SKIDS-181", "SKIDS-182", "SKIDS-183", "SKIDS-184", "SKIDS-185", "SKIDS-186", "SKIDS-187", "SKIDS-188", "SKIDS-189", "SKIDS-190", "SKIDS-191", "SKIDS-192", "SKIDS-193", "SKIDS-194", "SKIDS-195", "SKIDS-196", "SKIDS-197", "SKIDS-198", "SKIDS-199", "SKIDS-200", "SKIDS-201", "SKIDS-202", "SKIDS-203", "SKIDS-204", "SKIDS-205", "SKIDS-206", "SKIDS-207", "SKIDS-208", "SKIDS-209", "SKIDS-210", "SKIDS-211", "SKIDS-212", "SKIDS-213", "SKIDS-112+", "SKIDS-126+", "SKIDS-127+"],
            ["flagNodes"] = ["Us_flags_waving_001", "Us_flags_waving", "Us_flags_waving_002", "Us_flags_waving_003", "Us_flags_waving_004", "Us_flags_waving_005"],
        },
        ["long_beach"] = new()
        {
            ["opaque"] = ["MaiTaiFront", "AmericanFront", "MotegiFront", "PatronFront", "TamiyaFront", "AAAFront", "Forza_Big", "FirestoneFront", "GEHLFront", "KingTacoFront", "ToyotaFront", "front_Tecate", "KingTaco", "front_Firestone", "front_Toyota", "Firestone", "Forza_sIGN", "tamiya", "Kingface", "motorracing", "GEHL_front", "SIGN_LB_Barriers_BToyota_front_Toyota", "tecate", "toyota", "FirestoneFront.003", "TecateFront.008", "SIGN_LB_Barriers_base_KingTaco_sign_lb_barriers_king_taco_diff"],
            ["road"] = [],
            ["fullDetail"] = ["HedgeTopper", "ROAD_Longbeach__flower"],
            ["soilLook"] = [],
            ["matte"] = [],
            ["water"] = ["ROAD_Longbeach__Fountain_water|fountain", "water_ocean|sea"],
            ["walls"] = ["clean", "BARR_variaton5", "BARR_variaton3", "BARR_variaton4", "BARR_variaton1", "BARR_variaton2"],
            ["posters"] = ["BARR_PlasticLong_001", "BARR_Plastic_001", "BARR_LB_Black_004", "BARR_LB_Black_001", "BARR_LB_Black_001.002"],
            ["streaks"] = ["clean", "BARR_variaton5", "BARR_variaton3", "BARR_variaton4", "BARR_variaton1", "BARR_variaton2", "Concrete_wall"],
            ["underpassCasters"] = ["BridgeA3_Top_Floor", "SecB_BridgeB1_decord", "Bottom_Floor", "BridgeB1_Top", "BldgU3a_wall03", "wall2_bldg_lb_seca_bldgbridgea1_02_diff", "wall1_bldg_lb_seca_bldgbridgea1_01_diff", "wall3_bldg_lb_seca_bldgbridgea1_03_diff", "wall4_bldg_lb_seca_bldgbridgea1_04_diff", "floor", "concrete5", "BridgeA2_Top_Floor", "Bottom_Floor_bldg_bridgea3_bottom_floor_diff", "bridge_new_deck_A", "bridge_new_deck_B"],
            ["hiddenNodes"] = [],
            ["flagNodes"] = ["flag-red.007", "flag-red.008", "flag-red.010", "flag-red.012", "flag-red.003", "flag-red.004", "flag-red.005", "flag-red.009", "flag-red.002", "flag-red", "flag-red.011", "flag-red.001", "flag-red.006", "flag-blue.011", "flag-blue.012", "flag-blue.003", "flag-blue.010", "flag-blue.002", "flag-blue", "flag-blue.008", "flag-blue.001", "flag-blue.005", "flag-blue.007", "flag-blue.009", "flag-blue.004", "flag-blue.006", "flag-white.003", "flag-white.002", "flag-white.007", "flag-white.006", "flag-white.008", "flag-white.010", "flag-white.005", "flag-white", "flag-white.009", "flag-white.004", "flag-white.001", "flag-white.011", "flag-green.009", "flag-green.006", "flag-green.001", "flag-green.008", "flag-green.005", "flag-green.011", "flag-green", "flag-green.010", "flag-green.007", "flag-green.004", "flag-green.003", "flag-green.002", "flag-black.005", "flag-black", "flag-black.004", "flag-black.008", "flag-black.011", "flag-black.009", "flag-black.001", "flag-black.006", "flag-black.003", "flag-black.010", "flag-black.002", "flag-black.007", "flag-yellow.006", "flag-yellow.008", "flag-yellow", "flag-yellow.009", "flag-yellow.001", "flag-yellow.005", "flag-yellow.003", "flag-yellow.002", "flag-yellow.004", "flag-yellow.007", "flag-yellow.010", "Flag-2", "Flag-1.003", "Flag-1.005", "Flag-1.011", "Flag-2.001", "Flag-1.001", "Flag-1.013", "Flag-1.015", "Flag-1.023", "Flag-1.017", "Flag-1.019", "Flag-1.007", "Flag-1.009", "Flag-1", "Flag-1.002", "Flag-1.004", "Flag-1.008", "Flag-1.010", "Flag-1.006", "Flag-1.012", "Flag-1.014", "Flag-1.018", "Flag-1.020", "Flag-1.021", "Flag-1.022", "Flag-1.016"],
        },
    };

    /// <summary>Valeurs : circuit, champ, forme canonique (voir FrontiereMateriauxScenarios.Canon).</summary>
    public static readonly Dictionary<string, Dictionary<string, string>> Values = new()
    {
        ["sebring"] = new()
        {
            ["grass"] = "2|0.3|0|0",
            ["soilOverrides"] = "",
            ["walls"] = "null",
            ["streakStrength"] = "0.3",
            ["familiesMinQuality"] = "Haut",
            ["roadLook"] = "ac_ml_0{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_1{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_2{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_3{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_9{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_12{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_13{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_14{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_15{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_16{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_17{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_18{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_20{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_21{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_23{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395} ac_ml_27{color=3.141,2.5549,0.2579,0.7595,4.9365,0.2579,0.7595,2.5549,2.6395}",
            ["multilayer"] = "",
            ["slabs"] = "0.08|ac_ml_11=6,3;ac_ml_19=6,3;ac_ml_28=4,8;ac_ml_7=4,8",
            ["fountainJets"] = "",
            ["lights"] = "",
            ["vegetationAlphaFloor"] = "null",
        },
        ["road_atlanta"] = new()
        {
            ["grass"] = "2|0.25|0.13|0.7",
            ["soilOverrides"] = "RATL_MAINGRAVEL:0.9,0.06,0.025,0.6121;RATL_DIRT:0.5,0.04,0.015,0.7931",
            ["walls"] = "0.46|3|1.1|1",
            ["streakStrength"] = "null",
            ["familiesMinQuality"] = "Haut",
            ["roadLook"] = "RATL_CONC_PITS{color=0.5789;roughness=0.88} Material #19174{roughness=0.9} ac_ml_2{color=0.5168,0.3048,0.0308,0.0906,0.7311,0.0308,0.0906,0.3048,0.457} ac_ml_3{color=0.5168,0.3048,0.0308,0.0906,0.7311,0.0308,0.0906,0.3048,0.457} ac_ml_4{color=0.5168,0.3048,0.0308,0.0906,0.7311,0.0308,0.0906,0.3048,0.457}",
            ["multilayer"] = "ac_ml_2{detailStrength=1.3;roughness=0.86} ac_ml_3{detailStrength=1.3;roughness=0.86} ac_ml_4{detailStrength=1.3;roughness=0.86}",
            ["slabs"] = "null",
            ["fountainJets"] = "",
            ["lights"] = "",
            ["vegetationAlphaFloor"] = "0.25",
        },
        ["daytona"] = new()
        {
            ["grass"] = "2|0.3|0|0",
            ["soilOverrides"] = "shldr_dayt_drymud_002_diff:0.9,0.04,0.015,0.7931;terr_dayt_redtile_001_diff:0.4,0.02,0,1;terr_dayt_lakerubble_001_diff:0.35,0.06,0.03,0.7931",
            ["walls"] = "0.46|3|1.05|1",
            ["streakStrength"] = "null",
            ["familiesMinQuality"] = "Haut",
            ["roadLook"] = "road_dayt_concrete_001_diff{color=0.5789;roughness=0.88} road_dayt_rumbconcrete_001_diff{color=0.4854;roughness=0.9} ac_ml_3{color=0.3414,0.3251,0.0328,0.0966,0.5699,0.0328,0.0966,0.3251,0.2776}",
            ["multilayer"] = "ac_ml_0{detailStrength=1.2;roughness=0.9} ac_ml_1{detailStrength=1.2;roughness=0.9} ac_ml_4{detailStrength=1.2;roughness=0.9} ac_ml_2{detailStrength=1.4;roughness=0.88} ac_ml_3{detailStrength=1.4;roughness=0.88}",
            ["slabs"] = "null",
            ["fountainJets"] = "",
            ["lights"] = "",
            ["vegetationAlphaFloor"] = "0.25",
        },
        ["long_beach"] = new()
        {
            ["grass"] = "2|0.3|0|0",
            ["soilOverrides"] = "",
            ["walls"] = "0.46|3|1.05|1",
            ["streakStrength"] = "0.22",
            ["familiesMinQuality"] = "Haut",
            ["roadLook"] = "",
            ["multilayer"] = "ac_ml_1{detailStrength=1.6;layerTile=3,3,3,3} ac_ml_5{replaceBase=1} ac_ml_8{detailStrength=1.6;layerTile=5,5,5,5} ac_ml_9{detailStrength=1} ac_ml_11{detailStrength=1} ac_ml_12{detailStrength=1} ac_ml_13{detailStrength=1.6;layerTile=7,7,7,7} ac_ml_14{detailStrength=1.6;layerTile=7,7,7,7} ac_ml_16{detailStrength=1} ac_ml_39{detailStrength=1.6;layerTile=3,3,3,3} ac_ml_40{detailStrength=1.6;layerTile=5,5,5,5} ac_ml_41{detailStrength=1.3}",
            ["slabs"] = "null",
            ["fountainJets"] = "-497.33,-85.36,2.08,4.5,0,0,0;-497.33,-88.86,1.55,2,0,2.2,0;-499.8,-87.83,1.55,2,1.56,1.56,0;-500.83,-85.36,1.55,2,2.2,0,0;-499.8,-82.89,1.55,2,1.56,-1.56,0;-497.33,-81.86,1.55,2,0,-2.2,0;-494.86,-82.89,1.55,2,-1.56,-1.56,0;-493.83,-85.36,1.55,2,-2.2,0,0;-494.86,-87.83,1.55,2,-1.56,1.56,0",
            ["lights"] = "-91.39,-141.78,5.16,1,0.86,0.66,10.5,1.6;-91.22,-155.19,5.16,1,0.86,0.66,10.5,1.6;-387.53,24.13,4.48,1,0.86,0.66,9.1,1.6;-380.99,34.19,4.95,1,0.86,0.66,9.6,1.6;-93.97,223.05,5.02,1,0.86,0.66,11.1,1.6;-93.97,235.05,4.72,1,0.86,0.66,10.8,1.6;-88.04,223.01,5.02,1,0.86,0.66,11.2,1.6;-87.9,235.01,4.72,1,0.86,0.66,10.9,1.6;83.94,221.47,1.97,1,0.86,0.66,8.3,1.6;84.1,233.47,1.97,1,0.86,0.66,8.3,1.6;103.93,221.19,4.95,1,0.86,0.66,11.2,1.6;104.11,233.19,4.95,1,0.86,0.66,11.2,1.6;114.92,221.02,4.52,1,0.86,0.66,10.7,1.6;115.12,233.02,4.52,1,0.86,0.66,10.7,1.6;125.91,220.83,4.52,1,0.86,0.66,10.7,1.6;126.12,232.83,4.52,1,0.86,0.66,10.7,1.6;136.9,220.63,4.95,1,0.86,0.66,11.1,1.6;137.12,232.62,4.95,1,0.86,0.66,11.1,1.6;156.91,220.27,1.97,1,0.86,0.66,8.2,1.6;157.12,232.26,1.97,1,0.86,0.66,8.2,1.6",
            ["vegetationAlphaFloor"] = "0.25",
        },
    };
}
