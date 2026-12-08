# Prompt 05 — Godot : ciel et ombres qui évoluent

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vue-temps.md](contrat-vue-temps.md).

- Objectif : dans `Assembly/SkyDriver.cs` (client Godot), appliquer les pas publiés sans à-coup : lumière du soleil et de la lune, uniforme `rg_sun_direction`, étoiles, exposition ; radiance du ciel (`Sky.ProcessMode`) et sondes de reflets (`ReflectionProbes`, `RacingGameRoot.cs` ~l.376) recalculées à chaque pas si F+21 est actif, toutes les 30 s sinon.
- Transitions d'un pas à l'autre : interpolation sur 0,5 s de l'énergie et de l'exposition seulement, jamais de la direction des ombres (le pas suffit à les stabiliser).
- Allumage des phares et du circuit pendant la séance : bascules franches, déjà publiées par l'hôte.
- Scénarios : aucun ; compilation C#.
- Critère de sortie : compilation verte. Essai : Road Atlanta, 2026-06-21 19:30, ×60, jusqu'à 22:00 ; aucun saut d'ombre visible.
