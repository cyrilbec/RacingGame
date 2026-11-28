# Prompt 04 — Retour de force et audio par surface

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-types.md](contrat-types.md).

1. Retour de force (`docs/force-feedback.md`, code FFB) :
   - Texture granuleuse proportionnelle à `Roughness`, à la vitesse et à l'enfoncement, avec une longueur d'onde issue du catalogue.
   - Allègement de la direction sur l'herbe, venant de la faible chasse pneumatique du profil.
   - À-coups latéraux du bulldozing sur le gravier.
   - Pas de nouvel effet « en conserve » : tout dérive des forces physiques ou de la rugosité. Respecter la cible DD (Moza R12 V2, 4 kHz).
   - Supprimer les estimations mouillé, boue, neige et glace devenues sans objet (doc l. 207).
2. Audio (`AudioRuntime.cs`, `AudioContracts.cs`) : roulement de l'herbe, crépitement du gravier, souffle du sable, frottement de la caisse quand le fond plat touche (`ChassisFriction` actif). Réutiliser les bus et événements existants avant d'en créer.
3. Scénarios : étendre `FfbPhysicsScenarios`/`AudioScenarios` ou créer `OffTrackFfbScenarios.cs` (texture nulle sur l'asphalte, croissante avec la vitesse sur le gravier, couple d'auto-alignement plus faible sur l'herbe à angle égal).
4. Essais matériels à signaler dans le compte rendu, sans pouvoir les faire soi-même.
