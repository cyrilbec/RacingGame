# Chantier « reglages-graphiques » — index

Orchestrateur : Haiku, thinking low

Objectif : régler finement dans le launcher (page « Graphismes ») l'affichage propre à Godot et à Unreal : réglages communs ou réservés à un moteur, publiés par `IHostRenderSettings` et l'API C ; un réglage non traité par un client fait échouer un contrôle.

## Prompt de lancement (à coller dans une nouvelle session)

> /launch-plan 82-reglages-graphiques

## Règles communes

- Dépend du plan 81 (fumée et particules natives) : il doit être fusionné dans `campagne/clients-68-72` avant le prompt 01, qui fusionne cette branche ; les réglages de particules s'appuient sur son travail sans le refaire.
- Une seule montée de `RG_API_VERSION`, au prompt 01 : 21 (plan 81) → 22. « Préréglage » partout = rendu d'avant le plan, sauf la densité des particules en Bas et Moyen (table de l'hôte, `contrat-reglages.md`).
- Aucun essai en jeu par les agents (builds, scénarios, test d'automatisation seulement) ; l'utilisateur juge le rendu à la fin (prompt 07).
- Validation : exception au règlement de `AGENTS.md` ; chaque prompt itère sur ses `RG_ONLY` ; les deux scénarios « rendu : » restent rouges de 02 à 05 ; banc au prompt 06 (hôte) ; suite complète au prompt 07.
- Pas de fusion ni de push sans demande de l'utilisateur.

## Contrats figés

- [contrat-reglages.md](contrat-reglages.md) : énumération, choix, applicabilité, fichier, catalogue, launcher, API C.
- [contrat-godot.md](contrat-godot.md) : application par Godot, forme du `switch` exigée.
- [contrat-unreal.md](contrat-unreal.md) : application par Unreal (variables console), forme exigée, test d'automatisation.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Contrat, magasin et API C des réglages fins](prompt-01.md) — À faire
- [Prompt 02 — Garde-fou : catalogue par moteur et deux clients (en échec)](prompt-02.md) — À faire — dépend de 01
- [Prompt 03 — Catalogue par moteur et page « Graphismes » du launcher](prompt-03.md) — À faire — dépend de 02
- [Prompt 04 — Godot applique les réglages fins](prompt-04.md) — À faire — dépend de 02 — vague 1, parallélisable avec 05 — essai en jeu
- [Prompt 05 — Unreal applique les réglages fins](prompt-05.md) — À faire — dépend de 02 — vague 1, parallélisable avec 04 — essai en jeu
- [Prompt 06 — L'hôte applique les réglages de particules](prompt-06.md) — À faire — dépend de 02 — essai en jeu
- [Prompt 07 — Finalisation](prompt-07.md) — À faire — dépend de 03, 04, 05, 06
