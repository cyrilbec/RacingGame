# Contrat — souffle des voitures

- Source : `FrameView.SprayCars` (joueur à l'index 0 ; position et `Velocity` en m/s) ; aucun accès hors de `RacingGame.Host`.
- Les 8 voitures les plus proches de la caméra avec `V > 10 m/s`. Godot : texture globale `rg_wake` 8×2 RGBAF (ligne 0 : position, `V` ; ligne 1 : direction unitaire de la vitesse) et entier global `rg_wake_count`. Unreal : 16 vecteurs de `MPC_RgWind` et un scalaire de compte.

Pour un point `P` et une voiture `C` de direction `n` :

- `s = dot(C - P ; n)` : distance derrière la voiture ; `L = min(1,0 s·V ; 40 m)` ; hors de `[-2 ; L]` : nul.
- `l` = distance de `P` à la droite `(C ; n)`.
- `k = clamp(V / 70 ; 0 ; 1)²·exp(-l² / 18)·(1 - clamp(s / L ; 0 ; 1))`
- déplacement : `0,25 m·k·w·(0,6 + 0,4·sin(2π·6·t + s))·normalize(0,6·n + 0,4·écart latéral unitaire)`
- `w` : herbe `(y/h)²` ; cartes et arbres `clamp(1 - y / 4 m ; 0 ; 1)·clamp(y / 0,3 m ; 0 ; 1)` plus poids de feuillage (écorce : 0).

Somme sur les voitures, bornée à 0,35 m. Compte nul ou effet WindWake coupé : aucune boucle. Appliqué seulement si le pied de l'instance est à moins de 60 m de la caméra.

Cas : `V` = 70, `s` = 0, `l` = 0 → `k` = 1 ; `l` = 3 → 0,61 ; `l` = 10 → < 0,01 ; `s` = 20 → `k` = 0,5 (`L` = 40).
