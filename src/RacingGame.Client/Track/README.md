# Piste côté client

## Gomme visible

Lorsque la session possède un état de gomme, une surcouche transparente est construite en arrière-plan à partir des triangles physiques d'asphalte et de vibreur. Elle utilise les coordonnées de route et ne modifie pas les matériaux importés. Une image RG8 est actualisée au plus quatre fois par seconde depuis les instantanés publiés par la simulation ; les billes sont granulées et l'humidité réduit la rugosité de la gomme. La construction et les coordonnées de route peuvent être réutilisées pour une future couche d'eau.

## Traces de glisse

Les échantillons de session alimentent des rubans par roue, conservés dans 16 maillages recyclés de 2 048 segments. Le script `tools/verify_skidmarks.gd` contrôle les rubans synthétiques sur Imola et produit une capture. Essais en jeu restants : freinage roues bloquées, ABS, dérive et passage sur vibreur.
