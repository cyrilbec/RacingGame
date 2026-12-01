# Prompt 01 — Fiche de références sourcées

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-references.md](contrat-references.md).

- Objectif et périmètre : établir les bandes de référence réelles des trois voitures (classes `gt3` et `cup`) et les coder dans `CalibrationTargets`. Aucune modification de la physique ni des véhicules.
- Recherche (recherche web `standard`, `extended` seulement si une bande reste sans source) : pour chaque bande provisoire, chercher une source publique (chronos GTWC, WEC ou IMSA secs et mouillés de la même séance ou du même week-end ; pour la Cup, chronos Carrera Cup et Supercup et fiche technique Porsche de la 992 GT3 Cup ; BoP, fiches constructeur, publications sur le μ mouillé en fonction de la hauteur d'eau et de la vitesse, ISO 4138/7401 et ouvrages cités). Priorité aux bandes W : ce sont elles qui décident du modèle d'eau au prompt 09. Ne rien envoyer d'autre que des termes de recherche génériques.
- Règle : une bande ne change que si une source citée le justifie ; sans source, la valeur provisoire reste avec « est. ». Ne jamais resserrer une bande sur une estimation. Ne pas renommer d'identifiant ; on peut en ajouter.
- Fichiers à écrire :
  - `docs/calibration-references.md` (nouveau) : un tableau par groupe (sec par classe, véhicule, mouillé) avec Id, bande, source complète (titre, auteur ou organisme, date, URL), et une ligne par écart à la bande provisoire.
  - `src/RacingGame.Physics.Headless/CalibrationTargets.cs` (nouveau, format du contrat : `Band` avec `Group` et `Blocking`, `ClassOf`, `For`, `Informative` vide) : bandes finales, champ `Source` court (« WEC Imola 2024 », « est. »).
  - `contrat-references.md` du plan : bandes mises à jour (les prompts suivants le lisent).
- Fichiers de départ : `docs/vehicle-calibration.md` (sections « Exemple » ~l.137 et « Recalibration du grip » ~l.149 pour les chronos déjà relevés) ; `src/RacingGame.Client/vehicles/*/SPECIFICATIONS.md` (titres par grep ; Cup : « Pneus et calage »).
- Scénarios d'itération : aucun (le fichier n'est pas encore appelé) ; fin de prompt : compilation (`dotnet build src/RacingGame.Physics.Headless -c Release`, code de retour) puis headless complet (`AGENTS.md`).
- Critère de sortie : chaque bande du contrat a une source ou « est. » ; `CalibrationTargets.For` rend les bandes de la classe, du véhicule et W pour les trois dossiers ; Acquis : nombre de bandes `Blocking` / estimées (dont W), bandes modifiées.
