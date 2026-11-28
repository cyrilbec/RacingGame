# Piste côté client

## Gomme visible

Lorsque la session possède un état de gomme, une surcouche transparente est construite en arrière-plan à partir des triangles physiques d'asphalte et de vibreur. Elle utilise les coordonnées de route et ne modifie pas les matériaux importés. Une texture RGB est actualisée au plus quatre fois par seconde depuis les instantanés publiés par la simulation : gomme, billes, puis débris. La gomme s'assombrit et devient plus lisse quand elle est humide ; les billes apparaissent en grains clairs, tandis que les débris forment un dépôt granuleux brun-gris, opaque à 70 % de leur niveau et très rugueux. L'instantané conserve le canal RG8 gomme/billes existant et publie les débris dans un tableau parallèle, absent des anciens lecteurs étant traité comme nul. Essai en jeu restant : sortie dans l'herbe puis retour en piste, pour vérifier la trace de dépôt.

## Traces de glisse

Les échantillons de session alimentent des rubans par roue, conservés dans 16 maillages recyclés de 2 048 segments. Le script `tools/verify_skidmarks.gd` contrôle les rubans synthétiques sur Imola et produit une capture. Essais en jeu restants : freinage roues bloquées, ABS, dérive et passage sur vibreur.
