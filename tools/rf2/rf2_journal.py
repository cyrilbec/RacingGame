"""Enregistre un journal de télémétrie rFactor 2 en CSV, pour servir de référence de simulation.

Source : le plugin « rF2 Shared Memory Map » (TheIronWolf, v3.7.15.x), qui recopie l'API interne de rF2
dans des mappages mémoire nommés. Disposition reprise de son en-tête `Include/rF2State.h` (alignement 4,
`long` = 4 octets sous Windows) ; chaque tampon est précédé de deux compteurs de version de 4 octets.

Sorties (dossier `artifacts/rf2-journal/<horodatage>/` par défaut) :
- `telemetrie.csv` : une ligne par mise à jour de la télémétrie (50 Hz côté plugin), voiture du joueur ;
- `ffb.csv` : valeur de sortie du retour de force de rF2 (400 Hz côté plugin), échantillonnée à environ 1 kHz ;
- `session.json` : voiture, circuit, rotation du volant, tailles de structures, cadences mesurées.
Les deux CSV partagent l'horloge `t_s` (secondes depuis le début de l'enregistrement).

Repère rF2 (local voiture) : x vers la gauche, y vers le haut, z vers l'arrière. Volant : -1 à 1, gauche à droite.
Les valeurs sont brutes : aucun changement de signe ni de repère n'est appliqué.

Usage (Windows, rF2 lancé, depuis la racine du dépôt) :
    python -I tools/rf2/rf2_journal.py --check
    python -I tools/rf2/rf2_journal.py [--duree 900] [--note "Long Beach, essai libre"] [--sortie <dossier>]
"""

from __future__ import annotations

import argparse
import csv
import ctypes
import ctypes.wintypes as wt
import datetime as dt
import json
import math
import sys
import time
from pathlib import Path

MAX_VEHICLES = 128
VERSION_BLOCK = 8  # mVersionUpdateBegin, mVersionUpdateEnd
TELEMETRY_MAP = "$rFactor2SMMP_Telemetry$"
SCORING_MAP = "$rFactor2SMMP_Scoring$"
FFB_MAP = "$rFactor2SMMP_ForceFeedback$"
WHEELS = ("av_g", "av_d", "ar_g", "ar_d")  # ordre rF2 : FL, FR, RL, RR

d = ctypes.c_double
i32 = ctypes.c_int32
u8 = ctypes.c_ubyte


class _Packed(ctypes.Structure):
    _pack_ = 4
    _layout_ = "ms"


class Vec3(_Packed):
    _fields_ = [("x", d), ("y", d), ("z", d)]


class Wheel(_Packed):
    _fields_ = [
        ("mSuspensionDeflection", d), ("mRideHeight", d), ("mSuspForce", d), ("mBrakeTemp", d), ("mBrakePressure", d),
        ("mRotation", d), ("mLateralPatchVel", d), ("mLongitudinalPatchVel", d), ("mLateralGroundVel", d),
        ("mLongitudinalGroundVel", d), ("mCamber", d), ("mLateralForce", d), ("mLongitudinalForce", d), ("mTireLoad", d),
        ("mGripFract", d), ("mPressure", d), ("mTemperature", d * 3), ("mWear", d), ("mTerrainName", ctypes.c_char * 16),
        ("mSurfaceType", u8), ("mFlat", u8), ("mDetached", u8), ("mStaticUndeflectedRadius", u8),
        ("mVerticalTireDeflection", d), ("mWheelYLocation", d), ("mToe", d), ("mTireCarcassTemperature", d),
        ("mTireInnerLayerTemperature", d * 3), ("mExpansion", u8 * 24),
    ]


