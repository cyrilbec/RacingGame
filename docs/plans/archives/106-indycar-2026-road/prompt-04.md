# Prompt 04 — Verifier l'integration
Modèle : Haiku, thinking medium

Contrats à lire : [contrat-package.md](contrat-package.md).

Revue bornee du diff et package. Verifie ressources, nom unique, decouverte automatique, roues animables, unites coherentes avec la fiche et absence propre du son si necessaire. Corrige seulement un defaut localise demontre ; pas de refactor ni changement de seuil.

Execute controles cibles : chargement headless, schema, scenarios, import/preview Godot avec roues et vues. Si Unreal est configure, execute preparation/import existant ; pas de chemin specifique au vehicule. Identifie les echecs preexistants ou signale-les sans correction etrangere. Rapporte les controles indisponibles.

Apres corrections, check_plans et commit explicite si diff, aucun commit vide. Pas de validation globale.

