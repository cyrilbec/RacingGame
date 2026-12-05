# Prompt 12 — Point visuel de mi-plan

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md).

- Capturer `lb-mi` (sec) et `lb-mi-mouille`, comparés à `lb-avant*`.
- Si la consigne reçue ne contient pas encore l'avis de l'utilisateur : ne rien commiter et rendre `Bloqué (information manquante : avis sur captures/rendu-piste/lb-mi et essai en jeu)`, avec le tableau `gpu_ms` et ce qu'il faut essayer (992 GT3 R, Long Beach : vibreurs, murs, épingle, passages sous les ponts, pluie).
- Avec son avis : réglages simples (hauteurs, densités, distances ; régénérer par la chaîne). Demande plus lourde : la noter dans « Acquis ».
- Contrôles selon les fichiers touchés : `RG_ONLY=dents :|json`, `verify_trackside.gd`, `verify_ribbons.gd`.
- Critère de sortie : avis reçu, réglages faits, avis résumé dans « Acquis ».
