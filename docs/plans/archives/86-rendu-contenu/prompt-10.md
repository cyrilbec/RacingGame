# Prompt 10 — Mesure des coûts

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-reglages.md](contrat-reglages.md).

- Objectif : coût GPU de chaque réglage du plan en Unreal. Aucun changement de code ni de préréglage.
- Méthode : `tools/unreal/capture-track-render.ps1 -Quality Haut -State sec` puis `-Quality Ultra`, première vue, Imola ; pour chaque réglage, choix le plus bas puis choix du préréglage (champ `settings` de `render-settings.json` du dossier utilisateur Unreal, restauré à la fin), deux passages par configuration ; `gpu_ms` de `gpu.txt` ; coût = moyenne(préréglage) − moyenne(plus bas). Mémoire des textures : `stat streaming` n'est pas requis ; noter seulement si le journal signale un dépassement de la réserve de textures.
- Exclusif : machine.
- Sortie : section « Contenu (plan 86) » de `docs/rendu-unreal-couts.md` (créer le fichier s'il n'existe pas, avec le même en-tête que celui décrit au prompt 10 du plan 85 : réglage, Haut (ms), Ultra (ms), écart entre passages ; mesure propre à la machine) ; lien depuis le README du client Unreal s'il manque.
- Scénarios d'itération : aucun.
- Critère de sortie : une ligne par réglage déclaré ; `render-settings.json` restauré.
