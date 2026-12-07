# Prompt 02 — Vues vides, versions et scénarios (en échec)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-champs.md](contrat-champs.md).

- Objectif : déclarer tous les champs et commandes de contrat-champs.md (contrat, `FrameView*`, `rg_frame_view.h` régénéré, `rg_host.h`, exports vides qui rendent une erreur « non implémenté »), `RG_API_VERSION` 19, `FrameView.CurrentVersion` 15 ; écrire les scénarios :
  - « l'hôte calcule : équivalence » : valeur publiée = valeur de référence du contrat (tolérances écrites dans le scénario, pas d'égalité au bit sur les flottants intégrés) ;
  - « l'hôte calcule : Godot » : aucune source Godot ne cite un membre de `IPresentationServices` ni un service de menu ;
  - « l'hôte calcule : Unreal sans port » : jetons interdits dans `src/clients/RacingGame.Client.Unreal/Source` (intégration du pendule, du pilote, du filet, mesure de pneu, table de signaux, sélection du sillage ; liste exacte dans le scénario).
- Les scénarios échouent : attendu. Ne pas les modifier ensuite (un seuil faux = `Bloqué (échec : …)`).
- Scénarios d'itération : `RG_ONLY=l'hôte calcule|host frameview|en-tête|garde-fous` ; build de la solution et `tools/unreal/build.ps1`.
- Critère de sortie : solution et Unreal construits ; nouveaux scénarios rouges pour la bonne raison ; anciens verts, sauf quatre rouges transitoires jusqu'au prompt 09, sans les modifier : « frontière : champs consommés » (Godot et Unreal : champs déclarés, pas encore écrits ni lus) et « client de référence » API seule et besoins couverts (`rg_host_grass_chunk` pas encore implémenté).
