# Prompt 07 — Son

Modèle : Haiku, thinking low

Contrats à lire : [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : la Cup joue la banque FMOD de son mod.
- Fichiers de départ : bloc `audio` de `vehicles/2024_porsche_992_gt3_r/vehicle.json` (~l.457-498, modèle à suivre), section « Son » de `contrat-inventaire.md`, `src/RacingGame.Host/StudioBankLocator.cs` (~l.10-37).
- Copier `ac_cars/bny_porsche_992_gt3_cup/sfx/bny_porsche_992_gt3_cup.bank` dans `vehicles/porsche_992_gt3_cup/audio/`, et `Master.bank`, `Master.strings.bank` depuis `2024_porsche_992_gt3_r/audio/`.
- Bloc `audio` : `bank`, `studioMasterBanks`, `studioCabinVibrationGain`, `cabinVibration`, `wipers` repris de la GT3 R ; `studioEvents` : chaque rôle reçoit le GUID de l'événement du mod de même nom : `engineExt` ← `engine_ext`, `engineInt` ← `engine_int`, `limiter` ← `limiter`, `gearExt` ← `gear_ext`, `gearInt` ← `gear_int`, `backfireExt` ← `backfire_ext`, `backfireInt` ← `backfire_int`, `transmission` ← `transmission_ext` si le rôle de la GT3 R pointe sur l'extérieur, sinon `transmission`, `skidExt` ← `skid_ext`, `skidInt` ← `skid_int`, `wind` ← `wind`.
- Paramètres : si l'inventaire montre qu'un événement moteur n'a pas `rpms` ou `throttle` (noms par défaut, `AudioContracts.cs` ~l.35-48), renseigner `studioParameters` avec les noms du mod.
- Scénarios d'itération : `RG_ONLY="contrat|audio"` ; fin de prompt : headless complet.
- Critère de sortie : schéma valide ; contrat de package vert ; les 11 rôles résolus (aucun GUID absent de `GUIDs.txt`).