class VehicleTelemetry(_Packed):
    _fields_ = [
        ("mID", i32), ("mDeltaTime", d), ("mElapsedTime", d), ("mLapNumber", i32), ("mLapStartET", d),
        ("mVehicleName", ctypes.c_char * 64), ("mTrackName", ctypes.c_char * 64),
        ("mPos", Vec3), ("mLocalVel", Vec3), ("mLocalAccel", Vec3), ("mOri", Vec3 * 3), ("mLocalRot", Vec3), ("mLocalRotAccel", Vec3),
        ("mGear", i32), ("mEngineRPM", d), ("mEngineWaterTemp", d), ("mEngineOilTemp", d), ("mClutchRPM", d),
        ("mUnfilteredThrottle", d), ("mUnfilteredBrake", d), ("mUnfilteredSteering", d), ("mUnfilteredClutch", d),
        ("mFilteredThrottle", d), ("mFilteredBrake", d), ("mFilteredSteering", d), ("mFilteredClutch", d),
        ("mSteeringShaftTorque", d), ("mFront3rdDeflection", d), ("mRear3rdDeflection", d),
        ("mFrontWingHeight", d), ("mFrontRideHeight", d), ("mRearRideHeight", d), ("mDrag", d), ("mFrontDownforce", d), ("mRearDownforce", d),
        ("mFuel", d), ("mEngineMaxRPM", d), ("mScheduledStops", u8), ("mOverheating", u8), ("mDetached", u8), ("mHeadlights", u8),
        ("mDentSeverity", u8 * 8), ("mLastImpactET", d), ("mLastImpactMagnitude", d), ("mLastImpactPos", Vec3),
        ("mEngineTorque", d), ("mCurrentSector", i32), ("mSpeedLimiter", u8), ("mMaxGears", u8),
        ("mFrontTireCompoundIndex", u8), ("mRearTireCompoundIndex", u8), ("mFuelCapacity", d),
        ("mFrontFlapActivated", u8), ("mRearFlapActivated", u8), ("mRearFlapLegalStatus", u8), ("mIgnitionStarter", u8),
        ("mFrontTireCompoundName", ctypes.c_char * 18), ("mRearTireCompoundName", ctypes.c_char * 18),
        ("mSpeedLimiterAvailable", u8), ("mAntiStallActivated", u8), ("mUnused", u8 * 2), ("mVisualSteeringWheelRange", ctypes.c_float),
        ("mRearBrakeBias", d), ("mTurboBoostPressure", d), ("mPhysicsToGraphicsOffset", ctypes.c_float * 3),
        ("mPhysicalSteeringWheelRange", ctypes.c_float),
        # Fin variable selon la version (batterie, moteur électrique, DeltaBest) : 152 octets dans les deux en-têtes connus.
        ("mTail", u8 * 152),
        ("mWheels", Wheel * 4),
    ]


class ScoringInfo(_Packed):
    _fields_ = [
        ("mTrackName", ctypes.c_char * 64), ("mSession", i32), ("mCurrentET", d), ("mEndET", d), ("mMaxLaps", i32), ("mLapDist", d),
        ("pointer1", u8 * 8), ("mNumVehicles", i32), ("mGamePhase", u8), ("mYellowFlagState", ctypes.c_byte),
        ("mSectorFlag", ctypes.c_byte * 3), ("mStartLight", u8), ("mNumRedLights", u8), ("mInRealtime", u8),
        ("mPlayerName", ctypes.c_char * 32), ("mPlrFileName", ctypes.c_char * 64),
        ("mDarkCloud", d), ("mRaining", d), ("mAmbientTemp", d), ("mTrackTemp", d), ("mWind", Vec3),
        ("mMinPathWetness", d), ("mMaxPathWetness", d), ("mGameMode", u8), ("mIsPasswordProtected", u8),
        ("mServerPort", ctypes.c_uint16), ("mServerPublicIP", ctypes.c_uint32), ("mMaxPlayers", i32),
        ("mServerName", ctypes.c_char * 32), ("mStartET", ctypes.c_float), ("mAvgPathWetness", d),
        ("mExpansion", u8 * 200), ("pointer2", u8 * 8),
    ]


class VehicleScoring(_Packed):
    _fields_ = [
        ("mID", i32), ("mDriverName", ctypes.c_char * 32), ("mVehicleName", ctypes.c_char * 64), ("mTotalLaps", ctypes.c_int16),
        ("mSector", ctypes.c_byte), ("mFinishStatus", ctypes.c_byte), ("mLapDist", d), ("mPathLateral", d), ("mTrackEdge", d),
        ("mBestSector1", d), ("mBestSector2", d), ("mBestLapTime", d), ("mLastSector1", d), ("mLastSector2", d), ("mLastLapTime", d),
        ("mCurSector1", d), ("mCurSector2", d), ("mNumPitstops", ctypes.c_int16), ("mNumPenalties", ctypes.c_int16),
        ("mIsPlayer", u8), ("mControl", ctypes.c_byte), ("mInPits", u8), ("mPlace", u8), ("mVehicleClass", ctypes.c_char * 32),
        ("mTimeBehindNext", d), ("mLapsBehindNext", i32), ("mTimeBehindLeader", d), ("mLapsBehindLeader", i32), ("mLapStartET", d),
        ("mPos", Vec3), ("mLocalVel", Vec3), ("mLocalAccel", Vec3), ("mOri", Vec3 * 3), ("mLocalRot", Vec3), ("mLocalRotAccel", Vec3),
        ("mHeadlights", u8), ("mPitState", u8), ("mServerScored", u8), ("mIndividualPhase", u8), ("mQualification", i32),
        ("mTimeIntoLap", d), ("mEstimatedLapTime", d), ("mPitGroup", ctypes.c_char * 24), ("mFlag", u8), ("mUnderYellow", u8),
        ("mCountLapFlag", u8), ("mInGarageStall", u8), ("mUpgradePack", u8 * 16), ("mPitLapDist", ctypes.c_float),
        ("mBestLapSector1", ctypes.c_float), ("mBestLapSector2", ctypes.c_float), ("mExpansion", u8 * 48),
    ]


