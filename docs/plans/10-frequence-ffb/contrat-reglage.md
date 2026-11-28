# Contrat — réglage et interface

Lu par le prompt 04.

- `SimulationConfiguration.LoadForceFeedbackRate()` et `Save(ForceFeedbackRate)` :
  - section `[force_feedback]`, clé `frequency_hz` (entier), défaut 1 000 ;
  - une valeur invalide déclenche `GD.PushWarning` et revient au défaut ;
  - la sauvegarde conserve les autres clés du fichier.
- `ControlsHost.ForceFeedbackRate` et `SetForceFeedbackRate(int hz)`, sur le modèle de `SetSimulationRate`.
- `OptionButton` `ForceFeedbackFrequency`, sous `SimulationFrequency` dans Réglages du volant. Choix : « 360 Hz », « 500 Hz », « 1 000 Hz (défaut) ».
- Libellé : fréquence enregistrée et redémarrage nécessaire. Si la physique borne la fréquence, le libellé l'indique, par exemple « 1 000 Hz demandés, 400 Hz effectifs avec la physique à 400 Hz ».
- Sélecteur de la physique : 2 000 Hz est marqué « (défaut) ». Son texte décrit 2 000 Hz (pas de 0,5 ms, 2 pas par échéance de 1 ms) et ne dit plus que le FFB suit la physique.
