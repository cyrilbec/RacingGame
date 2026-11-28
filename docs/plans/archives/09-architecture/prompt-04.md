# Prompt 04 — Groupe motopropulseur : moteur, boîte, transmission

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-composants.md](contrat-composants.md).

Extraire `Engine`, `Shifting` et `Drivetrain` dans un composant `PowertrainModel` qui englobe `_engineDynamics` et `_engineLimiter`. États partagés aujourd'hui (`_engagedGear`, `_shiftTargetGear`, `_shiftPhase`, `_engineRunning`, `_previousWheelDriveTorques`) : internes au composant, exposés en lecture au cœur et à `Systems`. Les vitesses angulaires des roues et l'inertie (`_wheelAngularSpeed`, `_wheelInertiaKgM2`) restent au cœur et sont passées en paramètre. Si l'extraction en un seul composant dépasse environ 500 lignes, séparer la boîte (`GearboxModel`) du moteur.
