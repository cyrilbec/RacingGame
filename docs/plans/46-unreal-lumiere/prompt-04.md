# Prompt 04 — Environnement : soleil, ciel, brouillard, exposition

Modèle : Sonnet, thinking low (acteur C++ suivant un contrat de valeurs).

Contrats à lire : [contrat-outils.md](contrat-outils.md), [contrat-environnement.md](contrat-environnement.md).

- Objectif : créer `ARacingEnvironment` avec ses cinq composants et leurs valeurs, sans la météo (prompt 10), sans les nuages (prompt 09) et sans les autres réglages de post-traitement (prompt 11).
- Résultat attendu : le circuit est éclairé par le soleil et le ciel, avec illumination et reflets Lumen, ombres portées et brume de distance.
- Fichiers de départ :
  - Nouveaux `RacingEnvironment.h` et `.cpp` dans `src/clients/RacingGame.Client.Unreal/Source/RacingGame/`.
  - `RacingGameMode.cpp`, `ARacingGameMode::StartPlay` (l.~73-104) : création de l'acteur avant `Super::StartPlay()`.
  - En-têtes du moteur pour les noms de propriétés : `Engine/Source/Runtime/Engine/Classes/Components/DirectionalLightComponent.h`, `SkyAtmosphereComponent.h`, `SkyLightComponent.h`, `ExponentialHeightFogComponent.h`, `PostProcessComponent.h`, et `Classes/Engine/Scene.h`.
- `SetOverrides` et `Describe` existent dès ce prompt, selon le contrat (valeurs rangées, sans effet).
- Test à ajouter : `RacingGame.Environment.Sun` (`Tests/EnvironmentTest.cpp`, sans rendu, modèle `Tests/HostLifecycleTest.cpp`) : la direction vers le soleil d'un `ARacingEnvironment` créé dans un monde de test égale celle du contrat à 1e-3 près.
- Vérification : `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`, puis un lancement de 60 s en fenêtre (commande du prompt 03) : aucune ligne `Error` de `LogRacingRender`.
- Scénarios d'itération : aucun.
- Critère de sortie : build et tests à 0, test du soleil compris ; journal sans erreur de rendu.
- Essai en jeu (à lister dans le compte rendu) : lancer une partie sur Imola, vérifier que la piste est éclairée, que les ombres suivent la voiture et que l'exposition s'adapte en vue habitacle.
