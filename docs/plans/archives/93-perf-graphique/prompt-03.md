# Prompt 03 — Overlay Unreal

Modèle : Haiku, thinking medium (dessin de texte sur le modèle du HUD existant, symboles donnés par le contrat).

Contrats à lire : [contrat-reglage.md](contrat-reglage.md), [contrat-overlay.md](contrat-overlay.md).

- Objectif : afficher l'overlay du contrat dans le client Unreal quand `RacingRender::Setting(RG_HOST_RENDER_SETTING_PERF_OVERLAY) == 1`.
- Créer `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingPerfOverlay.h/.cpp` : `namespace RacingPerfOverlay { void Tick(float DeltaSeconds); void Draw(UCanvas* Canvas, float Scale); }`. État statique : fenêtre de 0,5 s (somme, nombre, maximum), `FString` du texte reconstruit à l'échéance seulement.
- Branchement dans `RacingHud.cpp`, `ARacingHud::DrawHUD` (ligne ~890) : après la garde capture/rejeu et `if (!Canvas || !GEngine) return;`, si le réglage vaut 1, `RacingPerfOverlay::Tick(FApp::GetDeltaTime())` puis `RacingPerfOverlay::Draw(Canvas, Canvas->SizeY / ReferenceHeight)`, avant la lecture de `View` (l'overlay s'affiche même sans image hôte). Fond par `FCanvasTileItem` en `SE_BLEND_Translucent`, texte par `FCanvasTextItem` avec `GEngine->GetSmallFont()` (monospace non exigée si aucune police fixe n'est déjà chargée).
- Aucun include hors du module, de l'en-tête `rg_frame_view.h` et des en-têtes moteur ; l'option se lit par `RacingRender::Setting` (déjà alimentée par le prompt 01).
- Compilation : `./tools/unreal/build.ps1` si Unreal est installé ; absent : le signaler (`AVERT`), sans échec. Ne pas lancer le jeu (prompt 04).
- Scénarios d'itération : `RG_ONLY="frontière|réglages traités par les deux clients"`.
- Critère de sortie : compilation Unreal verte (ou absence signalée), scénarios ciblés verts, lignes `n/d` éventuelles listées dans le compte rendu.
