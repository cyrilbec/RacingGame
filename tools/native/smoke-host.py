"""Fumee de la DLL native : rg_api_version, rg_host_create non nul, 10 rg_host_tick, rg_host_destroy ; code 0 si tout passe.

Usage : python -I tools/native/smoke-host.py [--dll chemin] [--content content]
Lancer apres tools/native/publish-host.ps1 (DLL dans artifacts/native/bin). Sans audio, sans fenetre, derniere partie du dossier utilisateur.
"""
import argparse
import ctypes
import os
import sys


class HostOptions(ctypes.Structure):
    _fields_ = [
        ("struct_size", ctypes.c_uint32), ("content_root", ctypes.c_char_p), ("user_data_dir", ctypes.c_char_p),
        ("vehicle_id", ctypes.c_char_p), ("stage_id", ctypes.c_char_p), ("replay_path", ctypes.c_char_p),
        ("window_handle", ctypes.c_void_p), ("engine", ctypes.c_uint8), ("audio", ctypes.c_uint8),
        ("focused", ctypes.c_uint8), ("owns_user_data", ctypes.c_uint8), ("is_key_down", ctypes.c_void_p),
        ("log", ctypes.c_void_p), ("user", ctypes.c_void_p), ("session_path", ctypes.c_char_p),
        ("link_name", ctypes.c_char_p), ("offline_step", ctypes.c_uint8), ("replay_cameras", ctypes.c_uint8),
    ]


def main() -> int:
    root = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
    parser = argparse.ArgumentParser()
    parser.add_argument("--dll", default=os.path.join(root, "artifacts", "native", "bin", "RacingGame.Host.Native.dll"))
    parser.add_argument("--content", default=os.path.join(root, "content"))
    args = parser.parse_args()
    os.add_dll_directory(os.path.dirname(args.dll))
    lib = ctypes.CDLL(args.dll)
    lib.rg_api_version.restype = ctypes.c_int32
    version = lib.rg_api_version()
    print("rg_api_version", version)
    options = HostOptions()
    options.struct_size = ctypes.sizeof(HostOptions)
    options.content_root = args.content.encode()
    options.engine = 1
    options.focused = 1
    handle = ctypes.c_void_p()
    code = lib.rg_host_create(ctypes.byref(options), ctypes.byref(handle))
    if code != 0 or not handle.value:
        buffer = ctypes.create_string_buffer(1024)
        lib.rg_last_error(buffer, 1024)
        print("rg_host_create a echoue :", code, buffer.value.decode(errors="replace"))
        return 1
    try:
        view = ctypes.create_string_buffer(lib.rg_frame_view_size())
        lib.rg_host_tick.argtypes = [ctypes.c_void_p, ctypes.c_double, ctypes.c_void_p]
        if lib.rg_host_start(handle) != 0:
            print("rg_host_start a echoue")
            return 1
        for i in range(10):
            code = lib.rg_host_tick(handle, 1.0 / 60.0, view)
            if code != 0:
                print("rg_host_tick", i, "a echoue :", code)
                return 1
    finally:
        lib.rg_host_destroy.argtypes = [ctypes.c_void_p]
        lib.rg_host_destroy(handle)
    print("fumee ok")
    return 0


if __name__ == "__main__":
    sys.exit(main())
