namespace RacingGame.Host;

/// <summary>
/// Constantes de la scène statique et du souffle que le client lit sans appeler l'hôte (mêmes valeurs que la description du cœur ;
/// le scénario « contrat d'hôte : constantes de scène » les compare à <c>SceneRules</c> et <c>WakeSelector</c>).
/// </summary>
public static class SceneConstants
{
    public const int MaxUnderpasses = 16;
    public const float RibbonCellMeters = 100f, RibbonLiftMeters = 0.002f, MinJointMeshMeters = 0.12f;
    public const float TracksideCellMeters = 25f, TracksideNearLodMeters = 30f, TracksideFarLodMeters = 90f;
    /// <summary>Petit décor : plus long côté (m) en deçà duquel un objet de décor est coupé plus tôt.</summary>
    public const float SmallSceneryMeters = 10f;
    public const int VergeTexels = 512;
    public const float VergeTexelMeters = 0.25f, VergeMaxMeters = 5f, VergeWindowMeters = VergeTexels * VergeTexelMeters;
    public const float GrassTexelMeters = 0.08f, RutTexelMeters = 0.04f;
    /// <summary>Échantillons réguliers (de 0 à <c>GrassInfo.RadiusMeters</c> inclus) de <c>GrassInfo.DensityByDistance</c>.</summary>
    public const int GrassDensitySamples = 64;
    /// <summary>Côté de la table <c>GrassInfo.ZoneVariants</c> : les variantes des zones d'herbe se répètent tous les <c>côté × ChunkMeters</c> mètres.</summary>
    public const int GrassZoneVariantSide = 16;
    public const int WakeMaxCars = 8;
    public const float WakeMinSpeedMps = 10f;
}

/// <summary>
/// Règles de présentation communes aux deux clients (durées, seuils, gains appliqués à une donnée publiée) : quoi et quand montrer, hors rendu.
/// Chaque constante a son <c>RG_*</c> dans <c>rg_host.h</c> (scénario « natif : constantes ») et doit être lue par Godot et Unreal
/// (scénario « frontière : constantes de présentation »). Plan 83, <c>contrat-constantes.md</c>.
/// </summary>
public static class PresentationConstants
{
    public const double FfbGraphWindowSeconds = 2.5, FfbMaxSampleAgeSeconds = 0.25;
    public const double HubAttitudeGain = 2.0;
    public const double DashboardNoticeSeconds = 1.6, DashboardNoticeFadeSeconds = 0.3;
    /// <summary>Balancement des personnages de bord de piste (<see cref="TracksideBehaviorKind.PersonSway"/>) : décalage horizontal = amplitude × k × sin(t × vitesse + id × phase), k = (hauteur / <c>PersonSwayHeightMeters</c>)².</summary>
    public const double PersonSwayAmplitudeMeters = 0.025, PersonSwaySpeed = 1.4, PersonSwayHeightMeters = 1.6, PersonSwayPhasePerInstance = 1.7;
    /// <summary>Ondes du drapeau (<see cref="TracksideBehaviorKind.FlagWave"/>), données pour un drapeau de <c>FlagWaveReferenceLengthMeters</c> et proportionnelles à sa longueur : battement et plis (amplitude m, vitesse rad/s, longueur d'onde m).</summary>
    public const double FlagWaveFlapMeters = 0.25, FlagWaveFlapSpeed = 7.0, FlagWaveFlapWavelengthMeters = 3.0,
        FlagWaveRippleMeters = 0.08, FlagWaveRippleSpeed = 16.0, FlagWaveRippleWavelengthMeters = 0.8, FlagWaveReferenceLengthMeters = 1.5;
    /// <summary>Réponse du drapeau au vent : ondes pleines à <c>FlagWaveFullWindMps</c> (m/s, rafales comprises), réduites à la part <c>FlagWaveCalmShare</c> sans vent ; bord libre tombant alors de <c>FlagWaveCalmDroop</c> fois la longueur.</summary>
    public const double FlagWaveFullWindMps = 8.0, FlagWaveCalmShare = 0.35, FlagWaveCalmDroop = 0.3;
    /// <summary>Seconde rafale du drapeau : pulsation <c>FlagWaveGustSpeed</c> (rad/s) ; relèvement du bord libre déphasé du battement de <c>FlagWaveLiftPhaseRad</c> (rad).</summary>
    public const double FlagWaveGustSpeed = 1.93, FlagWaveLiftPhaseRad = 1.2;
    // Météo (contrat-meteo-telemetrie.md) : couleurs linéaires vers lesquelles les nuages tirent l'ambiance et le brouillard, part du ciel.
    public const double CloudAmbientColorR = 0.62, CloudAmbientColorG = 0.69, CloudAmbientColorB = 0.78;
    public const double CloudFogColorR = 0.50, CloudFogColorG = 0.53, CloudFogColorB = 0.57;
    public const double CloudSkyAffect = 0.9;
    /// <summary>Couche nuageuse commune aux clients : base et épaisseur (m), période de la couverture et de la dérive (m), graine de la couverture.</summary>
    public const double CloudBaseAltitudeMeters = 1200.0, CloudThicknessMeters = 1000.0, CloudPeriodMeters = 12000.0;
    public const int CloudCoverageSeed = 37;
    // Oiseaux (plan 64, contrat-rendu.md) : battement des ailes et picorage, appliqués aux données de BirdInstanceView.
    public const double BirdWingFlapDeg = 60.0, BirdWingTipFlapDeg = 25.0, BirdWingTipLagRad = 0.9;
    public const double BirdNeckBlendMeters = 0.03, BirdNeckMarginMeters = 0.02;
    /// <summary>Seul groupe d'instances d'oiseaux qui projette une ombre.</summary>
    public const int BirdShadowMesh = 0, BirdShadowLod = 0;
    /// <summary>Herbe : facteur appliqué à <c>GrassInfo.DensityByDistance</c> avant de comparer au rang d'une touffe (limite = min(1, densité × facteur × réglage)).</summary>
    public const double GrassDensityBoost = 1.08;
}

/// <summary>Tailles des tampons publiés (mêmes valeurs que les tampons de l'hôte).</summary>
public static class HostBufferLimits
{
    public const int FfbTelemetryCapacity = 1200;
    public const int GroundFieldTexels = 512;
    public const int SoilRutTexels = 1024;
    public const int EventCapacity = 64;
    public const int ParticleSpawnCapacity = 4096;
    public const int BirdCapacity = 256;
}