assert ctypes.sizeof(Vec3) == 24 and ctypes.sizeof(Wheel) == 260, "disposition de rF2Wheel inattendue"

TELEMETRY_SIZE = VERSION_BLOCK + 4 + 4 + MAX_VEHICLES * ctypes.sizeof(VehicleTelemetry)
SCORING_VEHICLES = VERSION_BLOCK + 4 + ctypes.sizeof(ScoringInfo)
SCORING_SIZE = SCORING_VEHICLES + MAX_VEHICLES * ctypes.sizeof(VehicleScoring)
FFB_SIZE = VERSION_BLOCK + 8


# --- Accès Windows ---------------------------------------------------------------------------------

class _MemoryInfo(ctypes.Structure):
    _fields_ = [("BaseAddress", ctypes.c_void_p), ("AllocationBase", ctypes.c_void_p), ("AllocationProtect", wt.DWORD),
                ("PartitionId", wt.WORD), ("RegionSize", ctypes.c_size_t), ("State", wt.DWORD), ("Protect", wt.DWORD), ("Type", wt.DWORD)]


_k32 = ctypes.WinDLL("kernel32", use_last_error=True) if sys.platform == "win32" else None
if _k32 is not None:
    _k32.OpenFileMappingW.argtypes = (wt.DWORD, wt.BOOL, wt.LPCWSTR)
    _k32.OpenFileMappingW.restype = wt.HANDLE
    _k32.MapViewOfFile.argtypes = (wt.HANDLE, wt.DWORD, wt.DWORD, wt.DWORD, ctypes.c_size_t)
    _k32.MapViewOfFile.restype = ctypes.c_void_p
    _k32.VirtualQuery.argtypes = (ctypes.c_void_p, ctypes.POINTER(_MemoryInfo), ctypes.c_size_t)
    _k32.VirtualQuery.restype = ctypes.c_size_t
    _k32.UnmapViewOfFile.argtypes = (ctypes.c_void_p,)
    _k32.CloseHandle.argtypes = (wt.HANDLE,)
FILE_MAP_READ = 0x0004


class Mapping:
    """Vue en lecture seule d'un mappage du plugin ; n'en crée jamais (un mappage absent reste absent)."""

    def __init__(self, name: str, expected_size: int):
        self.name, self.expected = name, expected_size
        self.handle = _k32.OpenFileMappingW(FILE_MAP_READ, False, name)
        if not self.handle:
            raise FileNotFoundError(name)
        self.base = _k32.MapViewOfFile(self.handle, FILE_MAP_READ, 0, 0, 0)
        if not self.base:
            _k32.CloseHandle(self.handle)
            raise OSError(f"MapViewOfFile {name} : erreur {ctypes.get_last_error()}")
        info = _MemoryInfo()
        _k32.VirtualQuery(self.base, ctypes.byref(info), ctypes.sizeof(info))
        self.region = int(info.RegionSize)

    def size_verdict(self) -> str | None:
        if self.region < self.expected:
            return f"{self.name} : mappage de {self.region} o, structure attendue {self.expected} o (version du plugin ?)"
        if self.region - self.expected >= 4096:
            return f"{self.name} : mappage de {self.region} o pour {self.expected} o attendus (version du plugin ?)"
        return None

    def u32(self, offset: int) -> int:
        return ctypes.c_uint32.from_address(self.base + offset).value

    def i32(self, offset: int) -> int:
        return ctypes.c_int32.from_address(self.base + offset).value

    def f64(self, offset: int) -> float:
        return ctypes.c_double.from_address(self.base + offset).value

    def read(self, offset: int, struct_type):
        out = struct_type()
        ctypes.memmove(ctypes.byref(out), self.base + offset, ctypes.sizeof(out))
        return out

    def consistent(self, reader):
        """Lit sous la protection des compteurs de version (trame déchirée : nouvelle tentative)."""
        for _ in range(5):
            begin, end = self.u32(0), self.u32(4)
            if begin == end:
                value = reader()
                if self.u32(0) == begin:
                    return value, begin
        return None, None

    def close(self):
        if self.base:
            _k32.UnmapViewOfFile(self.base)
            self.base = None
        if self.handle:
            _k32.CloseHandle(self.handle)
            self.handle = None


