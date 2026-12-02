# Prompt 11 — GT3 R : essai et retouches

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-procedure.md](contrat-procedure.md), [contrat-limite.md](contrat-limite.md), [contrat-journal.md](contrat-journal.md).

- Objectif et périmètre : faire juger la GT3 R recalée par l'utilisateur, au volant, avant les deux autres voitures ; puis corriger ce qu'il signale. Seul arrêt volontaire du plan.

## Première passe (la consigne reçue ne contient pas de réponse de l'utilisateur)

Ne rien modifier. Rendre exactement le statut `Bloqué (information manquante : essai en jeu de la GT3 R)` suivi de ce texte pour l'utilisateur :

> Essai de la 911 GT3 R à Imola, sec, slicks, branche `feature/calibrage-reel`. Cinq tours de chauffe, puis répondre point par point :
> 1. Tosa, Piratella, Rivazza : en braquant davantage à vitesse constante, le volant s'allège-t-il avant que l'avant glisse ?
> 2. Sortie de Tosa et de la Variante Alta, gaz francs : l'arrière part-il progressivement ? Un contre-braquage le rattrape-t-il ?
> 3. Freinage dégressif vers Rivazza : stable ? pivote sans décrocher ?
> 4. Tamburello, Villeneuve : sent-on l'appui (grip et poids du volant qui montent avec la vitesse) ?
> 5. Défauts restants, par virage et par phase (entrée, milieu, sortie) ; poids général du volant.

## Seconde passe (la consigne contient la réponse)

1. Consigner la réponse au journal, section « Essais en jeu », ligne par point.
2. Tout va bien : passer en `validated` les cibles L1-L12 de `src/RacingGame.Physics.Headless/targets/2024_porsche_992_gt3_r.json` dont la mesure est dans la bande (source : « essai en jeu du <date>, journal »). Aucune autre modification.
3. Défaut signalé : le relier à une mesure (allègement du volant → L3, L4, L8, L9 ; arrière brutal → L2, L7, L10, L12 ; instabilité au freinage → L11, D3-D5 ; équilibre → D6-D10), reprendre l'étape correspondante de la procédure, puis resserrer la bande de la cible `limit` concernée du côté qui exclut l'état jugé mauvais (mesure avant retouche hors bande, mesure après retouche dedans) et la passer en `validated`. Défaut sans mesure qui le distingue : ajouter la mesure au banc de limite avant de retoucher.
4. Défaut du retour de force (poids général, bruit, à-coups) : ligne au journal, renvoi au prompt 18.

- Fichiers de départ : ceux des prompts 09 et 10 selon l'étape reprise (`vehicle.json` de la voiture, `tools/tire_sheets/*.json`, `HandlingBench.cs`).
- Ne pas modifier les contrôles `Run` ; `targets/*.json` : groupe `limit` de la GT3 R seulement, comme décrit.
- Scénarios d'itération : `RG_ONLY="banc de limite : 2024_porsche_992_gt3_r|calibrage réel : 2024_porsche_992_gt3_r|banc réel : 2024_porsche_992_gt3_r"` ; fin de prompt : headless complet (`AGENTS.md`), conditions de fin du contrat.
- Critère de sortie : réponse consignée ; chaque défaut a une suite (retouche mesurée ou renvoi) ; cibles bloquantes de la GT3 R tenues ; 0 `FAIL`. Retouches faites : le dire, pour un nouvel essai à la finalisation.
