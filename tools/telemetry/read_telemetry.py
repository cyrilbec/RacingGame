#!/usr/bin/env python
"""Lecteur d'exemple de la télémétrie sortante de RacingGame (docs/telemetrie-sortante.md).

Usage :
    python -I read_telemetry.py shm                    # mémoire partagée Windows (jeu lancé, sortie activée)
    python -I read_telemetry.py udp [adresse] [port]   # paquets UDP (défaut 127.0.0.1:49444)
    ajouter --json pour une ligne JSON par paquet (relais vers un autre outil), --hz N pour la cadence d'affichage.

Sans dépendance : bibliothèque standard seulement. La disposition ci-dessous est celle de la version 1 ; un paquet d'une autre version est refusé.
"""
import json
import mmap
import socket
import struct
import sys
import time

MAGIC, VERSION, SIZE = 0x4D544752, 1, 600
SHM_NAME = "Local\\RacingGame.Telemetry.V1"
WHEEL_NAMES = ("FL", "FR", "RL", "RR")
WHEEL_FIELDS = ("compression_m", "suspension_speed_mps", "load_n", "slip_ratio", "slip_angle_rad", "saturation",
                "tire_temp_c", "tire_pressure_bar", "tire_wear_01", "brake_temp_c", "spin_rad_s", "slide_speed_mps",
                "lateral_force_n", "longitudinal_force_n")
FLAGS = ("on_track", "paused", "engine_running", "rev_limiter", "abs_active", "tc_active", "pit_limiter", "stage_running",
         "stage_finished", "lap_delta_valid", "no_diagnostics", "race_active", "haptic_valid")
HAPTIC = ("wheel_fl", "wheel_fr", "wheel_rl", "wheel_rr", "engine", "slip", "impact", "peak")


def decode(packet):
    """Dictionnaire des champs d'un paquet complet, ou None s'il est incohérent (écriture en cours, autre version)."""
    if len(packet) < SIZE:
        return None
    magic, version, size, seq_start, rate, flags = struct.unpack_from("<6I", packet, 0)
    seq_end = struct.unpack_from("<I", packet, SIZE - 4)[0]
    if magic != MAGIC or version != VERSION or size != SIZE or seq_start != seq_end:
        return None
    sim_time, tick, attempt = struct.unpack_from("<dqq", packet, 24)
    speed, rpm, gear, throttle, brake, clutch, steer, steer_torque, boost, fuel, water, oil, torque = \
        struct.unpack_from("<ffiffffffffff", packet, 48)
    t = {
        "sequence": seq_start, "rate_hz": rate, "flags": [n for i, n in enumerate(FLAGS) if flags >> i & 1],
        "sim_time_s": sim_time, "tick": tick, "attempt": attempt,
        "speed_mps": speed, "rpm": rpm, "gear": gear, "throttle": throttle, "brake": brake, "clutch": clutch,
        "steering_angle_rad": steer, "steering_torque_nm": steer_torque, "boost_bar": boost, "fuel_kg": fuel,
        "water_temp_c": water, "oil_temp_c": oil, "engine_torque_nm": torque,
        "accel_body_mps2": struct.unpack_from("<3f", packet, 100), "angular_velocity_body_rad_s": struct.unpack_from("<3f", packet, 112),
        "attitude_yaw_pitch_roll_rad": struct.unpack_from("<3f", packet, 124), "velocity_body_mps": struct.unpack_from("<3f", packet, 136),
        "position_m": struct.unpack_from("<3f", packet, 148),
        "abs_pressure": struct.unpack_from("<4f", packet, 416), "traction_fraction": struct.unpack_from("<f", packet, 432)[0],
        "air_speed_mps": struct.unpack_from("<f", packet, 436)[0], "dynamic_pressure_pa": struct.unpack_from("<f", packet, 440)[0],
        "front_downforce_n": struct.unpack_from("<f", packet, 444)[0], "rear_downforce_n": struct.unpack_from("<f", packet, 448)[0],
        "drag_n": struct.unpack_from("<f", packet, 452)[0], "aero_beta_rad": struct.unpack_from("<f", packet, 456)[0],
    }
    t["laps_completed"], t["total_laps"] = struct.unpack_from("<ii", packet, 460)
    t["lap_progress"] = struct.unpack_from("<f", packet, 468)[0]
    t["stage_elapsed_s"], t["stage_best_s"] = struct.unpack_from("<dd", packet, 472)
    t["lap_delta_s"], race_state = struct.unpack_from("<fI", packet, 488)
    t["race_flags"], t["race_phase"], t["lights_on"] = race_state & 0xFF, race_state >> 8 & 0xFF, race_state >> 16 & 0xFF
    t["haptic"] = dict(zip(HAPTIC, struct.unpack_from("<8f", packet, 496)))
    t["vehicle"] = packet[528:560].split(b"\0", 1)[0].decode("utf-8", "replace")
    t["stage"] = packet[560:592].split(b"\0", 1)[0].decode("utf-8", "replace")
    t["wheels"] = {}
    for i, name in enumerate(WHEEL_NAMES):
        base = 160 + 64 * i
        values = struct.unpack_from("<14f", packet, base)
        wheel = dict(zip(WHEEL_FIELDS, values))
        wheel["surface"], wheel_flags = struct.unpack_from("<iI", packet, base + 56)
        wheel["contact"] = bool(wheel_flags & 1)
        t["wheels"][name] = wheel
    return t


