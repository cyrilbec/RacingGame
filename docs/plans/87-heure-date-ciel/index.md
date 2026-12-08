# Chantier « heure, date et ciel » — index

Orchestrateur : Haiku, thinking low

Objectif : choisir la date et l'heure locale du circuit dans le launcher ; l'hôte calcule le soleil et l'éclairage, et Godot comme Unreal les appliquent, de jour, à l'aube et au crépuscule. « Actuel » (défaut) garde le rendu d'aujourd'hui. Étape 1 de 4 (nuit, temps qui avance et saisons suivront).

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 87-heure-date-ciel

## Règles communes

- « Actuel » (mode 0) ne change rien : chaque chemin client neuf est gardé par `Sky.Mode == 0`.
- Ne pas toucher au brouillard volumétrique, à la LUT, au post-traitement hors exposition ni aux réglages graphiques : ils relèvent du plan 85. Code neuf dans des fichiers neufs, accroches courtes.
- Validation : exception au règlement de `AGENTS.md` ; ce plan : `RG_ONLY` du prompt à chaque prompt, puis suite complète et Godot au prompt 12. La frontière client peut échouer entre les prompts 06 et 08, sans exception déclarée.

## Contrats figés

- [contrat-site.md](contrat-site.md) : `site.json` (coordonnées, fuseau, nord), outils de recalage OSM et de contrôle.
- [contrat-ephemeride.md](contrat-ephemeride.md) : horloge du site, soleil, lune, cas de référence.
- [contrat-eclairage-ciel.md](contrat-eclairage-ciel.md) : modèle d'éclairage relatif à 48°, exposition perceptive, application par moteur.
- [contrat-vue-ciel.md](contrat-vue-ciel.md) : bloc `SkyView`, `SkyPublisher`, scénarios.
- [contrat-options-heure.md](contrat-options-heure.md) : genres `Date` et `Time`, options `time.*`, launcher.
- [contrat-sondes.md](contrat-sondes.md) : sondes des lumières de nuit et de la végétation saisonnière (préalables des plans 88 et 90).

## Acquis