def text(raw: bytes) -> str:
    return raw.split(b"\0", 1)[0].decode("latin-1", "replace").strip()


# --- Lecture ---------------------------------------------------------------------------------------

class Rf2:
    def __init__(self):
        self.telemetry = Mapping(TELEMETRY_MAP, TELEMETRY_SIZE)
        self.ffb = Mapping(FFB_MAP, FFB_SIZE)
        try:
            self.scoring: Mapping | None = Mapping(SCORING_MAP, SCORING_SIZE)
        except FileNotFoundError:
            self.scoring = None
        self.player_id: int | None = None
        self.in_realtime = True

    def size_problems(self) -> list[str]:
        maps = [self.telemetry, self.ffb] + ([self.scoring] if self.scoring else [])
        return [p for p in (m.size_verdict() for m in maps) if p]

    def refresh_scoring(self):
        if self.scoring is None:
            return
        info, _ = self.scoring.consistent(lambda: self.scoring.read(VERSION_BLOCK + 4, ScoringInfo))
        if info is None:
            return
        self.in_realtime = bool(info.mInRealtime)
        for i in range(max(0, min(info.mNumVehicles, MAX_VEHICLES))):
            v = self.scoring.read(SCORING_VEHICLES + i * ctypes.sizeof(VehicleScoring), VehicleScoring)
            if v.mIsPlayer:
                self.player_id = v.mID
                return

    def player_telemetry(self) -> VehicleTelemetry | None:
        def reader():
            count = self.telemetry.i32(VERSION_BLOCK + 4)
            if not 0 < count <= MAX_VEHICLES:
                return None
            stride = ctypes.sizeof(VehicleTelemetry)
            base = VERSION_BLOCK + 8
            if count == 1 or self.player_id is None:
                return self.telemetry.read(base, VehicleTelemetry) if count == 1 else None
            for i in range(count):
                if self.telemetry.i32(base + i * stride) == self.player_id:
                    return self.telemetry.read(base + i * stride, VehicleTelemetry)
            return None
        value, _ = self.telemetry.consistent(reader)
        return value

    def ffb_value(self) -> float:
        return self.ffb.f64(VERSION_BLOCK)  # tampon d'une valeur, sans synchronisation côté plugin

    def close(self):
        for m in (self.telemetry, self.ffb, self.scoring):
            if m:
                m.close()


def plausibility(v: VehicleTelemetry) -> list[str]:
    """Contrôles qui échouent si la disposition ne correspond pas (surtout la fin de structure et les roues)."""
    issues = []
    name = text(v.mVehicleName)
    if not name or not name.isprintable():
        issues.append(f"nom de voiture illisible : {name!r}")
    if not 0 < v.mPhysicalSteeringWheelRange <= 3600:
        issues.append(f"rotation du volant {v.mPhysicalSteeringWheelRange:.1f}° hors de ]0 ; 3600]")
    if not math.isfinite(v.mSteeringShaftTorque) or abs(v.mSteeringShaftTorque) > 1000:
        issues.append(f"couple de colonne {v.mSteeringShaftTorque!r} N·m invraisemblable")
    for label, w in zip(WHEELS, v.mWheels):
        if not 15 <= w.mStaticUndeflectedRadius <= 60:
            issues.append(f"rayon de roue {label} {w.mStaticUndeflectedRadius} cm hors de [15 ; 60]")
        if not (math.isfinite(w.mTireLoad) and -500 <= w.mTireLoad <= 80000):
            issues.append(f"charge {label} {w.mTireLoad!r} N invraisemblable")
    return issues


# --- Écriture --------------------------------------------------------------------------------------

