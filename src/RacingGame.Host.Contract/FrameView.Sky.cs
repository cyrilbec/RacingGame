using System.Numerics;
using System.Runtime.InteropServices;

namespace RacingGame.Host;

/// <summary>Soleil et ciel de la vue commune (version 19) : mode 0 = rendu d'aujourd'hui, mode 1 = date et heure du circuit.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct SkyView
{
    /// <summary>0 = Actuel (rendu d'aujourd'hui), 1 = date et heure.</summary>
    public byte Mode;
    /// <summary>Repère monde ISO, unitaire, de la scène vers le soleil ; mode 0 : zéro.</summary>
    public Vector3 SunDirection;
    /// <summary>0 à 1 ; mode 0 : 1.</summary>
    public float SunDisc;
    /// <summary>Transmittance relative à la référence 48° ; mode 0 : (1, 1, 1).</summary>
    public Vector3 SunTransmittance;
    /// <summary>Éclairement du ciel diffus relatif à la référence ; mode 0 : 1.</summary>
    public float SkyIlluminanceRel;
    /// <summary>Décalage d'exposition en EV, inférieur ou égal à 0 ; mode 0 : 0.</summary>
    public float ExposureOffsetEv;
    /// <summary>Repère monde ISO, unitaire, de la scène vers la lune ; mode 0 : zéro.</summary>
    public Vector3 MoonDirection;
    /// <summary>Disque lunaire visible, 0 sous l'horizon à 1 au-dessus ; mode 0 : 0.</summary>
    public float MoonDisc;
    /// <summary>Éclairement de la lune relatif à la référence 48° (avec le gain de lune) ; mode 0 : 0.</summary>
    public float MoonIlluminanceRel;
    /// <summary>Couleur de la lune, composante maximale 1 ; mode 0 : zéro.</summary>
    public Vector3 MoonColor;
    /// <summary>Visibilité des étoiles, 0 à 1 ; mode 0 : 0.</summary>
    public float StarVisibility;
    /// <summary>Équatorial J2000 vers monde ISO ; mode 0 : identité.</summary>
    public Quaternion CelestialRotation;
    /// <summary>Échelle des émissifs (0 à 1) ; mode 0 : 1.</summary>
    public float EmissiveScale;
    /// <summary>1 si le soleil est assez bas pour allumer l'éclairage du circuit ; mode 0 : 0.</summary>
    public byte TrackLightsOn;
    /// <summary>Numéro de jour (<c>DateOnly.DayNumber</c>) de l'heure locale du circuit, à chaque image ; mode 0 : 0.</summary>
    public int LocalDayNumber;
    /// <summary>Minutes depuis minuit de l'heure locale du circuit, à chaque image ; mode 0 : 0.</summary>
    public float LocalMinutes;
    /// <summary>1 si le temps avance (multiplicateur supérieur à 1, ou temps simulé qui progresse) ; mode 0 : 0.</summary>
    public byte TimeAdvancing;
}
