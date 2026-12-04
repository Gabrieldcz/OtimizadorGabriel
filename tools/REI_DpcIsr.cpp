// REI_DpcIsr — tempo de DPC/ISR por driver e por nucleo via NT Kernel Logger (ETW classico PerfInfo).
// Equivalente ao "DPC/ISR Duration by Module" do xperf/WPA e ao LatencyMon, sem instalar nada.
// Uso: REI_DpcIsr.exe [--duration 60] [--json out.json] [--label texto]
#define INITGUID
#include <windows.h>
#include <evntrace.h>
#include <evntcons.h>
#include <psapi.h>
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cstring>
#include <string>
#include <vector>
#include <algorithm>
#include <thread>
#include <atomic>

static const GUID kPerfInfoGuid    = {0xce1dbfb4,0x137e,0x4da6,{0x87,0xb0,0x3f,0x59,0xaa,0x10,0x2c,0xbc}};
static const GUID kSystemTraceGuid = {0x9e814aad,0x3204,0x11d2,{0x9a,0x82,0x00,0x60,0x08,0xa8,0x69,0x39}};

static const int MAXCPU = 64;
struct Stat {
    uint64_t n = 0; double totUs = 0, maxUs = 0;
    uint64_t o100 = 0, o250 = 0, o500 = 0, o1000 = 0;
    uint64_t cpuN[MAXCPU] = {}; double cpuUs[MAXCPU] = {};
    void add(double us, int cpu) {
        n++; totUs += us; if (us > maxUs) maxUs = us;
        if (us > 100) o100++; if (us > 250) o250++; if (us > 500) o500++; if (us > 1000) o1000++;
        if (cpu >= 0 && cpu < MAXCPU) { cpuN[cpu]++; cpuUs[cpu] += us; }
    }
};
struct Mod { uint64_t base; std::string name; };

static std::vector<Mod>  g_mods;
static std::vector<Stat> g_dpc, g_isr;           // indice = modulo; ultimo = desconhecido
static Stat g_allDpc, g_allIsr;
static uint64_t g_hist[2][9] = {};               // <5,<10,<25,<50,<100,<250,<500,<1000,>=1000 us
static double g_tickToUs = 0.1;
static std::atomic<int64_t> g_t0{INT64_MAX}, g_t1{INT64_MAX};
static int g_ncpu = 16;

static void enable_priv(const wchar_t* name) {
    HANDLE tok;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, &tok)) return;
    TOKEN_PRIVILEGES tp{}; tp.PrivilegeCount = 1;
    if (LookupPrivilegeValueW(nullptr, name, &tp.Privileges[0].Luid)) {
        tp.Privileges[0].Attributes = SE_PRIVILEGE_ENABLED;
        AdjustTokenPrivileges(tok, FALSE, &tp, 0, nullptr, nullptr);
    }
    CloseHandle(tok);
}

static void load_modules() {
    LPVOID bases[2048]; DWORD needed = 0;
    if (!EnumDeviceDrivers(bases, sizeof(bases), &needed)) return;
    int cnt = (int)(needed / sizeof(LPVOID)); if (cnt > 2048) cnt = 2048;
    for (int i = 0; i < cnt; ++i) {
        char nm[MAX_PATH] = {};
        if (bases[i] && GetDeviceDriverBaseNameA(bases[i], nm, MAX_PATH))
            g_mods.push_back({(uint64_t)bases[i], nm});
    }
    std::sort(g_mods.begin(), g_mods.end(), [](const Mod& a, const Mod& b) { return a.base < b.base; });
    g_dpc.resize(g_mods.size() + 1); g_isr.resize(g_mods.size() + 1);
}

static size_t find_mod(uint64_t addr) {
    if (g_mods.empty() || addr < g_mods.front().base) return g_mods.size();
    size_t lo = 0, hi = g_mods.size() - 1;
    while (lo < hi) { size_t mid = (lo + hi + 1) / 2; if (g_mods[mid].base <= addr) lo = mid; else hi = mid - 1; }
    if (addr - g_mods[lo].base > 0x4000000ULL) return g_mods.size(); // >64 MB do inicio: nao confiavel
    return lo;
}

