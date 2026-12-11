# Contrat — banc par circuit et règle de grille

Lu par les prompts 08 et 09.

## Banc (prompt 08)

- `RealtimeBench.Physics2000HzRealtime` (`src/RacingGame.Physics.Headless/Bench/RealtimeBench.cs:~78`) et `TracksidePilot` (`~37`) prennent la spéciale choisie par `--stage <id>` (`HeadlessOptions.cs:~85`), manifeste chargé et option activée ; sans `--stage` : Sebring (comportement actuel).
- `TracksidePilot` rapporte le coût moyen par pas du monde mobile (`ContactCar` de toutes les voitures + `Advance`), en µs, corps endormis, puis avec la voiture traversant une zone d'objets.
- Mesures : les 4 circuits (`sebring`, `daytona`, `long_beach`, `road_atlanta`), machine au repos, `-c Release`. Acquis : par circuit, nombre de mobiles, µs par pas (endormis / actifs), `AVERT` éventuel.

## Règle de grille (prompt 09)

Grille requise si, sur un circuit : `AVERT` de cadence 2 000 Hz confirmé au repos, ou coût moyen du monde mobile > 25 µs par pas (5 % de 500 µs). Sinon prompt 09 `Fait` sans code, Acquis « grille inutile : <max µs> ».

Grille si requise (`MobileObjectWorld`, fichier `MobileObjectWorld.Grid.cs`) :
- grille 2D uniforme sur x, y, maille 8 m, construite une fois au constructeur au format CSR (`int[] cellStart`, `int[] cellBodies`, indices croissants dans chaque maille) sur les poses initiales ; corps réveillés tenus dans une liste à capacité fixe ;
- `ContactCar` : candidats = corps des mailles touchées par la sphère englobante balayée de la voiture, plus les corps réveillés ; dédoublonnés par tampon d'horodatage (`int[] stamp`), traités par indice croissant ;
- `ContactPair` : seulement les paires dont au moins un corps est réveillé ;
- déterminisme : mêmes contacts dans le même ordre que la boucle complète ; scénario d'empreinte grille contre boucle complète (drapeau interne `UseGrid`, défaut vrai) ;
- zéro allocation dans `Step` ; un corps déplacé hors de sa maille initiale reste candidat tant qu'il est réveillé et est réinséré par `Reset` seulement.
