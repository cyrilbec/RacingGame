# Prompt 04 — Options et interface

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-ffb.md](contrat-ffb.md), [contrat-reglage.md](contrat-reglage.md).

- Implémenter le contrat « Réglage et interface » en reprenant exactement le modèle de l'option `SimulationFrequency`. Transmettre `ForceFeedbackRate` à `new ForceFeedbackRuntime` dans `ControlsHost._Ready`.
- Compléter [verify_ffb_ui.gd](../../../tools/verify_ffb_ui.gd) :
  - les sélecteurs `SimulationFrequency` et `ForceFeedbackFrequency` existent ;
  - sans fichier de configuration, 2 000 Hz et 1 000 Hz sont sélectionnés ;
  - un choix FFB écrit `[force_feedback] frequency_hz` sans effacer `[simulation]`.
- Docs : section « Configurer et essayer sous Windows » de `docs/force-feedback.md`, et `README.md` si sa section des options cite la fréquence de la physique.
