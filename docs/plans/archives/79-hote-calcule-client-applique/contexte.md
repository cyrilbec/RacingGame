# Contexte — plan 79 « hote-calcule-client-applique »

Jamais lu par un prompt.

## Fiche de cadrage

- Symptôme : `IPresentationServices` donne au seul client Godot une vingtaine de calculs de l'hôte (dynamique du porte-clés, du pilote, du filet, eau du pare-brise, voyants, mesure des pneus, ancres de caméra, sillage, aspect météo, bas-côtés, herbe) ; Unreal en a recopié une partie en C++ (`RacingCarSoftParts.cpp`, `RacingCarTires.cpp`, table jumelle de `RacingDashboardScreen.h`). Godot garde aussi des menus (options, catalogues, réglages, rejeux) qu'Unreal n'a pas. Les deux moteurs ne passent donc pas par la même interface.
- Réussi si : `IPresentationServices` et les services de menu ont disparu du contrat des clients ; chaque résultat est publié par l'hôte (`FrameView`, tampons, description) et lu par les deux moteurs ; plus aucune règle recopiée dans Unreal ; dettes `[plan 79-…]` vides ; parité G3 complète sur le contrat des clients. Essai en jeu (fin de campagne) : porte-clés, pilote, filet, pare-brise sous la pluie, voyants, rétroviseurs, sillage, herbe identiques sous Godot et Unreal.
- Priorité : règle d'architecture > durée.
- Hors périmètre : matériaux de spéciale (plan 80) ; launcher au-delà du choix de rejeu.

## Décisions de l'utilisateur (6 décembre 2026)

- Présentation : « l'hôte calcule, le client applique ».
- Menus : supprimés des moteurs ; le launcher est le seul menu.
- Pas d'exception.

## Décisions de conception

- Conversion de repère (`ToGodotPosition`, `ToIsoPosition`, `ToGodotRotation`, `ToEngineDirection`) : c'est l'application du résultat au moteur, pas une règle de jeu ; elle passe dans Godot (`CoordinateConverter`), comme Unreal la fait déjà chez lui.
- Les mesures sur le modèle (pneus, caisse, pare-brise, balais) : le client envoie des échantillons bruts par commande, l'hôte calcule ; même commande pour les deux moteurs (Unreal le fait déjà pour la caisse et le pare-brise).
- Réglages en course : déjà communs par les actions de contrôle de l'hôte ; seul `SetMirror` (Godot) devient une action.
- Rejeux : choisis par le launcher (`SessionStart.ReplayPath`) ; verdict de compatibilité calculé par l'hôte à la création de la partie.
- Version : une seule montée, `RG_API_VERSION` 19 et `FrameView.CurrentVersion` 15, au prompt 02.

## Pré-mortem

- Publication fausse sans que personne ne le voie (Godot non testé en jeu pendant la campagne) → scénarios d'équivalence du prompt 02 : valeur publiée = résultat de l'ancienne fonction, relevé avant suppression.
- Allocation par `Tick` réintroduite → scénarios 0 octet existants, banc au prompt 11.
- Port Unreal laissé en place à côté de la valeur publiée → scénario « Unreal sans port » (jetons interdits).