def telemetry_header() -> list[str]:
    cols = ["t_s", "et_s", "dt_s", "tour", "debut_tour_et_s",
            "pos_x_m", "pos_y_m", "pos_z_m", "vit_x_mps", "vit_y_mps", "vit_z_mps", "vitesse_kmh",
            "acc_x_mps2", "acc_y_mps2", "acc_z_mps2", "rot_x_rads", "rot_y_rads", "rot_z_rads",
            "rapport", "regime_tpm", "gaz", "frein", "embrayage", "volant_brut", "volant_filtre", "angle_volant_deg",
            "couple_colonne_nm", "hauteur_av_m", "hauteur_ar_m", "trainee_n", "appui_av_n", "appui_ar_n", "repartition_frein_ar"]
    for w in WHEELS:
        cols += [f"{w}_{c}" for c in ("charge_n", "fy_n", "fx_n", "v_lat_empreinte_mps", "v_long_empreinte_mps",
                                      "v_lat_sol_mps", "v_long_sol_mps", "rotation_rads", "carrossage_rad", "pincement_rad",
                                      "glisse_fraction", "debattement_m", "hauteur_m", "pression_kpa", "temp_bande_c",
                                      "temp_carcasse_c", "surface", "ecrasement_m")]
    return cols


def telemetry_row(t: float, v: VehicleTelemetry) -> list:
    vel, acc, rot = v.mLocalVel, v.mLocalAccel, v.mLocalRot
    speed = math.sqrt(vel.x ** 2 + vel.y ** 2 + vel.z ** 2) * 3.6
    row = [f"{t:.4f}", f"{v.mElapsedTime:.4f}", f"{v.mDeltaTime:.4f}", v.mLapNumber, f"{v.mLapStartET:.3f}",
           f"{v.mPos.x:.3f}", f"{v.mPos.y:.3f}", f"{v.mPos.z:.3f}", f"{vel.x:.4f}", f"{vel.y:.4f}", f"{vel.z:.4f}", f"{speed:.3f}",
           f"{acc.x:.4f}", f"{acc.y:.4f}", f"{acc.z:.4f}", f"{rot.x:.5f}", f"{rot.y:.5f}", f"{rot.z:.5f}",
           v.mGear, f"{v.mEngineRPM:.1f}", f"{v.mUnfilteredThrottle:.4f}", f"{v.mUnfilteredBrake:.4f}", f"{v.mUnfilteredClutch:.4f}",
           f"{v.mUnfilteredSteering:.5f}", f"{v.mFilteredSteering:.5f}",
           f"{v.mUnfilteredSteering * v.mPhysicalSteeringWheelRange / 2:.3f}",
           f"{v.mSteeringShaftTorque:.4f}", f"{v.mFrontRideHeight:.5f}", f"{v.mRearRideHeight:.5f}",
           f"{v.mDrag:.2f}", f"{v.mFrontDownforce:.2f}", f"{v.mRearDownforce:.2f}", f"{v.mRearBrakeBias:.4f}"]
    for w in v.mWheels:
        temp = sum(w.mTemperature) / 3 - 273.15
        row += [f"{w.mTireLoad:.2f}", f"{w.mLateralForce:.2f}", f"{w.mLongitudinalForce:.2f}",
                f"{w.mLateralPatchVel:.4f}", f"{w.mLongitudinalPatchVel:.4f}", f"{w.mLateralGroundVel:.4f}",
                f"{w.mLongitudinalGroundVel:.4f}", f"{w.mRotation:.4f}", f"{w.mCamber:.5f}", f"{w.mToe:.5f}",
                f"{w.mGripFract:.4f}", f"{w.mSuspensionDeflection:.5f}", f"{w.mRideHeight:.5f}", f"{w.mPressure:.2f}",
                f"{temp:.2f}", f"{w.mTireCarcassTemperature - 273.15:.2f}", w.mSurfaceType, f"{w.mVerticalTireDeflection:.5f}"]
    return row


def open_rf2(wait: bool) -> Rf2:
    announced = False
    while True:
        try:
            return Rf2()
        except FileNotFoundError as missing:
            if not wait:
                raise SystemExit(f"Mappage {missing} introuvable : rF2 n'est pas lancé ou le plugin n'est pas activé "
                                 "(voir tools/rf2/README.md).")
            if not announced:
                print("En attente de rF2 et du plugin de mémoire partagée (Ctrl+C pour quitter)…", flush=True)
                announced = True
            time.sleep(1.0)


