# Prompt 10 — Mesure des coûts

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : coût GPU de chaque réglage du plan en Unreal, pour que l'utilisateur règle Haut sur données. Aucun changement de code ni de préréglage.
- Méthode : `tools/unreal/capture-track-render.ps1 -Quality Haut -State sec` puis `-Quality Ultra`, une vue (la première), Imola ; pour chaque réglage, passage au choix le plus bas puis au choix du préréglage (par `render-settings.json` du dossier utilisateur Unreal, champ `settings`, restauré à la fin), deux passages par configuration ; `gpu_ms` de `gpu.txt`. Coût = moyenne(préréglage) − moyenne(plus bas). Résolution : celle du script (noter laquelle).
- Exclusif : machine (rien d'autre ne tourne ; une mesure sous charge se rejoue seule).
- Sortie : tableau « réglage, Haut (ms), Ultra (ms), écart entre passages » dans `docs/rendu-unreal-couts.md` (nouveau, lié depuis le README du client Unreal, paragraphe « Effets graphiques ») ; indiquer que la mesure est propre à la machine.
- Scénarios d'itération : aucun.
- Critère de sortie : une ligne par réglage déclaré ; écart entre passages noté ; `render-settings.json` restauré.
