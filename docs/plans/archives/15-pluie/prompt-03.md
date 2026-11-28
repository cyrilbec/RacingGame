# Prompt 03 — Eau sur la piste : état et évolution

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-eau.md](contrat-eau.md), [contrat-meteo.md](contrat-meteo.md).

**But.** Faire évoluer l'eau de la piste sous la pluie, l'écoulement, l'évaporation et les passages de roues, sans encore la brancher sur l'adhérence.

**Fichiers.** Nouveaux : `src/RacingGame.Physics/Track/TrackWaterState.cs`, `TrackWaterSettings.cs`, `src/RacingGame.Physics.Headless/TrackWaterScenarios.cs`. Modifié : `Program.cs`.

**Travail.**
1. Types et équations du contrat. Tableaux préalloués au constructeur ; `Step` met à jour une tranche de stations de sorte que toute la grille l'est en `SliceSeconds` (indice de tranche déterministe, fonction du temps simulé).
2. Ruissellement : flux calculés dans un tampon puis appliqués, pour que le résultat ne dépende pas de l'ordre de parcours ; bouclage en station.
3. `ApplyWheelPass` : cellules couvertes par la largeur, report latéral, masse chassée retournée.
4. `PublishIfDue` : instantané R8 par échange de référence `volatile`, sans verrou.
5. `Reset(FromWeather)` : intègre 30 min de la première clé sans roue (au chargement, pas dans le pas).

**Scénarios (`TrackWaterScenarios.cs`, carte `Uniform` 2 %, route droite de 1 km, demi-largeur 6 m).**
- Bilan de masse : pluie − sorties de bord − évaporation − masse chassée = Δ stock, écart relatif < 1e-4 sur 30 min.
- Équilibre après 15 min à intensité constante, à 5 m de l'axe : I 10 → 0,05 à 0,3 mm ; I 50 → 0,4 à 1,2 mm ; I 100 → 1 à 3 mm.
- Cuvette de 10 mm (carte synthétique) : pleine sous I 50 ; garde plus de 5 mm 10 min après l'arrêt, quand la chaussée voisine est sous 0,1 mm.
- Séchage sans voiture (I 50 → 0, nuages 0,5) : film < 0,05 mm entre 10 et 40 min.
- Trajectoire : 30 passages à 50 m/s sur une ligne fixe → la ligne passe sous 0,05 mm au moins 2 fois plus vite qu'à 2 m de la ligne.
- Déterminisme (empreintes bit à bit), 0 octet alloué par `Step` et `ApplyWheelPass`, coût moyen de `Step` < 20 µs sur une grille de la taille d'Imola (afficher la mesure).

**Sortie.** scénarios ciblés verts (`RG_ONLY`). Doc : section « Eau sur la piste » du README physique (grille, équations, réglages).

**Hors périmètre.** Adhérence, solveur, rendu.
