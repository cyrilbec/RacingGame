# Prompt 04 — Client : lectures de l'image et de la session

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-besoins.md](contrat-besoins.md), [contrat-regles.md](contrat-regles.md).

- Objectif : dans `rg_reference_client.py`, évaluer les besoins de sources `frame`, `session_info`, `vehicle_visual` et `export` (`rg_session_resolve`, `rg_host_render_quality`, `rg_host_render_effects`, `rg_host_display_mode`, `rg_api_version`, `rg_frame_view_size`, `rg_last_error`). Moteur d'évaluation générique : résoudre un chemin pointé dans une structure ctypes (tableaux `[i]` et `[*]`, texte UTF-8 des `rg_utf8_text*`), accumuler par image ce que demandent les contrôles (`fini`, `non_nul`, `variable`, `borne`, `present`, `texte`, `appel`), rapporter `ok`, `absent` avec le détail (chemin, dernière valeur). Un besoin est évalué seulement sur sa `partie` (ici `sec`).
- Aucune règle dans le client : il lit des champs, jamais de somme ni de seuil. Aucun nom de matériau. Aucun fichier ouvert (rapport `fichiers_ouverts` vide).
- Compléter la partie : `rg_host_session_info` et `rg_host_vehicle_visual` (joueur et adversaires) lus une fois après `rg_host_start`.
- Fichiers de départ : `tools/reference_client/rg_reference_client.py` (squelette du prompt 03), `besoins.json`, `rg_binding.py`.
- Ne pas modifier `besoins.json` sauf pour corriger un chemin qui ne se résout pas (le scénario « couverture des vues » le détecte) ; ne pas modifier `ReferenceClientScenarios.cs` ni ses seuils.
- Scénarios d'itération : `RG_ONLY=client de référence : couverture|client de référence : liaison`, et lancer le client à la main pour lire le rapport (chiffres seulement). Critère de sortie : les besoins `frame`, `session_info`, `vehicle_visual` et `export` de la partie `sec` sont `ok` ou `absent` avec un détail exploitable ; le nombre de `absent` est donné au compte rendu ; scénarios cités verts ; commit.
