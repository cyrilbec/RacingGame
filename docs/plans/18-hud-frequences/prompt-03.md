# Prompt 03 — HUD et touche

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif : panneau « Fréquences » dans `src/RacingGame.Client/Gameplay/MinimalHud.cs` : une ligne par composant « nom · mesuré / cible Hz », colorée selon `Health` ; physique et lots lus dans `RealtimeLoopMetrics` ; dernière ligne (retard de réveil max, lots abandonnés) si non nuls.
- Mise à jour 4 fois par seconde, `StringBuilder` réutilisé, aucune allocation par image ; masqué par défaut.
- Touche bascule : nouvelle action dans les contrôles existants (`ControlsHost`), sans réutiliser une touche déjà liée ; la documenter là où les touches sont listées.
- `ForceFeedbackPanel` garde son détail texte, sans duplication.
- Scénario « Fréquences : HUD » sans Godot : le formateur (classe pure) produit les lignes attendues pour des instantanés fixes, y compris cible 0 et Bad.
- Rendu et touche : contrôle en jeu, à lister dans les essais restants.
- Scénarios d'itération : `RG_ONLY=Fréquences` ; fin de prompt : headless complet.
