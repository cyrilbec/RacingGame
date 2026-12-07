# Contrat — placement des particules par l'hôte

Lu par les prompts 03, 04, 08. Recopie des algorithmes de Godot (`VehicleTireEmissions.cs` l.170-269, `.Grass.cs` l.41-52, `SprayView.cs` l.144-178), réécrits en ISO.

## Classe de l'hôte

`RacingGame.Host/Presentation/ParticlePublisher.cs`, même visibilité que `EffectsPublisher` (utilisée par les scénarios) :
- `void Configure(int car, float frontRadiusMeters, float rearRadiusMeters)` — rayons des roues 0-1 et 2-3 de la voiture `car` (0 = joueur) ; non configurée : 0,33 m.
- `void Reset()` — générateur remis à 1847, tampon vidé.
- `void Publish(in FrameView view, EngineCoordinates coordinates, HostBuffers buffers)` — appelé après `EffectsPublisher.Publish` sur la même vue ; remplace le contenu de `buffers.ParticleSpawns` et `ParticleSpawnsDropped` ; sans allocation.

## Repère, unités, tirages

- Calcul en ISO 8855, mètres et m/s : x avant, y gauche, z haut ; `up = (0,0,1)`. Sortie : `Position = coordinates.Position(iso)`, `Velocity = coordinates.Direction(iso) * coordinates.MetersToEngineUnits` (`RacingGame.Frontend/EngineCoordinates.cs` l.22-35). Entrées moteur → ISO : `coordinates.ToIsoPosition(p)` ; vitesse en m/s axes moteur (`EjectionVelocity`, `SprayCarView.Velocity`) : `ToIsoPosition(v * MetersToEngineUnits)` (linéaire, l.58).
- Générateur : SplitMix64, état `ulong` = 1847 à la création et à `Reset()` ; `Next()` : `s += 0x9E3779B97F4A7C15; z = s; z = (z ^ z>>30) * 0xBF58476D1CE4E5B9; z = (z ^ z>>27) * 0x94D049BB133111EB; return z ^ z>>31`. `U01() = (float)(Next() >> 40) * 2^-24` ; `U(a,b) = a + U01()*(b-a)` ; `J() = U(-1,1)` ; `G()` : `u = 1 - U01(), v = U01()`, `sqrt(-2 ln u) * cos(2πv)` (u = 0 impossible : U01 < 1). `Seed = (uint)Next()` tiré après les tirages de la particule.
- `Throw(dir, speed, a, b, e0, e1)` : `e = rad(U(e0,e1))`, `s = speed * U(a,b)`, `h = dir` tourné autour de `up` de `U(-0.3, 0.3)` rad ; rend `h*cos(e)*s + up*sin(e)*s`.
- Ordre d'écriture : voiture, roue, genre dans l'ordre de `ParticleKind`, puis particule. Capacité pleine (`HostBufferLimits.ParticleSpawnCapacity`) : la particule n'est pas écrite (ses tirages non plus) et `ParticleSpawnsDropped` augmente.

## Pneus du joueur (prompt 04) — seulement si `Tyres.Presence` bit 7

Par roue `w` (0-3), après `EffectsPublisher` (nombres `fx.Spawns[w]`, style `fx.Styles[w]`) :
- `r` = rayon de la roue (avant 0-1, arrière 2-3 ; `Configure(frontRadius, rearRadius)`, défaut 0,33 m) ; `contact = ToIsoPosition(view.Wheels[w].Hub.Position) - up*r`.
- `v = ToIsoPosition(EjectionVelocity*unit)` (non fini → `up`) ; `hz = (v.x, v.y, 0)`, `slip = |hz|` ; `back` = −(axe x de la rotation ISO du moyeu), z mis à 0 ; `dir = slip > 0.3 ? hz/slip : |back|² > 1e-6 ? normalize(back) : (-1,0,0)` ; `side = normalize(cross(up, dir))`.
- `grassy = fx.Styles[w].GrassGrainKg > 0` ; `muddy = grassy && view.Weather.Look.OffRoadWetness > 0.35` ; `Flags = grassy | muddy<<1` ; `Surface = Emissions[w].Surface` ; `Car = 0`, `Wheel = w`, `Scale = 1` sauf mottes.
- `speed = max(slip, 1.5)` ; herbe : `speed = max(speed, clamp(v.z*0.7, 0, 5))`.
- Bouffée(n, origin, base, spread) : `j = (J(), J(), 0.6*J())` ; `P = origin + 0.04*j` ; `V = base + j*spread*(1 + 0.2*|base|)`.
- Smoke : bouffée(Spawns.Smoke, contact, v, 0.35). Steam : bouffée(Spawns.Steam, contact, 0.5*v + 0.6*up, 0.25).
- Dust : `P = contact + 0.3*dir + U(-0.2,0.2)*side + 0.15*up` ; `V = dir*speed*U(0.1,0.35) + up*U(0.3,1) + side*U(-0.5,0.5)`.
- Grain (`Spawns.Debris`) : `P = contact + dir*U(0.05,0.3) + side*U(-0.16,0.16) + up*U01()*U01()*0.35` ; `V = Throw(dir,speed,0.35,1.1,4,42) + (G(), G(), 0.5*G())*0.35`.
- Sheet : `P = contact + dir*U(0.1,0.3) + side*U(-0.13,0.13) + up*U(0.02,0.25)` ; `V = Throw(dir,speed,0.45,0.95,8,38)`.
- Clod (Turf si `grassy`) : `P = contact + 0.18*dir + side*U(-0.13,0.13) + 0.03*up` ; `Scale = fx.Styles[w].SizeMeters * U(0.6,2.2)` ; `V = Throw(dir,speed,0.3,0.8,15, grassy ? 58 : 45)`.
- Shred (`Spawns.Grass`) : `P = contact + dir*U(0.02,0.35) + side*U(-0.13,0.13) + up*U(0.02,0.15)` ; `V = Throw(dir,speed,0.3,1,20,68) + (G(), G(), 0.5*G())*0.5`.

## Gerbes (prompt 08) — si `view.Effects.SprayPuffSpawn > 0`

Pour chaque voiture `c < min(1 + OpponentCount, MaxSprayCars)` dont le centre de caisse est à 80 m au plus de la caméra : `forward`, `right` (= −y ISO de la caisse), `up` de la caisse ; `vel = SprayCars[c].Velocity` en ISO (non fini → 0), `speed = |vel|`. Pour chaque roue `w`, `slot = 4c + w`, `bows = SprayBowSpawns[slot]`, `jets = SprayJetSpawns[slot]` ; `contact` = centre de roue − `up*r` ; `side = (w & 1) == 0 ? -right : right`.
- SprayBow : origine `contact + 0.9r*forward + 0.15*side`, base `0.3*vel + side*(2 + 0.15 speed) + up*(1 + 0.05 speed)`.
- SprayJet : origine `contact - 0.4r*forward + 0.6r*up`, base `0.85*vel + up*0.08 speed`.
- Par particule : `k = 1 + 0.15*J()` ; `V = base*k + (0.5J(), 0.5J(), 0.5J()) * 0.15|base|` ; `P = origine`.
