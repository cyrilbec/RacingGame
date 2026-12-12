# Échantillons de choc de carrosserie

Couche « froissement » des chocs `Body`, jouée par l'hôte en plus de la synthèse (à demi-niveau). Dossier lu par l'hôte seul (aucune jonction client). Manifeste : `impacts.json`. Fichier absent : ignoré, un message de journal ; manifeste absent : couche désactivée.

## Format exigé

- WAV PCM 16/24 bits ou OGG, mono, 44,1 ou 48 kHz, 2 s au plus, crête -1 dBFS, sans silence de tête (> 5 ms).
- Paliers : `light` (Strength < 0,35), `medium` (0,35 à 0,7), `heavy` (>= 0,7) ; palier absent : le plus proche. `building`, `grandstand` et `none` utilisent `concrete`. `body` : medium et heavy seulement.

## Fichiers présents

Issus de `common.bank` d'Assetto Corsa (Kunos) : usage personnel, **à remplacer par des sons sous licence libre avant toute distribution**. Les `.wav` ne sont pas versionnés (dépôt public) : après un clone, les régénérer avec `tools/content/import_ac_sounds.py`.

`concrete_*` sert aussi à `armco`. `tyres`, `fence` et `ground` n'ont pas d'échantillon : synthèse seule.
