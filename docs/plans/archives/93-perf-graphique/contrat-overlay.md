# Contrat — overlay de performances

Lu par les prompts 02 et 03. Même présentation dans les deux clients (interface commune) ; une mesure que le moteur n'expose pas s'affiche `n/d`, sans ligne retirée.

- Position : coin haut-droit, marge 12 px à 1080 p (mise à l'échelle avec la hauteur d'écran), texte monospace blanc sur fond noir à 60 % d'opacité, au-dessus du HUD de jeu. Unreal : rien dessiné si `RacingCapture::IsRequested() || RacingReplayRender::IsRequested()` (même garde que `ARacingHud::DrawHUD`).
- Rafraîchissement du texte : toutes les 0,5 s, sur les images écoulées dans la fenêtre (pas une valeur instantanée). Fonctionne aussi en pause.
- Lignes, dans cet ordre (nombres en culture invariante, point décimal) :

| Ligne | Exemple | Calcul |
|---|---|---|
| `Image` | `Image      8.3 ms` | moyenne du temps entre images sur la fenêtre, 1 décimale |
| `FPS` | `FPS        120` | images de la fenêtre / durée de la fenêtre, entier arrondi |
| `Pire` | `Pire      14.1 ms` | plus long temps entre images de la fenêtre, 1 décimale |
| `CPU rendu` | `CPU rendu  3.2 ms` | temps CPU de préparation du rendu de la dernière image, 1 décimale |
| `GPU` | `GPU        6.9 ms` | temps GPU de la dernière image, 1 décimale |
| `Dessins` | `Dessins    2431` | appels de dessin de la dernière image, entier |
| `Primitives` | `Primitives 3.42 M` | primitives de la dernière image, en millions, 2 décimales |
| `VRAM` | `VRAM       5120 Mio` | mémoire vidéo utilisée, en Mio (1 048 576 octets), entier |
| moteur | `Godot 4.7` / `Unreal 5.8` | nom et version majeure.mineure du moteur en cours |

Cas de référence : 60 images de 8 ms puis une de 20 ms dans une fenêtre de 0,5 s → `Image 8.2 ms` (500/61), `FPS 122`, `Pire 20.0 ms`.

- Coût : rien n'est créé quand le réglage est masqué ; la mesure GPU n'est activée que par l'overlay. Pas d'allocation par image : le texte n'est reconstruit que toutes les 0,5 s.
- Sources Godot (4.7) : temps entre images = `delta` de `_Process` (pas `Engine.GetFramesPerSecond`, qui lisse) ; `rid = GetViewport().GetViewportRid()` ; `RenderingServer.ViewportSetMeasureRenderTime(rid, true)` dans `_Ready`, `false` dans `_ExitTree` ; CPU rendu = `RenderingServer.GetFrameSetupTimeCpu() + RenderingServer.ViewportGetMeasuredRenderTimeCpu(rid)` ; GPU = `RenderingServer.ViewportGetMeasuredRenderTimeGpu(rid)` ; dessins, primitives, VRAM = `RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.TotalDrawCallsInFrame)`, `…TotalPrimitivesInFrame`, `…VideoMemUsed` ; version = `Engine.GetVersionInfo()` (`major`, `minor`).
- Sources Unreal (5.8) : temps entre images = `FApp::GetDeltaTime()` ; CPU rendu = `FPlatformTime::ToMilliseconds(GRenderThreadTime)` ; GPU = `FPlatformTime::ToMilliseconds(RHIGetGPUFrameCycles(0))` ; dessins et primitives = `GNumDrawCallsRHI[0]` et `GNumPrimitivesDrawnRHI[0]` ; VRAM = `n/d` ; version = `ENGINE_MAJOR_VERSION`, `ENGINE_MINOR_VERSION`. Modules `RenderCore` et `RHI` déjà dans `RacingGame.Build.cs`. Un symbole absent de l'Unreal 5.8 installé : afficher `n/d` pour cette ligne et le noter dans le compte rendu.