static int bucket(double us) {
    const double lim[8] = {5, 10, 25, 50, 100, 250, 500, 1000};
    for (int i = 0; i < 8; ++i) if (us < lim[i]) return i;
    return 8;
}

static void WINAPI OnEvent(PEVENT_RECORD r) {
    if (memcmp(&r->EventHeader.ProviderId, &kPerfInfoGuid, sizeof(GUID)) != 0) return;
    UCHAR op = r->EventHeader.EventDescriptor.Opcode;
    bool isr = (op == 67 || op == 50), dpc = (op == 66 || op == 68 || op == 69); // 50 = ISR-MSI (GPU/NVMe/NIC/xHCI)
    if (!isr && !dpc) return;
    if (r->UserDataLength < 16) return;
    int64_t ts = r->EventHeader.TimeStamp.QuadPart;
    if (ts < g_t0.load(std::memory_order_relaxed) || ts > g_t1.load(std::memory_order_relaxed)) return;
    uint64_t init, routine;
    memcpy(&init, r->UserData, 8);
    memcpy(&routine, (const char*)r->UserData + 8, 8);
    double us = (double)(ts - (int64_t)init) * g_tickToUs;
    if (us < 0 || us > 1e6) return;
    int cpu = r->BufferContext.ProcessorNumber;
    size_t m = find_mod(routine);
    if (dpc) { g_dpc[m].add(us, cpu); g_allDpc.add(us, cpu); g_hist[0][bucket(us)]++; }
    else     { g_isr[m].add(us, cpu); g_allIsr.add(us, cpu); g_hist[1][bucket(us)]++; }
}

static std::string jesc(const std::string& s) { std::string o; for (char c : s) { if (c == '"' || c == '\\') o += '\\'; o += c; } return o; }

