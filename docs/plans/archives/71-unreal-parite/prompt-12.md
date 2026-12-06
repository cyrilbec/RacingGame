# Prompt 12 — Liaison Unreal et HUD FFB du complément v17

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-complement.md](contrat-complement.md), [contrat-portage.md](contrat-portage.md).

- Préalable : `RG_API_VERSION` vaut 17 et `rg_ffb_sample` fait 56 octets dans `rg_host.h`, sinon `Bloqué (dépendance : prompt 11)`.
- Liaison : `RacingHostApi.h` et `.cpp` (pointeur `SetTireGeometry` et `Resolve("rg_host_set_tire_geometry")`) ; `URacingHostSubsystem::SetTireGeometry(Wheel, Outer, Rim, Half)` près de `CopyFfbTelemetry` (`RacingHostSubsystem.cpp` ~330). L'appel avec la mesure du maillage est fait au prompt 05, pas ici.
- HUD FFB (`RacingHud.cpp` ~584-700, mêmes règles que `FfbTelemetryHud.cs` 80-140 et `ForceFeedbackGraph.cs` 39-95) : abscisse = `age_seconds` sur 2,5 s, seuls les échantillons de la `attempt` du dernier échantillon, graduations « -2,5 s » et « 0 s » ; courbe traitée en `ClippingColor` (1, 0,58, 0,29) si `saturated` ; panneau : libellé de `status` (table des libellés de `ForceFeedbackRuntime.Describe`, recopiée en constantes), « Diagnostic périmé » au-delà de 0,25 s de silence, pas FFB sautés (`missed_samples`), pourcentage de saturation, couple mesuré (masqué si NaN). Supprimer les mentions « sans horodatage ».
- Validation : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1`. Unreal absent : `Bloqué (outillage : Unreal)`.
- Critère de sortie : build et tests verts (dont `RoadApiTest` en v17). Essai en jeu à lister : graphe FFB à l'axe temps, saturation en orange, statut au volant.
