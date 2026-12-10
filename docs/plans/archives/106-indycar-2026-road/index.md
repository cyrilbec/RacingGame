# IndyCar 2026 Road
Orchestrateur : Haiku, thinking medium

Lancement : `/launch-plan 106-indycar-2026-road`. Pour le budget demande, agents Luna, effort Medium (y compris finalisation). Les noms de modele restent compatibles avec check_plans.py.

## Regles communes

- Travailler dans `E:\Projets\RacingGame-plan-106`, branche feature/indycar-2026-road ; source du mod en lecture seule.
- Lire seulement index, prompt et contrat cite. Pas de sous-delegation.
- Rapporter les blocages avec preuve, poursuivre les elements independants.
- Prompts intermediaires : scenarios cibles RG_ONLY. Final : controles selon AGENTS.md.

## Contrats

- [contrat-package.md](contrat-package.md) : format, livrables et criteres.

## Acquis

- Prompt 01 : `content/vehicles/indycar_2026_road/assets/model.glb` (2,045 × 1,173 × 5,232 m), 4 groupes de roues distincts; `import_ac_car.py` omet `DriverEye` si `data/car.ini` manque; données source en `data.acd`; valeurs UI source (à vérifier) : 767 bhp, 549 Nm, 781 kg, 300 km/h, ~2,8 s.

- Prompt 02 : `content/vehicles/indycar_2026_road/vehicle.json`; géométrie GLB mesurée : empattement 3,029 m, voies 1,676/1,587 m, rayons 0,327/0,357 m; couple FFB estimatif 17,4 N·m au contrat générique; hybride et données physiques détaillées restent non modélisés car `data.acd` n’est pas extrait.
- Prompt 03 : `model.tscn` avec pivots, œil, volant, écran générique et barre 5 LED; banque IndyCar (19 événements) avec banques maîtres partagées. Déformation des pneus désactivée : largeur arrière mesurée 0,418 m hors plage du vérificateur.
- Prompt 04 : contrôle isolé Godot des 4 pivots (13/13/14/14 maillages) et des chemins cockpit; `tools/unreal/prepare.ps1` réussi avec UE 5.8, 4 voitures et 4 circuits importés, dont IndyCar. Preview Godot complète indisponible : build client préexistant en erreur.
- Prompt 05 : fiche de spécifications finalisée et essai en jeu décrit. Clôture et archivage demandés par l’utilisateur sans nouvelle validation; échecs précédents consignés dans `content/vehicles/indycar_2026_road/SPECIFICATIONS.md`.
## Prompts

- [Prompt 01 — Auditer et convertir le mod](prompt-01.md) — Fait
- [Prompt 02 — Calibrer et declarer la physique](prompt-02.md) — Fait — depend de 01
- [Prompt 03 — Integrer modele, cockpit et son](prompt-03.md) — Fait — depend de 01, 02
- [Prompt 04 — Verifier l'integration](prompt-04.md) — Fait — depend de 02, 03
- [Prompt 05 — Finaliser et valider](prompt-05.md) — Fait — clôture documentaire à la demande de l’utilisateur, sans validation finale; depend de 01, 02, 03, 04