int main(int argc, char** argv) {
    int dur = 60; std::string jsonPath, label = "";
    for (int i = 1; i < argc; ++i) {
        std::string a = argv[i];
        if (a == "--duration" && i + 1 < argc) dur = atoi(argv[++i]);
        else if (a == "--json" && i + 1 < argc) jsonPath = argv[++i];
        else if (a == "--label" && i + 1 < argc) label = argv[++i];
    }
    SYSTEM_INFO si; GetSystemInfo(&si); g_ncpu = (int)si.dwNumberOfProcessors; if (g_ncpu > MAXCPU) g_ncpu = MAXCPU;
    LARGE_INTEGER fq; QueryPerformanceFrequency(&fq); g_tickToUs = 1e6 / (double)fq.QuadPart;

    enable_priv(L"SeDebugPrivilege");
    enable_priv(L"SeSystemProfilePrivilege");
    load_modules();
    if (g_mods.empty()) { fprintf(stderr, "[REI_DpcIsr] EnumDeviceDrivers sem enderecos (precisa de admin).\n"); return 2; }

    size_t psz = sizeof(EVENT_TRACE_PROPERTIES) + 1024;
    auto* p = (EVENT_TRACE_PROPERTIES*)calloc(1, psz);
    auto init = [&]() {
        memset(p, 0, psz);
        p->Wnode.BufferSize = (ULONG)psz; p->Wnode.Flags = WNODE_FLAG_TRACED_GUID;
        p->Wnode.Guid = kSystemTraceGuid; p->Wnode.ClientContext = 1; // QPC
        p->LogFileMode = EVENT_TRACE_REAL_TIME_MODE;
        p->EnableFlags = EVENT_TRACE_FLAG_DPC | EVENT_TRACE_FLAG_INTERRUPT;
        p->BufferSize = 1024; p->MinimumBuffers = 64; p->MaximumBuffers = 1024; p->FlushTimer = 1;
        p->LoggerNameOffset = sizeof(EVENT_TRACE_PROPERTIES);
    };
    TRACEHANDLE hs = 0; init();
    ULONG st = StartTraceW(&hs, KERNEL_LOGGER_NAMEW, p);
    if (st == ERROR_ALREADY_EXISTS) { init(); ControlTraceW(0, KERNEL_LOGGER_NAMEW, p, EVENT_TRACE_CONTROL_STOP); Sleep(300); init(); st = StartTraceW(&hs, KERNEL_LOGGER_NAMEW, p); }
    if (st != ERROR_SUCCESS) { fprintf(stderr, "[REI_DpcIsr] StartTrace falhou: %lu\n", st); return 3; }

    EVENT_TRACE_LOGFILEW lf{};
    lf.LoggerName = (LPWSTR)KERNEL_LOGGER_NAMEW;
    lf.ProcessTraceMode = PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD | PROCESS_TRACE_MODE_RAW_TIMESTAMP;
    lf.EventRecordCallback = OnEvent;
    TRACEHANDLE ht = OpenTraceW(&lf);
    if (ht == INVALID_PROCESSTRACE_HANDLE) { init(); ControlTraceW(hs, KERNEL_LOGGER_NAMEW, p, EVENT_TRACE_CONTROL_STOP); fprintf(stderr, "[REI_DpcIsr] OpenTrace falhou\n"); return 4; }
    std::thread th([&]() { ProcessTrace(&ht, 1, nullptr, nullptr); });

    Sleep(500); // deixa a sessao estabilizar
    LARGE_INTEGER t; QueryPerformanceCounter(&t); g_t0 = t.QuadPart; int64_t t0 = t.QuadPart;
    fprintf(stderr, "[REI_DpcIsr] Medindo DPC/ISR por %d s...\n", dur);
    Sleep((DWORD)dur * 1000);
    QueryPerformanceCounter(&t); g_t1 = t.QuadPart; int64_t t1 = t.QuadPart;

    init(); ControlTraceW(hs, KERNEL_LOGGER_NAMEW, p, EVENT_TRACE_CONTROL_FLUSH);
    Sleep(1500);
    init(); ControlTraceW(hs, KERNEL_LOGGER_NAMEW, p, EVENT_TRACE_CONTROL_QUERY);
    ULONG lost = p->EventsLost, rtLost = p->RealTimeBuffersLost;
    init(); ControlTraceW(hs, KERNEL_LOGGER_NAMEW, p, EVENT_TRACE_CONTROL_STOP);
    th.join(); CloseTrace(ht);

    double secs = (double)(t1 - t0) * g_tickToUs / 1e6;
    struct Row { std::string name; const Stat* s; const char* kind; };
    std::vector<Row> rows;
    for (size_t i = 0; i <= g_mods.size(); ++i) {
        std::string nm = i < g_mods.size() ? g_mods[i].name : "(desconhecido)";
        if (g_dpc[i].n) rows.push_back({nm, &g_dpc[i], "DPC"});
        if (g_isr[i].n) rows.push_back({nm, &g_isr[i], "ISR"});
    }
    std::sort(rows.begin(), rows.end(), [](const Row& a, const Row& b) { return a.s->totUs > b.s->totUs; });

    printf("== REI_DpcIsr %s | %.1f s | eventos perdidos=%lu buffers RT perdidos=%lu ==\n", label.c_str(), secs, lost, rtLost);
    printf("TOTAL DPC: n=%llu  %.3f%% de 1 nucleo  max=%.1f us  >100us=%llu >250us=%llu >500us=%llu >1ms=%llu\n",
        (unsigned long long)g_allDpc.n, g_allDpc.totUs / (secs * 1e4), g_allDpc.maxUs,
        (unsigned long long)g_allDpc.o100, (unsigned long long)g_allDpc.o250, (unsigned long long)g_allDpc.o500, (unsigned long long)g_allDpc.o1000);
    printf("TOTAL ISR: n=%llu  %.3f%% de 1 nucleo  max=%.1f us  >100us=%llu >250us=%llu >500us=%llu >1ms=%llu\n",
        (unsigned long long)g_allIsr.n, g_allIsr.totUs / (secs * 1e4), g_allIsr.maxUs,
        (unsigned long long)g_allIsr.o100, (unsigned long long)g_allIsr.o250, (unsigned long long)g_allIsr.o500, (unsigned long long)g_allIsr.o1000);
    printf("%-22s %-4s %9s %10s %8s %9s %6s %6s %6s  CPUs(top)\n", "modulo", "tipo", "n", "total_ms", "med_us", "max_us", ">100", ">500", ">1ms");
    for (size_t k = 0; k < rows.size() && k < 25; ++k) {
        const Stat* s = rows[k].s;
        std::vector<std::pair<uint64_t,int>> c; for (int i = 0; i < g_ncpu; ++i) if (s->cpuN[i]) c.push_back({s->cpuN[i], i});
        std::sort(c.rbegin(), c.rend());
        std::string cs; for (size_t j = 0; j < c.size() && j < 4; ++j) { char b[32]; snprintf(b, 32, "%d:%.0f%% ", c[j].second, 100.0 * c[j].first / s->n); cs += b; }
        printf("%-22s %-4s %9llu %10.2f %8.2f %9.1f %6llu %6llu %6llu  %s\n", rows[k].name.c_str(), rows[k].kind,
            (unsigned long long)s->n, s->totUs / 1000.0, s->totUs / s->n, s->maxUs,
            (unsigned long long)s->o100, (unsigned long long)s->o500, (unsigned long long)s->o1000, cs.c_str());
    }
    printf("Por CPU (DPC+ISR ms | n):");
    for (int i = 0; i < g_ncpu; ++i) printf(" [%d] %.1f|%llu", i, (g_allDpc.cpuUs[i] + g_allIsr.cpuUs[i]) / 1000.0, (unsigned long long)(g_allDpc.cpuN[i] + g_allIsr.cpuN[i]));
    printf("\n");

    if (!jsonPath.empty()) {
        FILE* f = fopen(jsonPath.c_str(), "w");
        if (f) {
            auto statj = [&](const Stat& s) {
                fprintf(f, "{\"n\":%llu,\"total_ms\":%.3f,\"avg_us\":%.3f,\"max_us\":%.2f,\"over100\":%llu,\"over250\":%llu,\"over500\":%llu,\"over1000\":%llu,\"pct_one_core\":%.4f,\"cpu_n\":[",
                    (unsigned long long)s.n, s.totUs / 1000.0, s.n ? s.totUs / s.n : 0.0, s.maxUs,
                    (unsigned long long)s.o100, (unsigned long long)s.o250, (unsigned long long)s.o500, (unsigned long long)s.o1000, s.totUs / (secs * 1e4));
                for (int i = 0; i < g_ncpu; ++i) fprintf(f, "%s%llu", i ? "," : "", (unsigned long long)s.cpuN[i]);
                fprintf(f, "],\"cpu_ms\":[");
                for (int i = 0; i < g_ncpu; ++i) fprintf(f, "%s%.3f", i ? "," : "", s.cpuUs[i] / 1000.0);
                fprintf(f, "]}");
            };
            fprintf(f, "{\"label\":\"%s\",\"duration_s\":%.2f,\"events_lost\":%lu,\"rt_buffers_lost\":%lu,\n\"dpc\":", jesc(label).c_str(), secs, lost, rtLost);
            statj(g_allDpc); fprintf(f, ",\n\"isr\":"); statj(g_allIsr);
            fprintf(f, ",\n\"hist_bounds_us\":[5,10,25,50,100,250,500,1000],\"hist_dpc\":[");
            for (int i = 0; i < 9; ++i) fprintf(f, "%s%llu", i ? "," : "", (unsigned long long)g_hist[0][i]);
            fprintf(f, "],\"hist_isr\":[");
            for (int i = 0; i < 9; ++i) fprintf(f, "%s%llu", i ? "," : "", (unsigned long long)g_hist[1][i]);
            fprintf(f, "],\n\"modules\":[\n");
            for (size_t k = 0; k < rows.size(); ++k) {
                fprintf(f, "%s{\"module\":\"%s\",\"type\":\"%s\",\"stat\":", k ? ",\n" : "", jesc(rows[k].name).c_str(), rows[k].kind);
                statj(*rows[k].s); fprintf(f, "}");
            }
            fprintf(f, "\n]}\n");
            fclose(f);
        }
    }
    free(p);
    return 0;
}
