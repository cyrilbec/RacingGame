# Prompt 16 — Point visuel de mi-plan

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-budget.md](contrat-budget.md).

- Objectif : soumettre la première moitié à l'utilisateur.
- Capturer `-Tag sf-mi` (sec) et `sf-mi-mouille`, comparés à `sf-avant*`.
- Si la consigne reçue ne contient pas encore l'avis de l'utilisateur : ne rien commiter et rendre `Bloqué (information manquante : avis sur captures/rendu-piste/sf-mi et essai en jeu)`, avec la planche, le tableau `gpu_ms` avant / après et ce qu'il faut essayer (992 GT3 R, Sebring, tour complet : vibreurs, béton au volant, hôtel de l'épingle, pneus de près et transition à 60 m, herbe, pluie).
- Avec son avis : appliquer les réglages simples demandés (hauteurs, amplitudes, densités, distances ; régénérer par la chaîne). Une demande plus lourde : la noter dans « Acquis » comme suite à décider.
- Contrôles selon les fichiers touchés : `RG_ONLY=dents :|dalles :|json`, `verify_trackside.gd`, `verify_ribbons.gd`.
- Critère de sortie : avis reçu, réglages faits, avis résumé dans « Acquis ».
