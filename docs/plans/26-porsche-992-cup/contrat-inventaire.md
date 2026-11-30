# Contrat — inventaire du mod

Lu par les prompts 05, 07, 08. Rempli par le prompt 01 (sections ci-dessous, sans changer leurs titres) ; les prompts suivants le lisent au lieu d'ouvrir les binaires.

Outil : `tools/assetto_corsa/ac_car_inventory.py <dossier_mod>` (lecture seule, sortie Markdown sur la sortie standard).

## Nœuds utiles

Source : `porsche_992_cup.kn5` (principal ; repère AC : x droite, y haut, +z = avant, empattement 2,46 m). Position = centre des sommets en monde (maillage). Dummies cités en colonne parent.

| Famille | Nœud (maillage) | parent (dummy) | position (m) | tris | matériau |
|---|---|---|---|---|---|
| Roues avant | tyre_dry_305_680_18_L / _R | TYRE_LF / TYRE_RF (sous WHEEL_LF / WHEEL_RF) | (±0,79 ; 0,33 ; 1,23) | 2880 | MI_Tyre_Flex_Dry_L / _R |
| Roues arrière | tyre_dry_315_680_18_L / _R | TYRE_LR / TYRE_RR (sous WHEEL_LR / WHEEL_RR) | (±0,77 ; 0,33 ; -1,23) | 2880 | MI_Tyre_Flex_Dry_L / _R |
| Jantes | porsche_992_gt3_cup_rim_lf / rf / lr / rr | RIM_LF… (sous WHEEL_*) | (±0,90 ; 0,33 ; ±1,23) | 8284 | EXT_RIM |
| Écrous | EXT_Wheelnut_{LF,RF,LR,RR}[_Screw] | RIM_* | idem jante | 674 / 166 | EXT_Wheelnut |
| Disques | Disc_LF / RF / LR / RR | dummy racine | (±0,79 ; 0,33 ; ±1,23) | 318 | EXT_Disc |
| Étriers | Caliper_LF / RF (704), Caliper_LR / RR (902) | SUSP_LF / RF / LR / RR | ±0,02 à ±0,03 du moyeu | 704 / 902 | EXT_Caliper |
| Volant | INT_Steer001, INT_Steer_Blackmetal, INT_Steer_Carbon001 | STEER_HR (sous COCKPIT_HR, origine 0,34 ; 0,73 ; 0,23) | (0,34 ; 0,73 ; 0,18–0,24) | 760 / 3136 / 5712 | INT_Steer / INT_Steer_Carbon |
| Essuie-glace | EXT_Wiper, EXT_Wiperpin | racine (dummies EXT_Wiper / EXT_Wiperpin) | (0,00 ; 0,96 ; 0,73) / (0,00 ; 0,78 ; 1,07) | 1772 / 152 | EXT_Mechanics_Plastic / EXT_Mechanics |
| Rétroviseurs | MIRROR_L / MIRROR_R | DOOR_L / DOOR_R (racine) | (±0,91 ; 0,88 ; 0,25) | 58 | MIRROR |
| Rétro intérieur | REARMIRROR | COCKPIT_HR | (-0,06 ; 1,08 ; 0,19) | 32 | MIRROR |
| Écran | INT_LCD (+ INT_LCD_<PAGE>, `__lr`) | DISPLAY_DATA (sous COCKPIT_HR) | (0,34 ; 0,78 ; 0,47) | 4 | INT_LCD |
| LED régime | RPM_LED_0 à RPM_LED_16, RPM_LED_BLANK / LIMITER / PIT | COCKPIT_HR | (0,27–0,42 ; 0,84 ; 0,48) | 10 (160 / 60) | INT_LED |
| LED témoins | INT_LED_ABS, _TC, _FLASH, _Blank, _WATER_ALARM | COCKPIT_HR | (0,34 ; 0,82 ; 0,47) | 20–60 | INT_LED |
| LED extérieures | LED_BANNER, LED_Window_L/R, LED_Rear_L/R | racine | (±0,66 ; 0,98 ; 0,38) etc. | 34–112 | AUX_LIGHT |
| Ceintures / filet | porsche_992_gt3_cup_belt_* / _net_* | racine | (0,33 ; 0,40–0,79 ; -0,26 à 0,29) | 644–2439 | BELT_Schroth_2 / INT_NET |
| Portes | DOOR_L1 / DOOR_R1 (INT), DOOR_L / DOOR_R (EXT) | COCKPIT_HR / racine | — | — | — |

Absents de l'arbre (notés) : aucun nœud `WIPER`, `SHIFT_UP` ni `SHIFT_DW` (cités par `car_wiper.ksanim` et `car_shift_*.ksanim`) ; l'essuie-glace et les palettes/levier de vitesse passent donc par les maillages ci-dessus, à confirmer en jeu. Présents : `WHEEL_LF/RF/LR/RR`, `SUSP_*`, `STEER_HR`, `DOOR_L/R`, `DOOR_L1/R1`.

## Nœuds animés

Décodage : noms de chaînes préfixées par leur longueur (format ksanim, images non décodées). Les `DRIVER:*` (rig pilote, ~60 nœuds) sont abrégés.

