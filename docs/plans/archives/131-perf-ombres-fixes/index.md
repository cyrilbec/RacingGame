# Chantier « perf-ombres-fixes » — index

Orchestrateur : Haiku, thinking low

Objectif : précalculer les ombres des objets fixes d'un circuit (Godot : `LightmapGI` cuit sans clic ; Unreal : cache statique des ombres virtuelles) pour que le réglage `StaticShadows` du plan 128 devienne effectif, avec repli temps réel. Conception : `contexte.md`.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 131-perf-ombres-fixes

## Règles communes

- Dépend du plan 128 intégré dans `campagne/perf-affichage` (prompt 01 : synchro). Ce plan ne modifie ni la table des réglages, ni l'aide, ni le contrat de frontière, ni les en-têtes C ; un manque : `Bloqué (information manquante : …)`.
- Prompts en série ; Godot avec fenêtre : une seule instance, session `>console` vérifiée par `qwinsta` ; mesures `exclusif machine`. Unreal ne démarre pas sur cette machine : compilation et tests `-nullrhi` seulement.
- Les données de précalcul ne sont jamais versionnées ; sans données, sans réglage à 1 ou hors ciel « Actuel », le rendu reste celui d'aujourd'hui.
- Preuves : [contrat-preuves.md](contrat-preuves.md) ; un échec est `Bloqué (échec : …)`, jamais un seuil élargi. Bloqué au prompt 02 : plan parqué, prompts 03 à 07 non exécutés.
- Validation : après C#, `./tools/test.ps1 -Palier unit,architecture` (7 échecs `ImpactAudioTests` préexistants à ignorer) ; jamais `verify.ps1`, `verify-quick.ps1` ni la suite headless complète.

## Contrats figés

- [contrat-precalcul.md](contrat-precalcul.md) : données et outil de cuisson, voies à essayer, règle de validité du client, bornes d'image et de gain, équivalent Unreal, sections « Voie retenue » et « Mode d'éclairage retenu ».
- [contrat-preuves.md](contrat-preuves.md) : preuve de chaque critère, commande, valeur attendue, et essai final.

## Acquis

