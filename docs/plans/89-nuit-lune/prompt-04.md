# Prompt 04 — Feux des trois voitures

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-feux-voitures.md](contrat-feux-voitures.md).

- Objectif : bloc `lamps` dans `content/vehicles/{porsche_992_gt3_cup,2024_porsche_992_gt3_r,mercedes_amg_gt3}/vehicle.json` et dans `content/vehicles/vehicle.schema.json`.
- Fichiers de départ : `content/vehicles/README.md` (l.9, l.258-270), `SPECIFICATIONS.md` de chaque voiture (GT3 R l.30 et l.119, AMG l.43, Cup l.48), `model.tscn` de chaque voiture (ancres), champ `lampLens` existant (l.14 de `vehicle.json` de la GT3 R et de la Cup).
- Rôle des phares de la GT3 R « non confirmé » (l.119) : trancher d'après le modèle (lentilles avant) et l'écrire dans `SPECIFICATIONS.md`. Feu de pluie : ancre arrière centrale si elle existe, sinon bloc `rain` omis.
- Sockets Unreal : vérifier que `tools/unreal/import_content.py` exporte les ancres ; sinon l'ajouter (fonction d'export des ancres existante).
- Scénarios : contrôle de schéma des véhicules (`RG_ONLY=véhicule|schéma`, ou `./tools/rg-only-from-diff.ps1`).
- Critère de sortie : trois blocs valides, ancres présentes dans les deux moteurs.
