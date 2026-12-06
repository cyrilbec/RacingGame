# Prompt 01 — HUD et écrans de bord sur les vues

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-bascule.md](contrat-bascule.md).

- Préalable : `git rebase <branche de campagne>` ; `FrameView.CurrentVersion` doit valoir 11 et `RG_API_VERSION` 14 sur cette branche, sinon `Bloqué (dépendance : plan 68 non intégré)`.
- Objectif : `ARacingHud` et `URacingDashboard` (mises en page `gt3` et `lapTimer`) affichent `view.hud` et `view.dash_screen` ; leurs formats, seuils, couleurs et pagination disparaissent (lignes du contrat).
- Fichiers de départ : `RacingHud.cpp`, `RacingDashboardScreen.cpp`, `RacingDashboardLayouts.cpp`, `RacingDashboard.cpp` ; textes UTF-8 du C : conversion par `UTF8_TO_TCHAR` sur le tampon borné (motif existant de `gear_diagnostic` dans `RacingHud.cpp`).
- Validation : `./tools/unreal/build.ps1` puis `./tools/unreal/test.ps1`. Unreal absent : `Bloqué (outillage : Unreal)`.
- Critère de sortie : build et tests verts ; plus de `FormatTime`, `FormatSplit`, seuil de température ni couleur de règle dans ces fichiers. Essai en jeu à lister : HUD et écrans identiques à Godot, changement de page.
