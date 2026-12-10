# Validation finale de Sebring

## Suite headless

La commande `dotnet run --project src/RacingGame.Physics.Headless -c Release -- --vehicles content/vehicles` a exécuté 607 contrôles. 577 ont réussi et 30 ont échoué. Les scénarios des barrières, des mobiles et du rejeu à 60 et 144 images/s ont réussi.

Quatre échecs introduits par l’intégration ont été corrigés. Le scénario API C attend désormais la version 24. Le témoin de composition installe les mêmes objets que la session composée. Le contrôle de frontière reconnaît les liaisons visuelles JSON fournies par le contrat hôte, et l’export utilisé par Godot a été retiré de sa liste de dérogations. Les quatre scénarios passent lors du contrôle ciblé en Debug.

Les 26 autres intitulés d’échec correspondent à la référence documentée lors de la comparaison du plan 104. Les messages qui incluent une taille de fichier ou de structure changent avec les ajouts du pilote. Le générateur confirme que l’en-tête C suit la structure actuelle du contrat.

| Échecs déjà présents dans la référence | Nombre |
|---|---:|
| Surfaces, adhérence de la gomme, adhérence mouillée, pneus pluie | 4 |
| Calibrage mouillé de la GT3 R et de la Cup en slicks et pneus pluie | 3 |
| Mode photo, taille de FrameView, taille de RacingGameRoot.cs | 3 |
| Catalogue des options, requête de session | 2 |
| Champs lus par Godot, champs lus par Unreal, équivalence hôte | 3 |
| Dégâts des roues, émissions en burnout, instantané du solveur | 3 |
| ABS ressenti de la GT3 R et modulateurs Mercedes et Cup | 3 |
| Manifeste d’autobloquant, couverture du client de référence | 2 |
| Liaison C et API du client de référence | 2 |
| Garde-fous de compilation | 1 |

Les contrôles `check_plans.py` et `check_docs.py` ont réussi avec respectivement 1 et 20 avertissements déjà présents. Le pilote reste à essayer en jeu selon [la fiche Sebring](essai-sebring.md).
