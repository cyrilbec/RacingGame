# Prompt 06 — Calibrage : scénarios de référence et table des cibles

Modèle : Haiku, thinking low

Contrats à lire : [contrat-types.md](contrat-types.md), [contrat-catalogue.md](contrat-catalogue.md).

1. Script `tools/surfaces/calibrate_offtrack.py` (indexé dans `tools/README.md`) : il lance les scénarios headless hors piste et n'affiche qu'un tableau surface × mesure (décélération, distance d'arrêt, g latéral, enfoncement) comparé aux cibles. Les vibreurs (sec et mouillé) et les facteurs pneu de la Porsche en font partie.
2. Ajuster `surfaces.json` dans les bornes des contrats si une cible n'est pas atteinte. Ne pas toucher au code physique : signaler à l'orchestrateur tout écart qui demande une modification de code.
3. Doc : tableau des cibles et des valeurs retenues dans `docs/PHYSICS.md`.
