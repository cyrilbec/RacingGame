# Prompt 13 — Essai en jeu de Sebring et retouches

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-comportement.md](contrat-comportement.md), [contrat-donnees.md](contrat-donnees.md).

- Ce prompt attend le retour de l'utilisateur. Sans retour dans la demande reçue : ne rien modifier, rendre `Bloqué (information manquante : essai à faire)` avec ces consignes et les commandes de « Acquis » : Sebring, Godot puis Unreal ; un tour seul (envols vus devant la voiture, retours, vautours) ; un départ avec IA ; un rejeu (même scène) ; launcher « Oiseaux : Aucun » puis comparer les images/s. Dire ce qui gêne : distance d'envol, nombre, emplacements, formes, mouvements.
- Avec retour : corriger (valeurs de `species.json`, recette et `wildlife.json` regénéré, modèles, formules). Une valeur d'un scénario ne change que si le retour l'exige, et le contrat avec.
- Retour « validé » sans demande : rien à changer, `Fait`.
- Contrôles : `RG_ONLY=oiseaux` et ceux des fichiers touchés.
- Critère de sortie : l'utilisateur a validé Sebring (au besoin après un second essai : `Bloqué (information manquante : …)`) ; décisions dans « Acquis ».