def check(seconds: float) -> int:
    rf2 = open_rf2(wait=False)
    print(f"Tailles attendues : télémétrie {TELEMETRY_SIZE} o, classements {SCORING_SIZE} o, retour de force {FFB_SIZE} o")
    print(f"Régions mappées   : télémétrie {rf2.telemetry.region} o, classements "
          f"{rf2.scoring.region if rf2.scoring else 'absent'} o, retour de force {rf2.ffb.region} o")
    problems = rf2.size_problems()
    for p in problems:
        print("ALERTE", p)
    end = time.perf_counter() + seconds
    seen = None
    while time.perf_counter() < end:
        rf2.refresh_scoring()
        v = rf2.player_telemetry()
        if v is None:
            print("  aucune voiture du joueur (en piste, dans la voiture ?)")
        else:
            seen = v
            w = v.mWheels
            print(f"  {text(v.mVehicleName)} | {text(v.mTrackName)} | ET {v.mElapsedTime:8.2f} s | "
                  f"{math.sqrt(v.mLocalVel.x ** 2 + v.mLocalVel.z ** 2) * 3.6:6.1f} km/h | "
                  f"volant {v.mUnfilteredSteering * v.mPhysicalSteeringWheelRange / 2:7.1f}° / {v.mPhysicalSteeringWheelRange:.0f}° | "
                  f"colonne {v.mSteeringShaftTorque:7.2f} N·m | FFB {rf2.ffb_value():6.3f} | "
                  f"charges AV {w[0].mTireLoad:6.0f}/{w[1].mTireLoad:6.0f} N | rayons {w[0].mStaticUndeflectedRadius}/{w[2].mStaticUndeflectedRadius} cm", flush=True)
        time.sleep(0.5)
    rf2.close()
    if seen is None:
        print("Contrôle incomplet : monter dans la voiture (en piste) puis relancer --check.")
        return 2
    issues = plausibility(seen)
    for issue in issues:
        print("ALERTE", issue)
    ok = not issues and not problems
    print("Disposition cohérente : prêt à enregistrer." if ok else "Disposition incohérente : ne pas enregistrer, transmettre cette sortie.")
    return 0 if ok else 1


