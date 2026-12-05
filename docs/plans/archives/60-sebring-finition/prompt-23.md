# Prompt 23 — Paysage : sous-bois et horizon

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-budget.md](contrat-budget.md), [contrat-materiaux.md](contrat-materiaux.md).

- Objectif : bosquets de palmiers nains et buissons autour des arbres et le long des clôtures ; pins en lisière ; anneau d'arbres lointain (imposteurs) fermant l'horizon ; variations de teinte du sol vues d'avion.
- Générateur déterministe `tools/content/trackside/place_undergrowth.py` qui ajoute des entrées à `content/stages/sebring/vegetation.json` sans modifier les 3 099 arbres existants ; format : `content/stages/README.md#arbres-3d`.
- Rien à moins de `clearanceM` derrière le premier obstacle, rien sur surface en dur.
- Contrôles : `verify-vegetation.ps1` (couloir libre) ; mêmes octets en deux passes ; vues `horizon`, `aerien`, `tour*`.
- Critère de sortie : planche `sf-p23` ; instances par essence et `gpu_ms` dans « Acquis ».