- Prompt 01 : plan 128 intégré (d0c6fff1, sans conflit) ; build et palier verts hors 7 `ImpactAudioTests` préexistants. Noms réels : Godot `internal static int Decided(HostRenderSetting)` (`Assembly/RenderSettingsApply.cs`) ; Unreal `int32 Decided(int32 SettingId)` (`RacingRenderSettings.cpp`) ; cases `StaticShadows` neutres : `RenderSettingsApply.cs:172`, `RacingRenderSettings.cpp:241`.
- Prompt 02 : voie **V2** (éditeur piloté par plugin temporaire appuyant sur « Bake Lightmaps » ; V1 impossible : aucune méthode de cuisson exposée) ; `tools/godot/bake-static-shadows.ps1`, `bake_static_shadows.gd`, `editor_plugin/` ; UV2 par `lightmap_unwrap` (1,0 m) sur 513 maillages, les 287 à UV2 existantes (route, bordures) non cuits ; soleil `BAKE_DYNAMIC`, masque d'ombre Overlay ; Sebring : 100 s, 254 093 601 octets (borne 268 435 456 : marge 14 Mo), 4 fichiers, aucun `ERROR`, cache non suivi (`/content/stages/*/cache/`) ; `project.godot` restauré à l'octet (2930c052). Pour le 04 : `scene.scn` porte les maillages sans matériaux → recopier ceux du jeu et affecter `LightData` depuis `lightmap.lmbake`.
- Prompt 03 (bff030a5) : `capture-track-render.ps1 -Set "nom=valeur|…"` et `rects.json` par vue (voiture projetée) ; vue `poursuite` (caméra à 7 m derrière la voiture) ; `tools/godot/compare_static_shadows.py <ref> <test>` (lignes `COMPARE`, code 1 hors bornes du contrat), testé par pytest (5 cas synthétiques, rouge puis vert). Référence Sebring sec `static-ref` capturée (36 images) ; les rects des vues éloignées sont minuscules, seule `poursuite` sert aux rapports voiture.
- Prompt 04 (6a133847) : mode D2 ; `StaticShadows` classe d'instance (`TryAttach`, `Seal`, `Present(sky, sun)`) ; Sebring : 379 maillages cuits sur 513 (134 remplacés par le chargeur) ; décor cuit sur un calque propre exclu du `shadow_caster_mask` du soleil (voitures, végétation, bord de piste, route projettent toujours) ; `LightmapGI` ajouté/retiré selon le ciel ; `verify_static_shadows` 19 PASS, `render_look` 35 PASS ; vues dans les bornes (`rapport_voiture` 0,89-0,97, `rapport_sous_voiture` 0,82-0,97) ; vue `poursuite` : pose non déterministe, comparer à une référence de la même série (`static-ref2`). **Preuve 6b non satisfaite** (`rapport_ombre_voiture` 0,98 avec, 0,96 sans : ne discrimine pas) ; **gain nul** (10,37 contre 10,40 ms) : 81 % des projeteurs d'ombre sont les piles de pneus `DynamicTyres` → prompt 08.
- Prompt 08 (6071324d) : **gain nul, constat corrigé** : le « 81 % de projeteurs = piles de pneus » comptait hors masque du soleil et hors distance d'ombre (150 m à Haut) ; projeteurs réels en cockpit 1 708 k triangles dont 87 k de pneus (5 %), 803 k de décor non cuit, 475 k de voiture ; couper les pneus : 0,0 ms ; le soleil entier coûte 0,87 ms de GPU, les calques cuits n'en retirent que 0,06 ms ; `static_shadows` 0 contre 1 en `-MainThread` : dans le bruit (0,2 ms). Aucun correctif de jeu. Preuve 6b satisfaite : `rapport_ombre_voiture` 0,98-1,04 avec ombre de voiture, −0,01 sans (`compare_static_shadows.py <ref> <test> <sans>`, `capture-track-render.ps1 -NoCarShadow`, bandes `<vue>:ombre`/`<vue>:lumiere` dans `rects.json`, n/a si l'ombre ne tombe pas de côté). **Le critère de gain 0,5 ms (preuve 7) ne peut pas être atteint sur Sebring à Haut.**
- Conclusion (plan abandonné, décision de l'utilisateur) : le gain mesuré des ombres précalculées de Sebring est de 0,06 ms (critère 0,5 ms) ; le soleil entier coûte 0,87 ms de GPU ; branche non fusionnée et supprimée, travail non intégré à main.

## Essai en jeu (une seule sollicitation finale)

Voir la fin de [contrat-preuves.md](contrat-preuves.md) : fuites de lumière et coutures, raccord temps réel et précalculé, bascule en mode date, ombre portée des voitures, gain et mobilité du décor sous Unreal.

## Prompts

- [Prompt 01 — Synchro avec le plan 128](prompt-01.md) — Fait
- [Prompt 02 — Faisabilité du précalcul sans clic](prompt-02.md) — Fait — dépend de 01 — exclusif machine
- [Prompt 03 — Outils de capture à réglages et de comparaison d'images](prompt-03.md) — Fait — dépend de 02 — exclusif machine
- [Prompt 04 — Chargement par le client Godot et mode d'éclairage](prompt-04.md) — Fait — dépend de 03 — exclusif machine
- [Prompt 08 — Ombres des piles de pneus et mesure discriminante de l'ombre de la voiture](prompt-08.md) — Fait — dépend de 04 — exclusif machine
- [Prompt 05 — Client Unreal : cache statique d'ombres et retrait du motif « Sans effet »](prompt-05.md) — Abandonné — gain mesuré inférieur au critère
- [Prompt 06 — Mesures : ombres précalculées contre temps réel](prompt-06.md) — Abandonné — gain mesuré inférieur au critère
- [Prompt 07 — Finalisation](prompt-07.md) — Abandonné — gain mesuré inférieur au critère
