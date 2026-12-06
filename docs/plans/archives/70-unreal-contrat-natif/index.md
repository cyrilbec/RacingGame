# Chantier « unreal-contrat-natif » — index

Orchestrateur : Haiku, thinking low

Objectif : le client Unreal applique les vues publiées par l'hôte depuis le plan 68 (HUD, écrans, surface, météo, émissions, caméras) et perd les règles qu'il recopiait de Godot. Aucune nouvelle version d'API.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 70-unreal-contrat-natif

## Règles communes

- Démarre après l'intégration du plan 68 dans la branche de campagne (rebase au prompt 01). Une seule instance d'Unreal à la fois, y compris face aux plans 69 et 71.
- Le client applique, il ne calcule pas : toute donnée manquante se signale `Bloqué (contrat : …)`, elle ne se recalcule pas dans le client.
- Rien sous `Content/` n'est commité ; aucune capture ouverte, l'utilisateur juge à l'œil en jeu.
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt : `build.ps1` et `test.ps1` ; suite complète et `verify-quick.ps1 -Client all` au prompt 05.

## Campagne 68-72 (précisions du 6 décembre 2026)

- Ordre : 68 et 69 en parallèle (fichiers distincts), 68 intégré le premier ; 70 après 68 ; 71 après 69 et 70 ; 72 après 71.
- Versions d'API réservées, non réattribuables : v14 plan 68, v15 plan 69, v16 plan 71 ; le plan 70 n'en change pas.
- « Branche de campagne » : la branche d'intégration où les plans 68 à 72 s'intègrent (pas `main`). Tout préalable « rebase » vise elle ; la condition de version (`RG_API_VERSION`, `FrameView.CurrentVersion`) se vérifie sur elle.
- Une seule instance d'Unreal à la fois dans toute la campagne : les prompts Unreal des plans 69, 70 et 71 ne tournent jamais en parallèle entre eux.
- Hors périmètre : FMOD Studio sous Unreal, shaders communs, rendu hors ligne de rejeu sous Godot.
- Les mentions « essai en jeu » se listent dans `artifacts/campagne/<campagne>/essai-final.md` (dossier hors Git du dépôt principal) ; on ne les attend jamais.
- Pas de fusion dans `main` ni de push sans demande de l'utilisateur.
## Contrats figés

- [contrat-bascule.md](contrat-bascule.md) : code Unreal à remplacer, champ de vue à lire, ce que le client garde.

## Acquis

- Prompt 01 : RacingHud et les écrans gt3 et lapTimer d'Unreal lisent view.hud et view.dash_screen ; StepPage retiré (la page est portée par l'hôte) ; moyennes, usure, fenêtre optimale et aéro des pneus restent côté client Unreal (non publiés).
- Prompt 02 : RacingCarSurface, RacingCarWaterFilm, ARacingEnvironment et ARacingRain lisent view.surface et view.weather_fx ; règles supprimées (Step, DiscGlow, RacingWeather::Step, dérive des nuages) ; tests Unreal 20/20 ; écarts : forçage DiscTempC sans effet, rain_gain/flow_gain/merge_gain fixés dans le matériau, vent des nuages lu en (X, Z) par l'hôte (à vérifier dans le repère Unreal).
- Prompt 03 : ARacingTireEmissions et ARacingSpray n'émettent que les nombres publiés (view.effects.spawns, spray_bow_spawns, spray_jet_spawns) ; budgets, masses, styles par surface et forçages de planche supprimés ; herbe, nappes, mottes et styles non lus côté Unreal (plan 71) ; spray_puff_spawn total inutilisé ; tests Unreal 20/20.
- Prompt 05 : finalisation ; suite headless complète sans échec ; Unreal 19/19 ; contrat-bascule : identifiants hors `.cs` remplacés par des noms en texte.
- Prompt 04 : -rgreplaycams=1 remplit replay_cameras ; URacingReplayCameras applique view.camera (coupe seule) ; ARacingCarPawn envoie SetBodyBounds (ISO m, repère voiture) après le premier tick ; plan de coupes externe du rendu hors ligne validé puis ignoré (avertissement) ; rétroviseur central garde un calcul d'arrière local (RearCameraBodyCm) ; test Replay.Cameras retiré côté Unreal (remplacé par le scénario hôte) ; tests Unreal 19/19.

## Prompts

- [Prompt 01 — HUD et écrans de bord sur les vues](prompt-01.md) — Fait — essai en jeu
- [Prompt 02 — Surface, film d'eau, météo et pluie sur les vues](prompt-02.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 03 — Émissions et gerbes sur les vues](prompt-03.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 04 — Caméras de rejeu, capot et arrière par l'hôte](prompt-04.md) — Fait — dépend de 01 — essai en jeu
- [Prompt 05 — Finalisation](prompt-05.md) — Fait — dépend de 02, 03, 04