- `CAR_DOOR_L` / `CAR_DOOR_R` : DOOR_L (DOOR_R), DOOR_L1 (DOOR_R1), COCKPIT_HR.
- `DISP_ABS`, `DISP_ABS_OFF`, `DISP_BASIC`, `DISP_FUEL`, `DISP_FUELPAGE`, `DISP_PIT`, `DISP_TC` : COCKPIT_HR, DISPLAY_DATA_ABS / _FUEL / _FUELPAGE / _PIT / _TC (DISPLAY_DATA pour BASIC).
- `car_net` : CHASSIS_mesh, COCKPIT_HR, INT_NET.
- `car_wiper` : WIPER (nœud absent de l'arbre).
- `car_shift_up` / `car_shift_dw` : CHASSIS_mesh, COCKPIT_HR, STEER_HR, SHIFT_UP / SHIFT_DW (absents de l'arbre).
- `steer` : DRIVER:* uniquement (rig pilote, bras et mains) ; le volant lui-même n'est pas ciblé.
- `shift_up` / `shift_dw` : DRIVER:* (rig pilote, mains et bras, Driver_Body).

## LED et écran

`data/digital_instruments.ini` (`OBJECT_NAME`, `RPM_SWITCH`, `EMISSIVE`, `BLINK_SWITCH`) :

| section | nœud | régime d'allumage (RPM_SWITCH) | émission (EMISSIVE) | BLINK_SWITCH |
|---|---|---|---|---|
| LED_0 / LED_1 / LED_2 | LED_0… | 7000 / 7200 / 7400 | 0,35,0 / 0,55,0 / 0,55,0 | 8300 |
| LED_3 / LED_4 / LED_5 | LED_3… | 7600 / 7800 / 7900 | 30,30,0 (x3) | 8300 |
| LED_6 / LED_7 | LED_6, LED_7 | 8000 / 8100 | 120,0,0 | 8300 |
| TYRE_LOCK_SLIP_0..3 | TP_LF / TP_RF / TP_LR / TP_RR | — | 0,0,0 | — |

- Écran : nœud `INT_LCD` (matériau `INT_LCD`, sous `DISPLAY_DATA`). Variantes `INT_LCD_{DELTA,WET,PITLIMITER,FUELPAGE,ABS,TC,FUEL,HAZARD}` et `__lr`.
- Boîte UV de `INT_LCD` : min (0,0002 ; -1,0000), max (0,9999 ; 0,0000) ; variante `__lr` : V de 0 à 1.
- Éléments d'affichage par parent : DISPLAY_DATA 18, _ABS 19, _FUEL 1, _FUELPAGE 4, _PIT 3, _TC 20.

## Textures et skins

- 121 textures dans le kn5 principal, 124,4 Mo au total.
- Dix plus grandes (nom, taille, dimensions) : Tyre_Dry_Colour.dds 12 Mo 4096x1024 ; EXT_Skin_Colour.dds 8 Mo 2048x2048 ; INT_Decals_Emissive.dds 6 Mo 2048x1024 ; EXT_Disc_NM.dds 6 Mo 2048x1024 ; EXT_Lights_Colour.dds 4,5 Mo 1536x1536 ; EXT_Mechanics_NM.dds 4 Mo 2048x2048 ; Tyre_Dry_Blur_Colour.dds 4 Mo 2048x512 ; EXT_Lights_NM.dds 3 Mo 1024x1024 ; EXT_Wheelnut.dds 3 Mo 1024x1024 ; Tyre_Dry_Blur_NM.dds 3 Mo 2048x512.
- Skins : `MDK_222`, `MDK_267`, `MDK_271`, `MDK_base`, `default`, `default2`.

## Son

20 événements (`sfx/GUIDs.txt`) ; paramètres par `tools/fmod_bank_inspect` sur `sfx/bny_porsche_992_gt3_cup.bank` (avec `Master.bank` et `Master.strings.bank` de `src/RacingGame.Client/vehicles/2024_porsche_992_gt3_r/audio/`).

| événement (`event:/cars/bny_porsche_992_gt3_cup/…`) | GUID | paramètres |
|---|---|---|
| backfire_ext | 49597a9e-91cd-4561-b0fb-b68871a19c06 | throttle, Event Cone Angle |
| backfire_int | 9a06233e-c61d-4196-82cf-d786da4510b9 | throttle |
| bodywork | d01c352f-d3e7-48e4-9249-31e051b8e6ba | susp_travel_speed |
| door | 6c8f4322-7560-4ad7-b115-af1976ae8e6f | state |
| engine_ext | 5eb91b08-6594-48d9-acd8-7985307a2b3a | Event Cone Angle, throttle, Distance, rpms |
| engine_int | 743ebaa9-78b3-4d5d-8132-a2d2a1d1d018 | throttle, rpms |
| gear_ext | 63708de6-1aa4-48f8-8c75-78a08e70b9b2 | state |
| gear_grind | 79dd954a-cc55-4af1-abba-3ab4104cba12 | — |
| gear_int | e37ce2f1-7693-46c2-b140-129532f1226a | state, Distance |
| horn | 1c5f4390-6c5e-48e5-b6ae-3f1526f2b3c2 | — |
| limiter | a24047da-206c-4d81-9700-3b16ba1421ca | decay, Event Cone Angle |
| skid_ext | f47f0ad6-c768-438d-a79f-177821d48044 | — |
| skid_int | 8f1845d9-228d-4a20-8c30-fa8e8b9e1f23 | — |
| tractioncontrol_ext | 83fcea63-b77f-4f3f-ac92-e0cdf7a38a14 | decay |
| tractioncontrol_int | 11eea959-a590-4edc-923c-ed0e2bfbdc56 | decay |
| transmission_ext | 3be94b9c-b529-419f-98bb-8a1515200faa | Distance, drivetrain_speed, throttle |
| transmission | 4ff37dc4-734e-4d74-98f3-f1f9e0617aa8 | drivetrain_speed, throttle |
| turbo | 49387fdb-ca17-4ac0-ad32-57e47125283a | bov_decay, bov, boost |
| wheel | 6bfbcb67-0696-4bb6-bba3-42f10468490d | speed, suspension_damage, inflation, brake |
| wind | ce84cefc-b39e-46d6-9a24-e9869cd66ec5 | air_pressure, speed, Distance, Event Cone Angle |
