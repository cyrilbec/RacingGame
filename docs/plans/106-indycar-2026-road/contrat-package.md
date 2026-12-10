# Contrat package IndyCar 2026 Road

Destination `content/vehicles/indycar_2026_road/` (changer uniquement si collision prouvee). Mod source en lecture seule.

- Livrer vehicle.json, SPECIFICATIONS.md, model.tscn, GLB et reglages import Godot. Ne pas livrer KN5, data.acd, executable ou sources mod. Audio seulement avec droits, format, attribution et evenements verifies.
- Repere avant -Z, haut +Y, droite +X. Quatre groupes de roues distincts et animables, ressources autonomes, textures/UV/echelle verifiees.
- Suivre vehicle.schema.json et README vehicules. Pas de logique C# si donnees suffisent.
- Pour chaque categorie physique, noter valeur source, unite, conversion et statut. Fiche : variante, provenance/licence, normalisation, mesures, noeuds, hypotheses, absences et controles.
- Reutiliser options declaratives et gabarit ecran existant. Aucun nouveau gabarit, code ou dependance client sans lacune d'architecture prouvee ; alors bloquer et rapporter.
- Respecter decouverte Godot et import Unreal existants ; aucun client ne lit la physique, aucun chargement natif ajoute.
- Controles : --check-vehicle indycar_2026_road, schema, scenarios, Godot import/preview et roues ; Unreal pipeline existant si disponible.
- Ne pas elargir les seuils. Final : validations selon AGENTS.md une fois, resultats reels, echecs preexistants et essais en jeu restants.