def read_shared_memory():
    """Copie cohérente : lire sequenceEnd, copier, relire sequenceStart ; recommencer si les deux diffèrent."""
    view = mmap.mmap(-1, 4096, tagname=SHM_NAME, access=mmap.ACCESS_READ)
    while True:
        for _ in range(20):
            end = struct.unpack_from("<I", view, SIZE - 4)[0]
            copy = bytes(view[:SIZE])
            start = struct.unpack_from("<I", copy, 12)[0]
            if start == end:
                yield copy
                break
        else:
            yield b""


def read_udp(address, port):
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.bind((address, port))
    sock.settimeout(2.0)
    while True:
        try:
            yield sock.recv(2048)
        except socket.timeout:
            yield b""


def main(argv):
    as_json = "--json" in argv
    args = [a for a in argv if not a.startswith("--")]
    hz = 10.0
    if "--hz" in argv:
        hz = float(argv[argv.index("--hz") + 1])
        args = [a for a in args if a != argv[argv.index("--hz") + 1]]
    if not args or args[0] not in ("shm", "udp"):
        print(__doc__)
        return 2
    source = read_shared_memory() if args[0] == "shm" else read_udp(args[1] if len(args) > 1 else "127.0.0.1", int(args[2]) if len(args) > 2 else 49444)
    last = 0.0
    for packet in source:
        t = decode(packet)
        if t is None:
            if not as_json:
                print("(aucun paquet valide : jeu éteint, sortie désactivée ou version différente)")
            time.sleep(0.5)
            continue
        now = time.monotonic()
        if now - last < 1.0 / hz:
            continue
        last = now
        if as_json:
            print(json.dumps(t))
        else:
            print(f"#{t['sequence']:>8} {t['vehicle']}@{t['stage']}  {t['speed_mps'] * 3.6:6.1f} km/h  rapport {t['gear']:>2}  {t['rpm']:7.0f} tr/min  "
                  f"gaz {t['throttle']:.2f} frein {t['brake']:.2f}  a(x,y,z) {t['accel_body_mps2'][0]:6.1f} {t['accel_body_mps2'][1]:6.1f} {t['accel_body_mps2'][2]:6.1f} m/s2  "
                  f"tactile pic {t['haptic']['peak']:.2f}  {','.join(t['flags'])}")


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]) or 0)
