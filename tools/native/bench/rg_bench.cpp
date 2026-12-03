// Banc C++ de l'hote natif (plan 38, contrat-banc.md) : --diag (empreinte) et --drive (fenetre Win32).
#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <type_traits>
#include <string>
#pragma warning(disable : 4121)  // en-tete genere (pack 1)
#include "rg_host.h"
#include "rg_win_keys.h"

// Les exports sont declares dllimport ; on charge par GetProcAddress sous des noms locaux.
static int32_t (*p_api_version)(void);
static int32_t (*p_frame_view_size)(void);
static int32_t (*p_create)(const rg_host_options*, rg_host**);
static int32_t (*p_start)(rg_host*);
static int32_t (*p_tick)(rg_host*, double, rg_frame_view*);
static int32_t (*p_notify_key)(rg_host*, int32_t);
static int32_t (*p_set_focused)(rg_host*, int32_t);
static int32_t (*p_next_event)(rg_host*, rg_host_event*);
static void (*p_destroy)(rg_host*);
static int32_t (*p_last_error)(char*, int32_t);
static int32_t (*p_diag_hash)(const char*, const char*, const char*, int32_t, uint64_t*);

static void PrintError(const char* what, int32_t code) {
    char buf[1024] = {};
    p_last_error(buf, sizeof buf);
    std::fprintf(stderr, "%s : code %d : %s\n", what, code, buf);
}

static bool LoadApi() {
    wchar_t path[MAX_PATH];
    GetModuleFileNameW(nullptr, path, MAX_PATH);
    std::wstring dir(path);
    dir.resize(dir.find_last_of(L"\\/") + 1);
    HMODULE dll = LoadLibraryW((dir + L"RacingGame.Host.Native.dll").c_str());
    if (!dll) { std::fprintf(stderr, "LoadLibrary a echoue (%lu)\n", GetLastError()); return false; }
    bool ok = true;
    auto load = [&](auto& fn, const char* name) {
        fn = reinterpret_cast<std::remove_reference_t<decltype(fn)>>(GetProcAddress(dll, name));
        if (!fn) { std::fprintf(stderr, "export absent : %s\n", name); ok = false; }
    };
    load(p_api_version, "rg_api_version");
    load(p_frame_view_size, "rg_frame_view_size");
    load(p_create, "rg_host_create");
    load(p_start, "rg_host_start");
    load(p_tick, "rg_host_tick");
    load(p_notify_key, "rg_host_notify_key");
    load(p_set_focused, "rg_host_set_focused");
    load(p_next_event, "rg_host_next_event");
    load(p_destroy, "rg_host_destroy");
    load(p_last_error, "rg_last_error");
    load(p_diag_hash, "rg_diag_solver_hash");
    return ok;
}

static rg_host* g_host = nullptr;
static bool g_quit = false;

static LRESULT CALLBACK WndProc(HWND h, UINT m, WPARAM w, LPARAM l) {
    switch (m) {
    case WM_KEYDOWN:
        if (!(l & (1 << 30)) && g_host) {   // pas de repetition
            if (int32_t k = rg_win_key_from_vk((int)w)) p_notify_key(g_host, k);
        }
        if (w == VK_ESCAPE) g_quit = true;
        return 0;
    case WM_ACTIVATE:
        if (g_host) p_set_focused(g_host, LOWORD(w) != WA_INACTIVE ? 1 : 0);
        return 0;
    case WM_CLOSE: g_quit = true; return 0;
    case WM_DESTROY: g_quit = true; return 0;
    }
    return DefWindowProcW(h, m, w, l);
}

static int32_t IsKeyDown(int32_t key, void*) {
    int vk = rg_win_vk_from_key(key);
    return vk && (GetAsyncKeyState(vk) & 0x8000) ? 1 : 0;
}
static void LogCb(int32_t level, const char* msg, void*) { std::printf("[log %d] %s\n", level, msg); }

