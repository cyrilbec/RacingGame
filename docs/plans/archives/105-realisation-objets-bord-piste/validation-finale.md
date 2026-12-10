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

## Vérification élargie et rendu

La phase headless de `verify-quick.ps1 -Client godot` a exécuté 607 contrôles en 424,7 s avec 27 échecs. Elle utilise des binaires construits avant les quatre corrections ci-dessus. L’exécution hors du bac à sable a aussi révélé deux omissions auparavant masquées par les restrictions sur Python et PowerShell. Le client de référence classe désormais le compteur d’objets et son export parmi les éléments du pilote visuel Godot. Le script de publication native attend le nouvel export. Le contrôle Python couvre 101 besoins sans élément non classé ni lecture invalide. Les 59 exports attendus correspondent aux déclarations C.

Le script ciblé `verify_trackside_geometry.gd` a confirmé les deux découpes et la pose initiale du panneau. Il compte 63 907 instances et 4 952 nœuds MultiMesh.

## Décision de clôture

Une nouvelle suite Release complète a exécuté 607 contrôles ; 25 échouent. Les contrôles dédiés aux barrières pneus et aux objets mobiles passent, ainsi que le rejeu à 60 et 144 images/s. La passe `verify-quick.ps1` a été interrompue à la demande de l'utilisateur alors qu'un processus Godot restait actif ; elle n'a pas de résultat complet. Les essais en jeu Sebring restent à faire selon [la fiche Sebring](essai-sebring.md).

À la demande de l'utilisateur, le plan est archivé sans attendre la fin de ces validations. Cette clôture ne signifie pas que les 25 contrôles en échec ni la passe `verify-quick.ps1` ont été validés.
