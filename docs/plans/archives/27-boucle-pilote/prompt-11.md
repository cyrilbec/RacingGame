# Prompt 11 — Revue du diff

Modèle : Sonnet, thinking high

- **Objectif et périmètre** : relire `git diff main...HEAD` et corriger ce qui contredit les contrats du plan. Sinon, le signaler.
- **Points à vérifier :**
  - Signe du volant : positif à gauche (`DrivingControlFrame.cs:12`). L'axe rapide est égal au bit à la valeur de l'image.
  - Génération et âge contrôlés avant toute substitution. Le frein à main n'est jamais pris du canal rapide.
  - Aucun verrou nouveau ; un seul écrivain par `TripleBuffer` ; aucune allocation sur le worker, le thread de simulation ou dans `GetCommand`.
  - Chien de garde FFB intact : couple nul quand l'échantillon a plus de 35 ms ; `SimulationFaultException` sans effet sur le traitement.
  - Empreintes du solveur inchangées depuis `main` ; `solverRevision` vaut 1.
  - Enregistreur : aucun `new` sur le thread de simulation ; les blocs sont rendus à la réserve après écriture.
- Scénarios du plan intouchables (valeurs et seuils).
- **Scénarios d'itération** : `RG_ONLY=boucle pilote|axes rapides|défaut de simulation|enregistrement|temps réel :|révision du solveur` ; fin de prompt : headless complet.
- **Critère de sortie** : écarts corrigés ou listés dans « Acquis » ; scénarios verts.