static int Drive(const std::string& content, const std::string& vehicle, const std::string& stage, double seconds) {
    WNDCLASSW wc = {};
    wc.lpfnWndProc = WndProc; wc.hInstance = GetModuleHandleW(nullptr);
    wc.lpszClassName = L"rg_bench"; wc.hCursor = LoadCursorW(nullptr, MAKEINTRESOURCEW(32512));
    RegisterClassW(&wc);
    HWND hwnd = CreateWindowExW(0, L"rg_bench", L"rg_bench", WS_OVERLAPPEDWINDOW | WS_VISIBLE,
                                CW_USEDEFAULT, CW_USEDEFAULT, 800, 200, nullptr, nullptr, wc.hInstance, nullptr);
    if (!hwnd) { std::fprintf(stderr, "CreateWindowExW a echoue\n"); return 1; }

    rg_host_options o = {};
    o.struct_size = sizeof o;
    o.content_root = content.c_str(); o.vehicle_id = vehicle.c_str(); o.stage_id = stage.c_str();
    o.window_handle = hwnd; o.engine = 1; o.audio = 1; o.focused = 1;
    o.is_key_down = IsKeyDown; o.log = LogCb;
    int32_t rc = p_create(&o, &g_host);
    if (rc < 0) { PrintError("rg_host_create", rc); return 1; }
    rc = p_start(g_host);
    if (rc < 0) { PrintError("rg_host_start", rc); p_destroy(g_host); return 1; }

    static rg_frame_view view;
    LARGE_INTEGER freq, last, begin, lastTitle; QueryPerformanceFrequency(&freq);
    QueryPerformanceCounter(&last); begin = last; lastTitle = last;
    double tickUs = 0; long long tickCount = 0;
    int exitCode = 0;
    while (!g_quit) {
        MSG msg;
        while (PeekMessageW(&msg, nullptr, 0, 0, PM_REMOVE)) { TranslateMessage(&msg); DispatchMessageW(&msg); }
        LARGE_INTEGER now; QueryPerformanceCounter(&now);
        double dt = double(now.QuadPart - last.QuadPart) / double(freq.QuadPart);
        last = now;
        rc = p_tick(g_host, dt, &view);
        LARGE_INTEGER after; QueryPerformanceCounter(&after);
        tickUs += double(after.QuadPart - now.QuadPart) * 1e6 / double(freq.QuadPart); ++tickCount;
        if (rc < 0) { PrintError("rg_host_tick", rc); exitCode = 1; break; }
        rg_host_event ev;
        while (p_next_event(g_host, &ev) == 1)
            std::printf("evenement : kind=%d action=%d value=%f texte=%.64s\n", ev.kind, ev.action, ev.value, (const char*)&ev.text);
        if (double(after.QuadPart - lastTitle.QuadPart) / double(freq.QuadPart) >= 0.25) {
            lastTitle = after;
            wchar_t title[128];
            swprintf(title, 128, L"rg_bench - %.1f km/h - tick %lld", view.dynamics.speed_mps * 3.6, (long long)view.tick);
            SetWindowTextW(hwnd, title);
        }
        if (seconds > 0 && double(after.QuadPart - begin.QuadPart) / double(freq.QuadPart) >= seconds) break;
        Sleep(1);
    }
    std::printf("temps moyen rg_host_tick : %.1f us (%lld appels)\n", tickCount ? tickUs / tickCount : 0.0, tickCount);
    p_destroy(g_host); g_host = nullptr;
    DestroyWindow(hwnd);
    return exitCode;
}

int main(int argc, char** argv) {
    bool diag = false, drive = false;
    std::string content, vehicle = "porsche_992_gt3_cup", stage = "imola_2024";
    int steps = 20000; double seconds = 0;
    for (int i = 1; i < argc; ++i) {
        std::string a = argv[i];
        auto next = [&]() -> const char* { return i + 1 < argc ? argv[++i] : ""; };
        if (a == "--diag") diag = true;
        else if (a == "--drive") drive = true;
        else if (a == "--content") content = next();
        else if (a == "--vehicle") vehicle = next();
        else if (a == "--stage") stage = next();
        else if (a == "--steps") steps = std::atoi(next());
        else if (a == "--seconds") seconds = std::atof(next());
    }
    if (diag == drive || content.empty()) {
        std::fprintf(stderr, "usage : rg_bench (--diag [--steps N] | --drive [--vehicle id] [--stage id] [--seconds S]) --content <dossier>\n");
        return 2;
    }
    if (!LoadApi()) return 2;
    if (p_api_version() != RG_API_VERSION || p_frame_view_size() != (int32_t)sizeof(rg_frame_view)) {
        std::fprintf(stderr, "version ou taille incompatible : api %d, frame_view %d / %d\n",
                     p_api_version(), p_frame_view_size(), (int)sizeof(rg_frame_view));
        return 2;
    }
    if (diag) {
        uint64_t h = 0;
        int32_t rc = p_diag_hash(content.c_str(), vehicle.c_str(), stage.c_str(), steps, &h);
        if (rc < 0) { PrintError("rg_diag_solver_hash", rc); return 1; }
        std::printf("solver_hash=%016llx\n", (unsigned long long)h);
        return 0;
    }
    return Drive(content, vehicle, stage, seconds);
}
