# Prompt 06 — Unreal : ciel et ombres qui évoluent

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-vue-temps.md](contrat-vue-temps.md).

- Objectif : dans `Source/RacingGame/RacingSky.cpp` (client Unreal), appliquer les pas : rotation du soleil et de la lune, exposition, étoiles ; `SkyLight` en capture temps réel si F+21 est actif (`bRealTimeCapture`), recapture toutes les 30 s sinon ; cache des ombres virtuelles invalidé seulement à chaque pas (pas de mouvement entre deux pas).
- Transitions : interpolation de 0,5 s de l'intensité et de l'exposition, jamais de la direction.
- Scénarios : aucun ; compilation Unreal, `./tools/unreal/prepare.ps1`.
- Critère de sortie : compilation verte, `prepare.ps1` propre. Essai : le même que le prompt 05.
