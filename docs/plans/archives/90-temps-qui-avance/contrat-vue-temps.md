# Contrat : heure locale, réglage et HUD

- `SkyView`, champs ajoutés en fin de structure (version de `FrameView` + 1) : `int LocalDayNumber`, `float LocalMinutes`, `byte TimeAdvancing` (1 si multiplicateur > 1 ou temps qui avance). Mode 0 : 0, 0, 0.
- Option `time.rate` (groupe `time`, après `time.local`) : Choice « ×1 », « ×2 », « ×5 », « ×10 », « ×30 », « ×60 », défaut ×1, `NextStart` ; réglage `TimeSettings.Rate` (ajouté en fin du record du plan 87, défaut 1).
- Réglage graphique F+21 « Ciel en temps réel », interrupteur actif par défaut : actif, recapture du ciel et des reflets à chaque pas publié ; coupé, toutes les 30 s.
- HUD : heure locale `HH:mm` (24 h) à côté de la ligne de spéciale, en mode 1 seulement. Godot : `MinimalHud.cs` (`_stageLine` l.16, l.102, texte l.269). Unreal : `RacingHud.cpp` (aide `P.Text` l.102-118, lignes d'état l.904-928).
