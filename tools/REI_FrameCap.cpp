#define INITGUID
#include <windows.h>
#include <evntrace.h>
#include <evntcons.h>
#include <tlhelp32.h>
#include <shellapi.h>
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cstring>
#include <cmath>
#include <string>
#include <vector>
#include <algorithm>
#include <thread>
#include <atomic>
#include <mutex>

// Microsoft-Windows-DXGI: {CA11C036-0102-4A2D-A6AD-F03CFED5D3C9}
static const GUID GUID_DXGI    = {0xCA11C036, 0x0102, 0x4A2D, {0xA6,0xAD,0xF0,0x3C,0xFE,0xD5,0xD3,0xC9}};
// Microsoft-Windows-DxgKrnl: {802EC45A-1E99-4B83-9920-87C98277BA9D}
static const GUID GUID_DXGKRNL = {0x802EC45A, 0x1E99, 0x4B83, {0x99,0x20,0x87,0xC9,0x82,0x77,0xBA,0x9D}};

static std::atomic<DWORD>   g_targetPid{0};
static std::atomic<int64_t> g_recStartQpc{0};
static std::atomic<int64_t> g_recEndQpc{INT64_MAX};
static std::atomic<bool>    g_recordingEnabled{false};
static std::atomic<bool>    g_stopFlag{false};
static double g_qpcFreq = 1.0;

static std::mutex g_mtx;
static std::vector<int64_t> g_dxgiStarts;
static std::vector<int64_t> g_dxgkrnlPresents;

static int64_t qpc_now() { LARGE_INTEGER t; QueryPerformanceCounter(&t); return t.QuadPart; }

struct Busca { const std::wstring* exe; DWORD pid; LONGLONG area; };
static bool mesmo_exe(DWORD pid, const std::wstring& exe) {
    HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid); if (!h) return false;
    wchar_t c[1024]; DWORD n = 1024; bool ok = QueryFullProcessImageNameW(h, 0, c, &n); CloseHandle(h); if (!ok) return false;
    const wchar_t* b = wcsrchr(c, L'\\'); return !_wcsicmp(b ? b + 1 : c, exe.c_str());
}
static BOOL CALLBACK maior_janela(HWND w, LPARAM l) {
    Busca* b = (Busca*)l; RECT r; DWORD p = 0; if (!IsWindowVisible(w) || !GetWindowRect(w, &r)) return TRUE;
    LONGLONG a = (LONGLONG)(r.right - r.left) * (r.bottom - r.top); if (a <= b->area) return TRUE;
    GetWindowThreadProcessId(w, &p); if (p && mesmo_exe(p, *b->exe)) { b->pid = p; b->area = a; } return TRUE;
}
// launcher e jogo com o mesmo .exe (javaw do TLauncher, Roblox antigo escondido): vale o que esta na frente, ou o de janela maior
static DWORD jogo_de_verdade(const std::wstring& exe) {
    DWORD p = 0; HWND f = GetForegroundWindow(); if (f) GetWindowThreadProcessId(f, &p);
    if (p && mesmo_exe(p, exe)) return p;
    Busca b{ &exe, 0, 0 }; EnumWindows(maior_janela, (LPARAM)&b); return b.pid;
}

static DWORD find_pid_by_name(const std::wstring& exeName) {
    HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
    if (snap == INVALID_HANDLE_VALUE) return 0;
    PROCESSENTRY32W pe{};
    pe.dwSize = sizeof(pe);
    DWORD found = 0;
    if (Process32FirstW(snap, &pe)) {
        do {
            if (_wcsicmp(pe.szExeFile, exeName.c_str()) == 0) {
                found = pe.th32ProcessID;
                break;
            }
        } while (Process32NextW(snap, &pe));
    }
    CloseHandle(snap);
    return found;
}

static void WINAPI OnEvent(PEVENT_RECORD rec) {
    if (!g_recordingEnabled.load(std::memory_order_relaxed)) return;
    DWORD pid = g_targetPid.load(std::memory_order_relaxed);
    if (pid == 0 || rec->EventHeader.ProcessId != pid) return;

    const auto& hdr = rec->EventHeader;
    int64_t ts = hdr.TimeStamp.QuadPart;
    if (ts < g_recStartQpc.load(std::memory_order_relaxed) || ts > g_recEndQpc.load(std::memory_order_relaxed)) return;

    if (memcmp(&hdr.ProviderId, &GUID_DXGI, sizeof(GUID)) == 0) {
        if (hdr.EventDescriptor.Id == 42 || hdr.EventDescriptor.Id == 55) {
            std::lock_guard<std::mutex> lk(g_mtx);
            g_dxgiStarts.push_back(ts);
        }
    } else if (memcmp(&hdr.ProviderId, &GUID_DXGKRNL, sizeof(GUID)) == 0) {
        if (hdr.EventDescriptor.Id == 184) {
            std::lock_guard<std::mutex> lk(g_mtx);
            g_dxgkrnlPresents.push_back(ts);
        }
    }
}

