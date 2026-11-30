# Contrat — inventaire du mod

Lu par les prompts 05, 07, 08. Rempli par le prompt 01 (sections ci-dessous, sans changer leurs titres) ; les prompts suivants le lisent au lieu d'ouvrir les binaires.

Outil : `tools/assetto_corsa/ac_car_inventory.py <dossier_mod>` (lecture seule, sortie Markdown sur la sortie standard).

## Nœuds utiles

À remplir : nom, parent, position (repère AC, m), nombre de triangles, matériau, pour les nœuds dont le nom contient `WHEEL`, `SUSP`, `DISC`, `CALIPER`, `TYRE`, `TIRE`, `RIM`, `STEER`, `WIPER`, `MIRROR`, `DISPLAY`, `SCREEN`, `LCD`, `LED`, `RPM`, `LIGHT`, `BRAKE`, `BELT`, `NET`, `GLASS`, `WINDSCREEN`, `COCKPIT`, `SHIFT`, `PADDLE`.

## Nœuds animés

À remplir : pour chaque `animations/*.ksanim`, les nœuds qu'il cible (format ksanim : nombre de nœuds, puis nom et images ; ne décoder que les noms).

## LED et écran

À remplir : `[LED_*]` et autres sections de `data/digital_instruments.ini` (nom du nœud, régime d'allumage, couleur) ; nœud et matériau supposés de l'écran ; boîte UV du maillage d'écran (min, max).

## Textures et skins

À remplir : nombre de textures du kn5, taille totale, dix plus grandes (nom, dimensions) ; dossiers de `skins/`.

## Son

À remplir : chemins d'événements `/cars/bny_porsche_992_gt3_cup/*` de `sfx/GUIDs.txt` avec leur GUID ; paramètres de chaque événement donnés par `tools/fmod_bank_inspect` sur `sfx/bny_porsche_992_gt3_cup.bank`.
