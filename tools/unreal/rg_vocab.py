# Fichier genere par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`. Ne pas modifier.
"""Vocabulaire generique de la description de speciale : valeurs de chaque enumeration du contrat d'hote."""

VOCABULARY = {
    "GltfAlphaMode": ("Opaque", "Mask", "Blend"),
    "ShadowMode": ("Default", "TwoSided", "Off"),
    "SurfaceLayerKind": ("Streaks", "SlabTint", "WallBlocks", "SoilDetail", "RoadTone"),
    "GroundStyle": ("Classic", "Varied"),
    "WaterKind": ("Sea", "Pool", "Fountain"),
    "NodeBehaviorKind": ("WindSway", "KeepFullDetail"),
    "TracksideBehaviorKind": ("None", "PersonSway", "FlagWave"),
    "EmitterKind": ("WaterJet",),
    "LightKind": ("Point",),
}