static std::wstring utf8_to_wide(const char* s) {
    int n = MultiByteToWideChar(CP_UTF8, 0, s, -1, nullptr, 0);
    std::wstring w(n > 0 ? n - 1 : 0, L'\0');
    if (n > 1) MultiByteToWideChar(CP_UTF8, 0, s, -1, &w[0], n);
    return w;
}

static BOOL WINAPI CtrlHandler(DWORD) {
    g_stopFlag.store(true);
    return TRUE;
}

int main(int argc, char** argv) {
    std::string procName;
    std::string csvPath;
    std::string jsonPath;
    int durationSec = 60;
    int warmupSec = 5;
    int waitProcSec = 120;
    bool useHotkey = false;

    for (int i = 1; i < argc; ++i) {
        std::string a = argv[i];
        if (a == "--process" && i + 1 < argc) procName = argv[++i];
        else if (a == "--csv" && i + 1 < argc) csvPath = argv[++i];
        else if (a == "--json" && i + 1 < argc) jsonPath = argv[++i];
        else if (a == "--duration" && i + 1 < argc) durationSec = atoi(argv[++i]);
        else if (a == "--warmup" && i + 1 < argc) warmupSec = atoi(argv[++i]);
        else if (a == "--wait" && i + 1 < argc) waitProcSec = atoi(argv[++i]);
        else if (a == "--hotkey") useHotkey = true;
    }

    if (procName.empty()) {
        fprintf(stderr, "Usage: REI_FrameCap.exe --process <game.exe> [--duration 60] [--warmup 5] [--wait 120] [--hotkey] [--csv out.csv] [--json out.json]\n");
        return 2;
    }

    SetConsoleCtrlHandler(CtrlHandler, TRUE);
    LARGE_INTEGER fq; QueryPerformanceFrequency(&fq);
    g_qpcFreq = (double)fq.QuadPart;

    std::wstring wProc = utf8_to_wide(procName.c_str());
    { int n = 0; LPWSTR* w = CommandLineToArgvW(GetCommandLineW(), &n); for (int i = 1; w && i + 1 < n; ++i) if (!wcscmp(w[i], L"--process")) wProc = w[i + 1]; if (w) LocalFree(w); } // nome com acento chega quebrado pelo argv
    fprintf(stderr, "[REI_FrameCap] Waiting for process %s (max %ds)...\n", procName.c_str(), waitProcSec);
    DWORD pid = 0;
    for (int i = 0; i < waitProcSec * 4 && !g_stopFlag.load(); ++i) {
        pid = find_pid_by_name(wProc);
        if (pid != 0) break;
        Sleep(250);
    }
    if (pid == 0) {
        fprintf(stderr, "[REI_FrameCap] Process %s not found within %ds.\n", procName.c_str(), waitProcSec);
        return 3;
    }
    g_targetPid.store(pid);
    fprintf(stderr, "[REI_FrameCap] Attached ETW target %s (PID %lu).\n", procName.c_str(), (unsigned long)pid);

    // Inicia a sessão ETW em tempo real
    const wchar_t* sessName = L"REI_FRAMECAP_ETW";
    size_t propSize = sizeof(EVENT_TRACE_PROPERTIES) + 256;
    auto* props = (EVENT_TRACE_PROPERTIES*)calloc(1, propSize);
    auto initProps = [&]() {
        memset(props, 0, propSize);
        props->Wnode.BufferSize = (ULONG)propSize;
        props->Wnode.Flags = WNODE_FLAG_TRACED_GUID;
        props->Wnode.ClientContext = 1; // QPC raw clock
        props->LogFileMode = EVENT_TRACE_REAL_TIME_MODE;
        props->BufferSize = 64;
        props->MinimumBuffers = 8;
        props->MaximumBuffers = 64;
        props->LoggerNameOffset = sizeof(EVENT_TRACE_PROPERTIES);
    };

    initProps();
    ControlTraceW(0, sessName, props, EVENT_TRACE_CONTROL_STOP);
    initProps();
    TRACEHANDLE hSess = 0;
    ULONG st = StartTraceW(&hSess, sessName, props);
    if (st != ERROR_SUCCESS) {
        fprintf(stderr, "[REI_FrameCap] StartTraceW failed with error %lu (run as Administrator!).\n", st);
        free(props);
        return 4;
    }
    EnableTraceEx2(hSess, &GUID_DXGI,    EVENT_CONTROL_CODE_ENABLE_PROVIDER, TRACE_LEVEL_INFORMATION, 0xFFFFFFFFFFFFFFFFULL, 0, 0, nullptr);
    EnableTraceEx2(hSess, &GUID_DXGKRNL, EVENT_CONTROL_CODE_ENABLE_PROVIDER, TRACE_LEVEL_INFORMATION, 0x1ULL, 0, 0, nullptr);

    EVENT_TRACE_LOGFILEW log{};
    log.LoggerName = (LPWSTR)sessName;
    log.ProcessTraceMode = PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD | PROCESS_TRACE_MODE_RAW_TIMESTAMP;
    log.EventRecordCallback = OnEvent;
    TRACEHANDLE hTrace = OpenTraceW(&log);
    if (hTrace == INVALID_PROCESSTRACE_HANDLE) {
        fprintf(stderr, "[REI_FrameCap] OpenTraceW failed (%lu).\n", GetLastError());
        ControlTraceW(hSess, sessName, props, EVENT_TRACE_CONTROL_STOP);
        free(props);
        return 5;
    }

    std::thread consumer([&]() { ProcessTrace(&hTrace, 1, nullptr, nullptr); });

    if (useHotkey) {
        fprintf(stderr, "[REI_FrameCap] Press [F10] in-game to START recording (%ds max; press [F10] again to stop early)...\n", durationSec);
        while (!g_stopFlag.load()) {
            if (GetAsyncKeyState(VK_F10) & 0x8000) {
                while (GetAsyncKeyState(VK_F10) & 0x8000) Sleep(20);
                break;
            }
            if (find_pid_by_name(wProc) == 0) { g_stopFlag.store(true); break; }
            Sleep(50);
        }
    } else if (warmupSec > 0) {
        fprintf(stderr, "[REI_FrameCap] Warming up %ds before capture...\n", warmupSec);
        for (int i = 0; i < warmupSec * 10 && !g_stopFlag.load(); ++i) {
            if (find_pid_by_name(wProc) == 0) { g_stopFlag.store(true); break; }
            Sleep(100);
        }
    }

    if (!g_stopFlag.load()) {
        // Confere o PID de novo, caso o launcher tenha aberto um processo filho
        DWORD curPid = jogo_de_verdade(wProc); if (!curPid) curPid = find_pid_by_name(wProc);
        if (curPid) g_targetPid.store(curPid);
        fprintf(stderr, "[REI_FrameCap] Recording %s (PID %lu) for %ds...\n", procName.c_str(), (unsigned long)g_targetPid.load(), durationSec);
        g_recStartQpc.store(qpc_now());
        g_recEndQpc.store(INT64_MAX);
        g_recordingEnabled.store(true);
        DWORD tStart = GetTickCount();
        while (!g_stopFlag.load() && (int)((GetTickCount() - tStart) / 1000) < durationSec) {
            if (useHotkey && (GetAsyncKeyState(VK_F10) & 0x8000)) {
                while (GetAsyncKeyState(VK_F10) & 0x8000) Sleep(20);
                break;
            }
            if (find_pid_by_name(wProc) == 0) break;
            Sleep(50);
        }
        g_recEndQpc.store(qpc_now());
    }

    // Esvazia e fecha a sessão ETW sem perder os eventos em buffer dentro da janela QPC [Início, Fim]
    ControlTraceW(hSess, sessName, props, EVENT_TRACE_CONTROL_FLUSH);
    Sleep(300);
    ControlTraceW(hSess, sessName, props, EVENT_TRACE_CONTROL_STOP);
    CloseTrace(hTrace);
    consumer.join();
    g_recordingEnabled.store(false);
    free(props);

    const char* srcProv = "DXGI";
    std::vector<int64_t> ts;
    {
        std::lock_guard<std::mutex> lk(g_mtx);
        if (g_dxgiStarts.size() >= g_dxgkrnlPresents.size() && g_dxgiStarts.size() >= 10) {
            ts = std::move(g_dxgiStarts);
            srcProv = "DXGI_PresentStart";
        } else {
            ts = std::move(g_dxgkrnlPresents);
            srcProv = "DxgKrnl_PresentInfo";
        }
    }

    if (ts.size() < 10) {
        fprintf(stderr, "[REI_FrameCap] Not enough frames captured (%zu).\n", ts.size());
        return 6;
    }

    std::sort(ts.begin(), ts.end());
    std::vector<double> fts;
    fts.reserve(ts.size() - 1);
    int64_t t0 = ts.front();

    FILE* fcsv = csvPath.empty() ? nullptr : fopen(csvPath.c_str(), "w");
    if (fcsv) fprintf(fcsv, "FrameIndex,TimeSec,FrameTimeMs\n");
    for (size_t i = 1; i < ts.size(); ++i) {
        double dtMs = ((double)(ts[i] - ts[i - 1]) / g_qpcFreq) * 1000.0;
        if (dtMs > 0.05 && dtMs < 10000.0) {
            fts.push_back(dtMs);
            if (fcsv) {
                double tSec = (double)(ts[i] - t0) / g_qpcFreq;
                fprintf(fcsv, "%zu,%.6f,%.4f\n", fts.size(), tSec, dtMs);
            }
        }
    }
    if (fcsv) fclose(fcsv);

    if (fts.size() < 10) {
        fprintf(stderr, "[REI_FrameCap] Not enough valid frametimes (%zu).\n", fts.size());
        return 7;
    }

    double elapsedSec = (double)(ts.back() - ts.front()) / g_qpcFreq;
    std::vector<double> sorted = fts;
    std::sort(sorted.begin(), sorted.end());
    size_t n = sorted.size();

    double sum = 0.0;
    size_t stut16 = 0, stut25 = 0, stut50 = 0;
    for (double v : sorted) {
        sum += v;
        if (v > 16.667) stut16++;
        if (v > 25.0)   stut25++;
        if (v > 50.0)   stut50++;
    }
    double avgFt = sum / (double)n;
    double p50   = sorted[(size_t)(n * 0.50)];
    double p95   = sorted[std::min(n - 1, (size_t)(n * 0.95))];
    double p99   = sorted[std::min(n - 1, (size_t)(n * 0.99))];
    double p999  = sorted[std::min(n - 1, (size_t)(n * 0.999))];
    double maxFt = sorted.back();

    // 1% Low e 0,1% Low padrão = média dos 1% / 0,1% quadros mais lentos
    size_t c1  = std::max<size_t>(1, (size_t)std::ceil(n * 0.01));
    size_t c01 = std::max<size_t>(1, (size_t)std::ceil(n * 0.001));
    double s1 = 0.0;  for (size_t i = n - c1;  i < n; ++i) s1  += sorted[i];
    double s01 = 0.0; for (size_t i = n - c01; i < n; ++i) s01 += sorted[i];
    double avg1LowFt  = s1 / (double)c1;
    double avg01LowFt = s01 / (double)c01;

    // o FPS de cada 2 segundos, para o app desenhar a curva do voo. O pedaço que sobra no fim não entra
    std::string linha;
    {
        std::vector<int> q((size_t)(elapsedSec / 2.0), 0);
        for (int64_t t : ts) { size_t k = (size_t)((double)(t - t0) / g_qpcFreq / 2.0); if (k < q.size()) q[k]++; }
        if (q.size() >= 8 && q.size() <= 300) { linha = ",\n  \"linha\": ["; for (size_t i = 0; i < q.size(); ++i) { char x[16]; snprintf(x, sizeof(x), i ? ",%.1f" : "%.1f", q[i] / 2.0); linha += x; } linha += "]"; }
    }

    char buf[4096];
    snprintf(buf, sizeof(buf),
        "{\n"
        "  \"process\": \"%s\",\n"
        "  \"provider\": \"%s\",\n"
        "  \"frames\": %zu,\n"
        "  \"duration_s\": %.2f,\n"
        "  \"avg_fps\": %.2f,\n"
        "  \"one_pct_low_fps\": %.2f,\n"
        "  \"point_one_pct_low_fps\": %.2f,\n"
        "  \"avg_frametime_ms\": %.3f,\n"
        "  \"p50_frametime_ms\": %.3f,\n"
        "  \"p95_frametime_ms\": %.3f,\n"
        "  \"p99_frametime_ms\": %.3f,\n"
        "  \"p999_frametime_ms\": %.3f,\n"
        "  \"max_frametime_ms\": %.3f,\n"
        "  \"stutters_over_16_7ms\": %zu,\n"
        "  \"stutters_over_25ms\": %zu,\n"
        "  \"stutters_over_50ms\": %zu"
        "%s\n}\n",
        procName.c_str(), srcProv, n, elapsedSec,
        1000.0 / avgFt, 1000.0 / avg1LowFt, 1000.0 / avg01LowFt,
        avgFt, p50, p95, p99, p999, maxFt,
        stut16, stut25, stut50, linha.c_str()
    );

    printf("%s", buf);
    if (!jsonPath.empty()) {
        FILE* fj = fopen(jsonPath.c_str(), "w");
        if (fj) { fputs(buf, fj); fclose(fj); }
    }
    return 0;
}
