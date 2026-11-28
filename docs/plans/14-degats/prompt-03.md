# Prompt 03 — Calibration Porsche

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-specs.md](contrat-specs.md).

- **Objectif** : seuils de la Porsche tels qu'un tour propre ne cause aucun dégât et qu'un choc franc en cause, ordres de grandeur justifiés.
- **Mesures**
  - Outil headless réutilisable (option `--damage-report` ou scénario dédié, voir `docs/regles-agents.md`, sections « Outils réutilisables » et « Sorties de diagnostic »).
  - Il affiche, pour un tour `LapDriver` (`Physics.Headless/LapDriver.cs`) sur chaque circuit livré (aujourd'hui `imola_2024` seul, vibreurs compris), le maximum par zone de l'énergie par événement, de l'impulsion de coin et de la charge normale des pneus.
  - Même mesure sur les chocs du prompt 02 et sur un atterrissage après un saut de vibreur.
- **Réglage** dans `vehicle.json`
  - Seuils élastiques et charges `bend*` / `slowLeak*` au moins 1,5 fois au-dessus du maximum d'un tour propre.
  - Écrasement à 60 km/h de face entre 0,2 et 0,45 m (ordre de grandeur des essais de choc publics, sources citées dans `docs/degats.md`).
- **Scénarios** (« Dégâts ») : un tour complet par circuit livré en `Full` donne `EventCount == 0` ; seuils figés dans le scénario avec leur justification.
- **Scénarios d'itération** : `RG_ONLY=Dégâts`.
- **Doc** : tableau des mesures et des seuils retenus dans `docs/degats.md`. Les valeurs du contrat ne sont pas modifiées : `vehicle.json` fait foi.
- **Sortie** : écart à une valeur initiale du contrat de plus d'un facteur 2 signalé dans le compte rendu.
