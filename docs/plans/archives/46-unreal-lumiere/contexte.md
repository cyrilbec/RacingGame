# Chantier « unreal-lumiere » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt.

## Fiche de cadrage (2026-12-04)

- **Symptôme** : le client Unreal n'affiche que la voiture et la piste avec les matériaux d'import et quatre acteurs de lumière non réglés. Le client Godot a un rendu complet (environ 120 fichiers).
- **Demande** : rendu Unreal au moins équivalent à Godot, puis poussé au niveau d'un jeu AAA avec les fonctions propres à Unreal.
- **Périmètre de ce plan** (choix de l'utilisateur) : socle et lumière. Le reste suit dans d'autres plans (voir « Suite »).
- **Réussi si** : cadences plancher tenues en 3440×1440 sur RTX 5060 Ti (Bas 180, Moyen 120, Haut 60 i/s ; Ultra sans plancher), planches valides dans les trois états, et essai en jeu sur Imola par temps sec et sous pluie.
- **Priorité** : qualité d'image d'abord, cadence plancher ensuite, durée du chantier en dernier.
- **Hors périmètre** : matériaux de route, carrosserie, pluie, sols, végétation, habitacle, HUD, adversaires ; extension de l'API C aux tampons de l'hôte.

## Faits établis (2026-12-04)

- Moteur : Unreal 5.8.4, `C:\Users\Cyril\Epic Games\UE_5.8`. Seuls les en-têtes sont installés (aucun `.cpp` sous `Engine/Source/Runtime/Renderer/Private`) : les noms de variables console ne se vérifient pas par recherche dans les sources. D'où `-ListCVars` et la règle `SetCVar`.
- Noms confirmés dans `Engine/Config/BaseScalability.ini` : `r.Lumen.DiffuseIndirect.Allow`, `r.Lumen.Reflections.Allow`, `r.Lumen.HardwareRayTracing.HitLighting.Allowed`, `r.Lumen.TranslucencyReflections.FrontLayer.Enable`, `r.VolumetricFog`, `r.MotionBlurQuality`, `r.Shadow.Virtual.*`. Lumen diffus est permis dès `sg.GlobalIlluminationQuality` 1, les reflets Lumen dès `sg.ReflectionQuality` 2, le brouillard volumétrique dès `sg.ShadowQuality` 2. Aucune ligne sur les nuages volumétriques dans ce fichier.
- Noms non confirmés, donnés de mémoire : ceux de `contrat-projet.md` (réglages du projet) et les propriétés des composants. Le prompt 03 les contrôle par la ligne `RG_RENDER etat`.
- Plugin DLSS absent du moteur (`Engine/Plugins/Runtime/Nvidia` ne contient que `Reflex` et `GeForceNOWWrapper`). Un message de forum NVIDIA dit que la page officielle propose un plugin DLSS 4.5 pour UE 5.8 (version 8.7.2) ; non confirmé par une page officielle.
- Le projet Unreal actuel (`src/clients/RacingGame.Client.Unreal`) n'a pas de `Content/`. L'ancien contenu importé est resté dans `src/RacingGame.Unreal/Content` du dépôt principal (dossier non suivi, ancien chemin d'avant le plan 45).
- L'hôte natif n'appelle jamais `GameHost.SetWeatherBase` : les champs de `FrameView.Weather.Look` qui dépendent de l'apparence sèche (soleil, ambiance, couleurs, fond) valent 0. Restent valides : `fog_density` (1,06 / visibilité), `off_road_wetness`, `adjustment_saturation`.
- `Weather.CloudCover01` est publié brut, `Weather.Rain01` lissé. Le lissage de 10 s de la couverture est fait par le client Godot (`CloudField`).
- `StageInfo.RoadFrameAt` rend déjà le centre dans le repère du moteur (cm pour Unreal) et un avant horizontal unitaire ; il n'était pas exporté en C.
- Planches Godot : `tools/godot/capture-track-render.ps1`, vues dans `tools/godot/capture_track_views.json`, sortie `captures/rendu-piste/<Tag>/`. Aucune planche de référence n'existe sur le disque.
- `check_plans.py` ne connaît que les `.cs` : les identifiants C++ des contrats donneront des avertissements une fois les prompts faits. Ils sont attendus.

## Options comparées

| Option | Contenu | Verdict |
|---|---|---|
| Parité stricte | Porter les effets Godot un à un avec le rendu classique d'Unreal (cascades, SSR, sondes) | Écartée : ne répond pas à la demande, et reproduit les limites de Godot (pas de reflets sur les surfaces en mélange alpha) |
| Lumen partout, un seul niveau | Lumen matériel, VSM, nuages volumétriques, sans préréglages | Écartée : 180 Hz hors d'atteinte, aucun repli pour une carte sans ray tracing |
| **Retenue** : rendu physique par préréglages | Lumen (logiciel en Moyen, matériel en Haut, « hit lighting » en Ultra), VSM, Nanite sur le décor, atmosphère et nuages volumétriques pilotés par la météo, exposition locale, DLSS, table de qualité calée par mesure | Sert la demande et garde les cadences plancher |

## Décisions (2026-12-04)

- **Contenu en texte seul** (choix de l'utilisateur) : éclairage dans un acteur C++ (`ARacingEnvironment`) plutôt que dans la carte, pour régler sans réimporter ; matériaux générés par Python, logique en `.ush`.
- **DLSS dans ce plan** (choix de l'utilisateur), placé en avant-dernier prompt et piloté par variables console facultatives : le plan avance sans le plugin jusqu'au prompt 15, et le jeu retombe sur TSR sur une machine sans plugin.
- **Éclairage en unités physiques** (soleil à 100 000 lux, exposition en EV100) : les émissifs des plans suivants (écrans, disques, feux) pourront être donnés en nits.
- **Soleil non atténué par la météo** : ce sont les nuages volumétriques qui l'occultent, au lieu du facteur `1 − 0,8 c` de Godot. La couverture garde le sens de Godot (part du ciel couverte) grâce au même champ égalisé.
- **Tonemapping** : celui d'Unreal, pas AgX. L'étalonnage de Godot (contraste, saturation, teintes) est repris par les réglages de couleur du post-traitement. Les images ne seront pas identiques ; le critère est la planche de comparaison.
- **Nanite sur le décor opaque seulement** : la voiture attend le plan carrosserie (les formes de dégâts demandent des maillages squelettiques).
- **Substrate activé dès ce plan** : les plans suivants en dépendent, et l'activer plus tard changerait toutes les planches de référence. Prompt dédié avec critères de coût et d'aspect, réversible.
- **Export `rg_host_road_frame`** ajouté sans changer `RG_API_VERSION` : la version 3 reste réservée à l'export des tampons de l'hôte.
- **Génération d'images coupée par défaut** : la latence ajoutée se juge en jeu, au volant.
- **Bruit de détail des nuages** lu dans une texture de volume du moteur au lieu du bruit procédural de Godot, trop cher par échantillon.

## Pré-mortem

| Cause d'un résultat décevant | Parade dans le plan |
|---|---|
| Nom de variable console ou de propriété faux en 5.8 | `SetCVar` journalise l'absence, la planche échoue ; `-ListCVars` ; en-têtes du moteur cités comme fichiers de départ |
| Illumination tachée : cartes Lumen insuffisantes sur les grands maillages du décor | 32 cartes par maillage à l'import ; planche de diagnostic au prompt 07 |
| Cadence plancher manquée en Haut | Prompt 14, échelle fixe, arrêt explicite sans toucher aux seuils |
| Matériau généré qui ne compile pas | Journal `LogMaterial: Error` interdit dans une planche |
| Exposition qui pompe en habitacle ou sous un pont | Exposition locale ; essai en jeu ; vue `pont` de Sebring si l'import passe |
| Champ de nuages mal porté | Test de répartition écrit avant le code |
| Plugin DLSS indisponible ou instable en 5.8 | Repli TSR ; prompt 15 bloqué proprement |
| Image trop éloignée de Godot | Planche de comparaison au prompt 16, essai en jeu |

## Suite (plans à écrire)

1. API C version 3 (tampons de gomme et d'eau, traces, `VehicleVisualInfo`) et matériaux de route avec piste mouillée.
2. Carrosserie, vitres, jantes, disques (Substrate), saleté et film d'eau.
3. Pluie, gerbes, pare-brise (Niagara).
4. Sols, herbe, végétation (Nanite, PCG).
5. Habitacle : rétroviseurs, écrans de bord, harnais, balais.
6. HUD, adversaires, dégâts (morph targets).
7. Rejeux en qualité hors ligne (Movie Render Queue, Path Tracer).

## Questions ouvertes

- Écrans de bord : dessinés par l'hôte dans une texture publiée, ou réécrits en UMG ? À trancher au plan habitacle.
- Génération d'images par défaut en Haut : à décider après l'essai en jeu du prompt 15.
- Sebring : l'import Unreal n'a jamais été tenté ; le prompt 02 le dira.
