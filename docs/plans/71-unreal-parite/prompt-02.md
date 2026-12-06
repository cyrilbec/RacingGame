# Prompt 02 — L'hôte publie, Godot lit

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-publication.md](contrat-publication.md).

- Objectif : remplir chaque donnée du contrat (pilote, réglages de vue et de rétroviseurs, porte-clés si besoin, abri de pluie, surface des adversaires et dégâts si la session les calcule, télémétrie FFB, champs au sol) ; le client Godot lit `view.driver`, `view.view` et `camera_sheltered01` et supprime `ShelterUnderpasses` et le calcul du torse.
- Fichiers de départ : ceux de la colonne « Source » du contrat ; publieurs du plan 68 dans `src/RacingGame.Host/Presentation/` ; `GameHost.Tick.cs` ; `Exports.cs`.
- Ne pas modifier `FrontierePariteScenarios.cs` ni ses valeurs ; une valeur attendue fausse = `Bloqué (échec : …)`. Retirer de `PendingPlan71` chaque champ rempli, puis supprimer la table.
- Scénarios d'itération : `RG_ONLY=natif :|frontière|architecture` ; build du client Godot.
- Critère de sortie : tous verts, 0 octet par `Tick`. Essai en jeu à lister : Godot, mouvements de tête à 0 et 200 %, pluie coupée sous un passage couvert de Sebring.