- Prompt 11 : skill `import-circuit` et `content/stages/README.md` à jour pour `site.json` (`site_orientation.py --write`, `check_site.py` en porte V1 C15). Un circuit sans `site.json` reste en rendu « Actuel ». Commit a87ef61f.
- Prompt 09 : non exécuté. La sonde exige des mesures dans Godot et Unreal (banc, machine au repos, un moteur à la fois), interdites à cette étape. À faire quand l'utilisateur pourra tester ; le prompt 12 (finalisation) en dépend.
- Prompt 08 : `RacingSky` (Unreal) : soleil orienté depuis `SkyView`, `SunDisc`, `SkyIlluminanceRel` sur le brouillard, teinte directionnelle, exposition auto 15 + offset (12,75 si auto coupée), SkyLight recapturé au-delà de 0,5°. Session factice « Rain » en mode date pour la frontière. Mode 0 inchangé. Commit a2392e43. Compilation Unreal non lancée : `./tools/unreal/prepare.ps1` avant tout essai.
- Prompt 07 : `SkyDriver` (`SunEnergyScale`, `SunTint`, `SkyIlluminanceScale`, `Revision`, `DateMode`) lu par `WeatherLook.Apply` ; soleil orienté depuis `SkyView`, `rg_sun_direction` lu par `SkyShader` (zéro = repli sur LIGHT0). Exposition : `TonemapExposure` et sensibilités auto × 2^(−offset). Build client vert, « vue du ciel » vert. Reste à voir en jeu : Road Atlanta, 21 juin, 7 h, 13 h 30, 20 h 30. Commit a4da0352.
- Prompt 06 : `FrameView` version 17, champ `Sky` (`SkyView`, 40 octets) publié par `SkyPublisher` (mode Date si `Time.Mode=Date` et site présent, sinon mode 0) ; en-tête natif régénéré. « vue du ciel » vert, zéro allocation. Frontière client (prompt 08) à vérifier. Commit bb6357fd.
- Prompt 05 : `HostSettings.Time` (`time-settings.json`), groupe catalogue « time » (`time.mode/date/local`), launcher avec calendrier et heure 24 h. Non branché à la requête de session (`InRequest` faux) : le réglage n'est lu que par `HostSettings.Time`. Essai visuel du groupe « Heure » restant. Commit f7d5807e.
- Prompt 04 : modèle d'éclairage du ciel (`Compute`, `Reference`, `ReferenceEv`) ; « ciel : éclairage » vert. Commit 855984d0.
- Prompt 03 : horloge, `SiteData`, éphémérides solaire et lunaire, phase et `SkyGeometry` en place. Scénario 49.a : conjonction en longitude vérifiée (écart < 0,1°, obtenu 0,03°) ; k = 0,00137 vérifié contre la valeur calculée par le code, car Meeus ne publie pas de k pour cet exemple (à revoir). Commit 17c4838d.
- Prompt 02 : scénarios « ciel : éphéméride », « ciel : horloge du site », « ciel : éclairage » écrits ; `RG_ONLY="ciel :"` échoue par `NotImplementedException` jusqu'aux prompts 03 et 04, comme attendu. Points d'entrée `internal` (`SkyTime.JulianDay`, `GmstDegrees`, `SolarEphemeris.EquatorialTT`, `LunarEphemeris.EclipticTT`/`PhaseTT`, `SkyLightModel.ReferenceEv`) à garder. Commit 6f1ac27c.
- Prompt 01 : `site.json` des cinq circuits (résidus ≤ 10,85 m ; nord vérifié sur les lignes droites des stands à ≤ 4,9°), outils `site_orientation.py` (`--fetch` remplit le cache, rejouable hors réseau) et `check_site.py`, cache OSM versionné. Long Beach recalé sur les voies nommées. Commit fb7cc4dc.
- Prompt 01 : altitudes Open-Meteo (Copernicus 90 m) : 8, 19, 305, 18, 57 m, écart au tableau du contrat ; `check_site.py` accepte une liste de fuseaux de repli sous Windows.
- Prompt 10 : feuillage et bois sont des matériaux séparés dans les GLB, donc « nu » et « automne » passent par le shader et non par de nouveaux GLB.
- Prompt 10 : pas de forêt peinte à Road Atlanta ni à Imola ; `far_height.bin` ne concerne que les nuages.
- Prompt 10 : il reste 22 atlas d'imposteurs nus à cuire (`bake_variant`, `Leaves` masqué) ; GLB `plane_tree` et `lombardy_poplar` à lire depuis `<dépôt>-ressources`.

## Prompts

- [Prompt 01 — Données de site des cinq circuits](prompt-01.md) — Fait
- [Prompt 02 — Scénarios de l'horloge, de l'éphéméride et de l'éclairage du ciel](prompt-02.md) — Fait
- [Prompt 10 — Sonde : végétation saisonnière et lointaine](prompt-10.md) — Fait — vague 1, parallélisable avec 01 à 05 (lecture seule)
- [Prompt 03 — Horloge du site et éphéméride](prompt-03.md) — Fait — dépend de 02
- [Prompt 04 — Modèle d'éclairage du ciel](prompt-04.md) — Fait — dépend de 02
- [Prompt 05 — Options « Heure » du launcher](prompt-05.md) — Fait — dépend de 01, 03
- [Prompt 06 — Bloc `SkyView` dans la vue commune](prompt-06.md) — Fait — dépend de 03, 04, 05
- [Prompt 07 — Godot : ciel, soleil et exposition à l'heure choisie](prompt-07.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 08 — Unreal : soleil, atmosphère et exposition à l'heure choisie](prompt-08.md) — Fait — dépend de 06 — essai en jeu
- [Prompt 11 — Import de circuit : données de site](prompt-11.md) — Fait — dépend de 01
- [Prompt 09 — Sonde : coût des lumières la nuit](prompt-09.md) — À faire — dépend de 07, 08
- [Prompt 12 — Finalisation](prompt-12.md) — À faire — dépend de 09, 10, 11