def record(out_dir: Path, duration: float | None, note: str, force: bool) -> int:
    rf2 = open_rf2(wait=True)
    problems = rf2.size_problems()
    for p in problems:
        print("ALERTE", p)
    if problems and not force:
        rf2.close()
        print("Arrêt : tailles de mappage incohérentes (--force pour passer outre).")
        return 1

    winmm = ctypes.WinDLL("winmm")
    winmm.timeBeginPeriod(1)  # sommeil de 1 ms au lieu de 15,6 ms
    out_dir.mkdir(parents=True, exist_ok=True)
    tel_file = open(out_dir / "telemetrie.csv", "w", newline="", encoding="utf-8")
    ffb_file = open(out_dir / "ffb.csv", "w", newline="", encoding="utf-8")
    tel_csv, ffb_csv = csv.writer(tel_file), csv.writer(ffb_file)
    tel_csv.writerow(telemetry_header())
    ffb_csv.writerow(["t_s", "valeur_ffb"])

    start_wall = dt.datetime.now().astimezone()
    t0 = time.perf_counter()
    meta: dict = {"debut": start_wall.isoformat(timespec="seconds"), "note": note, "plugin": "rF2SharedMemoryMapPlugin",
                  "tailles_attendues_o": {"telemetrie": TELEMETRY_SIZE, "classements": SCORING_SIZE, "ffb": FFB_SIZE},
                  "regions_o": {"telemetrie": rf2.telemetry.region, "classements": rf2.scoring.region if rf2.scoring else None,
                                "ffb": rf2.ffb.region},
                  "repere": "rF2 local : x gauche, y haut, z arrière ; volant -1 (gauche) à 1 (droite) ; valeurs brutes"}
    tel_rows = ffb_rows = 0
    last_et = None
    last_ffb = None
    next_scoring = next_flush = next_status = 0.0
    max_torque = max_ay = 0.0
    checked = False
    print(f"Enregistrement dans {out_dir} (Ctrl+C pour arrêter).", flush=True)
    try:
        while True:
            now = time.perf_counter()
            t = now - t0
            if duration is not None and t >= duration:
                break
            value = rf2.ffb_value()
            if value != last_ffb:
                ffb_csv.writerow([f"{t:.5f}", f"{value:.6f}"])
                ffb_rows += 1
                last_ffb = value
            if now >= next_scoring:
                rf2.refresh_scoring()
                next_scoring = now + 0.5
            v = rf2.player_telemetry() if rf2.in_realtime else None
            if v is not None and v.mElapsedTime != last_et:
                if not checked:
                    issues = plausibility(v)
                    meta.update(voiture=text(v.mVehicleName), circuit=text(v.mTrackName),
                                rotation_volant_deg=round(float(v.mPhysicalSteeringWheelRange), 2),
                                monte_av=text(v.mFrontTireCompoundName), monte_ar=text(v.mRearTireCompoundName),
                                rayons_cm=[w.mStaticUndeflectedRadius for w in v.mWheels], alertes=issues)
                    for issue in issues:
                        print("ALERTE", issue)
                    if issues and not force:
                        print("Arrêt : données incohérentes (--force pour passer outre).")
                        return 1
                    print(f"Voiture : {meta['voiture']} | circuit : {meta['circuit']} | volant {meta['rotation_volant_deg']}°", flush=True)
                    checked = True
                last_et = v.mElapsedTime
                tel_csv.writerow(telemetry_row(t, v))
                tel_rows += 1
                max_torque = max(max_torque, abs(v.mSteeringShaftTorque))
                max_ay = max(max_ay, abs(v.mLocalAccel.x))
            if now >= next_flush:
                tel_file.flush()
                ffb_file.flush()
                next_flush = now + 1.0
            if now >= next_status:
                if tel_rows:
                    print(f"  {t:7.0f} s | {tel_rows} lignes de télémétrie | colonne max {max_torque:.1f} N·m | "
                          f"latéral max {max_ay / 9.81:.2f} g", flush=True)
                next_status = now + 30.0
            time.sleep(0.001)
    except KeyboardInterrupt:
        pass
    finally:
        elapsed = time.perf_counter() - t0
        tel_file.close()
        ffb_file.close()
        winmm.timeEndPeriod(1)
        rf2.close()
        meta.update(duree_s=round(elapsed, 2), lignes_telemetrie=tel_rows, lignes_ffb=ffb_rows,
                    cadence_telemetrie_hz=round(tel_rows / elapsed, 1) if elapsed > 0 else None,
                    cadence_ffb_hz=round(ffb_rows / elapsed, 1) if elapsed > 0 else None,
                    couple_colonne_max_nm=round(max_torque, 3), lateral_max_g=round(max_ay / 9.81, 3))
        (out_dir / "session.json").write_text(json.dumps(meta, ensure_ascii=False, indent=2), encoding="utf-8")
    print(f"Terminé : {meta['duree_s']} s, {tel_rows} lignes de télémétrie ({meta['cadence_telemetrie_hz']} Hz), "
          f"{ffb_rows} valeurs de retour de force ({meta['cadence_ffb_hz']} Hz). Fichiers : {out_dir}")
    return 0 if tel_rows else 1


def main() -> int:
    if sys.platform != "win32":
        print("Windows uniquement (mappages mémoire de rF2).")
        return 1
    parser = argparse.ArgumentParser(description="Journal de télémétrie rFactor 2 (plugin de mémoire partagée) en CSV.")
    parser.add_argument("--check", action="store_true", help="contrôle la disposition mémoire et affiche les valeurs en direct, sans rien écrire")
    parser.add_argument("--secondes", type=float, default=10.0, help="durée du contrôle --check (défaut 10 s)")
    parser.add_argument("--duree", type=float, help="arrêt automatique après N secondes (défaut : Ctrl+C)")
    parser.add_argument("--note", default="", help="note libre enregistrée dans session.json (circuit, réglages, manœuvres)")
    parser.add_argument("--sortie", type=Path, help="dossier de sortie (défaut artifacts/rf2-journal/<horodatage>)")
    parser.add_argument("--force", action="store_true", help="enregistre malgré une disposition incohérente")
    args = parser.parse_args()
    if args.check:
        return check(args.secondes)
    out = args.sortie or Path(__file__).resolve().parents[2] / "artifacts" / "rf2-journal" / dt.datetime.now().strftime("%Y%m%d-%H%M%S")
    return record(out, args.duree, args.note, args.force)


if __name__ == "__main__":
    sys.exit(main())
