# Prompt 10 — Revue du diff

Modèle : Sonnet, thinking high

- **Objectif et périmètre** : relire `git diff main...HEAD` et corriger ce qui contredit les contrats. Sinon, le signaler.
- **Points à vérifier :**
  - Signes et repère des impulsions (ISO 8855) ; quantité de mouvement conservée ; `e` et `μ` lus, pas recopiés.
  - L'eau n'avance qu'une fois par pas ; adversaires toujours après le joueur, par indice croissant.
  - Instantané : chaque exclusion justifiée en commentaire et dans la liste du scénario ; 0 allocation.
  - Aucune allocation par pas ni par `Tick` ; tableaux dimensionnés à `MaxOpponents`.
  - Empreintes solo inchangées depuis `main`.
  - Client : rien que l'application de la vue.
- Scénarios du plan intouchables.
- **Scénarios d'itération** : `RG_ONLY=instantané|adversaires|collisions|frontière|Empreinte du solveur` ; fin de prompt : headless complet.
- **Critère de sortie** : écarts corrigés ou listés dans « Acquis » ; scénarios verts.
