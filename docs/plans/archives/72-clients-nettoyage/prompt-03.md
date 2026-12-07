# Prompt 03 — Publieurs existants sous IFramePublisher

Modèle : Sonnet, thinking low

- Objectif : `TyresPublisher`, `WeatherPublisher`, `SprayPublisher` et `OpponentPublisher` implémentent `IFramePublisher` (`Reset`, `Publish(in FrameContext, ref FrameView)`), appelés dans la même boucle ordonnée que les publieurs du plan 68, sans changer l'ordre des écritures ni les valeurs.
- Fichiers de départ : `src/RacingGame.Host/GameHost.Tick.cs` (resets ~100-108, appels ~126-140), `TyresPublisher.cs` (~32), `WeatherPublisher.cs` (~34, ~50), `SprayPublisher.cs` (~43), `OpponentPublisher.cs` (~18), `src/RacingGame.Host/Presentation/IFramePublisher.cs` et `FrameContext`.
- Comportement identique : les scénarios « frontière : équivalence » existants ne changent pas ; une valeur qui bouge = `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY=frontière|natif :`.
- Critère de sortie : tous verts, 0 octet par `Tick`, un seul point d'appel des publieurs dans `Tick`.
