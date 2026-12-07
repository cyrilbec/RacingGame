# Contrat — essais à l'oreille

Ce que l'utilisateur juge en jeu, Porsche 992 GT3 R et 992 GT3 Cup, vue intérieure puis extérieure. Un prompt marqué `— essai en jeu` recopie dans son compte rendu les lignes de sa section ; le prompt final les recopie toutes, avec les tronçons couverts trouvés par le prompt 09.

## Chocs de roue (prompt 06)

- Imola, Variante Alta et Acque Minerali : vibreurs attaqués fort. Un « clac » à l'entrée sur le vibreur, pas une rafale ; le grondement continu reste celui des vibrations d'habitacle, sans doublon.
- Sebring, virage 17 (bosses de la piste en béton) : butées touchées, coup sourd plus présent en vue intérieure.
- Road Atlanta, descente vers le virage 12, ou sortie de piste sur une bosse : retombée audible, proportionnée à la hauteur.

## Chocs de carrosserie et frottement (prompts 06, 07 puis 10)

- Long Beach, murs de béton (Shoreline Drive, épingle) : frotter le mur à 30-60 km/h → un choc à l'attaque puis un frottement continu qui suit la vitesse, sans mitraillage ; s'arrête net en quittant le mur.
- Long Beach, choc franc dans un mur : violence perceptible entre une touchette et un choc à 100 km/h ; avec échantillons, un froissement en plus pour les chocs moyens et forts.
- Sebring : mur de pneus contre glissière (sourd contre métallique, la glissière résonne) ; Daytona : grillage du banking (aigu, cliquetant).
- Sortie dans le bac ou l'herbe avec talonnage : son de sol, distinct d'un mur.

## Réverbération (prompt 11)

- Sebring, ligne droite de l'aérodrome : témoin ouvert, aucune réverbération perceptible.
- Long Beach, Shoreline Drive entre les murs : présence et légère traîne, plus nette en vue extérieure, sans effet de cathédrale.
- Imola et Daytona, ligne droite des stands devant les tribunes : réflexion d'un seul côté.
- Sous chaque pont ou passerelle du rapport du prompt 09 (attendu au moins à Road Atlanta avant le virage 12) : traîne nette à l'entrée, qui se défait en 0,5 à 1 s à la sortie, sans saut.
- Si l'effet est trop fort ou trop faible : régler `content/audio/acoustics-tuning.json` (`WetMaxDb`, `DecayMaxMs`, `InteriorWetOffsetDb`), sans code.

## Interrupteurs et volume (prompt 06 puis 11)

- `audio.json` : chaque interrupteur à `false` coupe son seul effet ; `impactVolumeDb` −12 et +6 changent le niveau des chocs seuls.
