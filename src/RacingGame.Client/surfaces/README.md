# Catalogue des surfaces

`surfaces.json` définit les propriétés globales des sols hors piste ; `surfaces.schema.json` en décrit les bornes. Les valeurs sont des estimations initiales, à calibrer. Les coefficients de pic, fractions et vitesses de glisse alimentent le modèle de pneu ; un échantillon avec de l'eau applique le facteur humide. Les vibreurs utilisent les profils d'asphalte du véhicule avec les facteurs sec ou mouillé du catalogue.

La contamination augmente avec la distance et l'énergie de glissement sur herbe, gravier, sable et terre (prise divisée par deux sur gravier). Elle réduit l'adhérence sur asphalte et vibreur et décroît avec la distance : `cleanDistanceMeters` est la distance ramenant la contamination à 10 % sans glisse, `slideCleaningGain` accélère le nettoyage en glisse. Le coefficient de perte maximale est `maxGripLoss`.
