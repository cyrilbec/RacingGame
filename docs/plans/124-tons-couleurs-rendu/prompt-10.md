# Prompt 10 — Finalisation

Modèle : Haiku, thinking low

Contrats à lire : [contrat-mesure.md](contrat-mesure.md).

- Objectif et périmètre : mesure finale, non-régression sous la pluie, documentation, contrôles ciblés du chantier, archivage. Aucune fonctionnalité nouvelle, aucune valeur de contenu retouchée ; une correction de code délicate est confiée à un sous-agent `sonnet`.
- Fichiers de départ : `tools/look/render_compare.py` ; `tools/look/render_reference.json` ; `content/stages/README.md` (section `materials_look.json`) ; `src/clients/RacingGame.Client.Godot/Track/README.md` ; `src/clients/RacingGame.Client.Unreal/README.md` ; `docs/plans/etudes/cadrage-realisme-rendu-circuits.md` ; `docs/plans/README.md` (« Fin de prompt et fin de plan »). Le sous-agent ne cherche rien d'autre.
- Mesure finale : pour chaque circuit, capture `p124-final-<circuit>` sous Unreal puis sous Godot, et `compare` des deux clients, sorties dans `captures/p124/final-<client>-<circuit>.txt`. Recopier dans le compte rendu la ligne `RESULTAT` des huit tableaux et toute ligne `ECHEC`.
- Pluie : capture `p124-pluie-<circuit>` (Unreal `-State pluie`, Godot `-State mouille`), commande `stats` sur chaque dossier : `noir` et `brule` de la ligne `MOYENNE` ≤ 0,5, sinon le signaler ; planches par `sheet` dans `captures/p124/` pour l'utilisateur.
- Coût GPU : `gpu_ms` moyen de Sebring en Haut sous Unreal (`gpu.txt` de `p124-final-sebring`) moins la référence d'« Acquis » ≤ 1,0 ms, sinon le signaler.
- Documentation : les deux README des clients décrivent les matrices de couleur (où elles s'appliquent) et, pour Unreal, les intensités de frange `0 ; 0,2 ; 0,5` ; `content/stages/README.md` est à jour des clés ; la ligne « Statut » de la fiche de cadrage reçoit le suffixe « ; tranche 1 faite (plan 124) ».
- Scénarios d'itération : `RG_ONLY="matrices de couleur|réglages d'image|couverture du contrat|description de scène|équivalence scène de piste|formules en double|sans règle|constantes de présentation|aucun client ne cite|client Godot sans fichier de contenu|réglages traités par les deux clients|architecture"` ; `python -I tools/look/test_render_compare.py` ; `python -I tools/check_docs.py` ; `python -I tools/check_plans.py`.
- Essais en jeu à remettre à l'utilisateur, avant fusion : chaque circuit par beau temps dans les deux clients face à ses photos (chaussée, béton, herbe, feuillage, ciel) ; nuit et vue du cockpit sur un circuit ; grillages et panneaux à l'arrêt sous Unreal, effets d'objectif « Discrets » (plus de frange visible).
- Critère de sortie : contrôles ci-dessus passés (échecs préexistants du contrat admis) ; huit lignes `RESULTAT` rapportées ; tous les prompts `Fait` ; archivage selon `docs/plans/README.md`. Un `ECHEC` de mesure ou un dépassement GPU n'est pas corrigé ici : `Bloqué (échec : …)`.
