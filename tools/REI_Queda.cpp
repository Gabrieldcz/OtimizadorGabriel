// REI_Queda: grava UMA partida, um sinal por segundo, para achar por que o FPS cai do nada.
// So le. Nao abre, nao injeta e nao muda nada no jogo: os quadros vem dos eventos que o Windows ja publica (os mesmos do PresentMon),
// clock e temperatura da placa vem da consulta que o Gerenciador de Tarefas usa (serve para AMD, NVIDIA e Intel, sem SDK).
// Uso: REI_Queda.exe --saida arquivo.csv --lista jogos.txt [--espera 1800] [--max 5400]
//      REI_Queda.exe --placa            (mostra uma leitura da placa e sai; serve de teste)
// Sai sozinho quando o jogo fecha. Codigos: 0 gravou, 2 uso errado, 3 nenhum jogo abriu, 4 sem permissao para ouvir os quadros, 5 partida curta demais, 6 ja estava gravando.
#define INITGUID
#include <windows.h>
#include <winternl.h>
#include <evntrace.h>
#include <evntcons.h>
#include <pdh.h>
#include <pdhmsg.h>
#include <cstdio>
#include <cstdint>
#include <cmath>
#include <string>
#include <vector>
#include <map>
#include <set>
#include <algorithm>
#include <thread>
#include <atomic>
#include <mutex>

static const GUID G_DXGI    = {0xCA11C036, 0x0102, 0x4A2D, {0xA6,0xAD,0xF0,0x3C,0xFE,0xD5,0xD3,0xC9}};
static const GUID G_DXGKRNL = {0x802EC45A, 0x1E99, 0x4B83, {0x99,0x20,0x87,0xC9,0x82,0x77,0xBA,0x9D}};

// o MinGW ainda nao traz estes (evntprov.h do SDK do Windows)
#ifndef EVENT_FILTER_TYPE_PID
#define EVENT_FILTER_TYPE_PID 0x80000004
#endif
#ifndef EVENT_FILTER_TYPE_EVENT_ID
#define EVENT_FILTER_TYPE_EVENT_ID 0x80000200
#endif
struct FiltroId { BOOLEAN dentro; UCHAR r; USHORT n; USHORT id[1]; };

static std::atomic<DWORD> g_pid{0};
static std::atomic<bool> g_fim{false};
static double g_freq = 1;
static int64_t g_t0 = 0;
static std::mutex g_mtx;
struct Seg { int n = 0; double pior = 0; };
static std::map<int, Seg> g_seg[2];           // [0] DXGI, [1] DxgKrnl (Vulkan e OpenGL)
static int64_t g_ult[2] = {0, 0};
static std::atomic<long> g_tot[2];
static std::atomic<int> g_ate{-1};             // ate que segundo os quadros ja chegaram. Com o PC no limite o Windows entrega com varios segundos de atraso

static int64_t agora() { LARGE_INTEGER t; QueryPerformanceCounter(&t); return t.QuadPart; }
static std::wstring minusc(std::wstring s) { for (auto& c : s) c = towlower(c); return s; }
static std::string utf8(const std::wstring& w) { std::string r; int k = WideCharToMultiByte(CP_UTF8, 0, w.c_str(), -1, nullptr, 0, nullptr, nullptr); if (k > 1) { r.resize(k - 1); WideCharToMultiByte(CP_UTF8, 0, w.c_str(), -1, &r[0], k, nullptr, nullptr); } return r; }

// ------------------------------------------------------------------ quadros
static void WINAPI evento(PEVENT_RECORD r) {
    DWORD pid = g_pid.load(std::memory_order_relaxed); if (!pid || r->EventHeader.ProcessId != pid) return;
    int q; const auto& id = r->EventHeader.EventDescriptor.Id;
    if (!memcmp(&r->EventHeader.ProviderId, &G_DXGI, sizeof(GUID))) { if (id != 42 && id != 55) return; q = 0; }
    else if (!memcmp(&r->EventHeader.ProviderId, &G_DXGKRNL, sizeof(GUID))) { if (id != 184) return; q = 1; }
    else return;
    int64_t t = r->EventHeader.TimeStamp.QuadPart; if (t < g_t0) return;
    std::lock_guard<std::mutex> l(g_mtx); int seg = (int)((t - g_t0) / g_freq); if (seg > g_ate) g_ate = seg;
    Seg& s = g_seg[q][seg]; s.n++; g_tot[q]++;
    if (g_ult[q]) { double ms = (t - g_ult[q]) / g_freq * 1000; if (ms > s.pior) s.pior = ms; }
    g_ult[q] = t;
}
struct Escuta {
    TRACEHANDLE sess = 0, tr = INVALID_PROCESSTRACE_HANDLE; std::thread th; std::atomic<bool> acabou{false}; std::vector<char> buf; bool kernel = false;
    static const wchar_t* nome() { return L"REI_QUEDA_ETW"; }
    EVENT_TRACE_PROPERTIES* prop() {
        buf.assign(sizeof(EVENT_TRACE_PROPERTIES) + 256, 0); auto p = (EVENT_TRACE_PROPERTIES*)buf.data();
        p->Wnode.BufferSize = (ULONG)buf.size(); p->Wnode.Flags = WNODE_FLAG_TRACED_GUID; p->Wnode.ClientContext = 1;
        p->LogFileMode = EVENT_TRACE_REAL_TIME_MODE; p->BufferSize = 64; p->MinimumBuffers = 4; p->MaximumBuffers = 32; p->FlushTimer = 1; p->LoggerNameOffset = sizeof(EVENT_TRACE_PROPERTIES); return p;
    }
    // filtro por numero de evento no proprio Windows: o resto nem chega aqui, e o custo cai
    void liga(const GUID& g, std::vector<USHORT> ids, ULONGLONG chave, DWORD pid) {
        std::vector<char> f(4 + ids.size() * sizeof(USHORT)); auto e = (FiltroId*)f.data(); e->dentro = TRUE; e->n = (USHORT)ids.size(); for (size_t i = 0; i < ids.size(); i++) e->id[i] = ids[i];
        EVENT_FILTER_DESCRIPTOR d[2]{}; d[0].Ptr = (ULONGLONG)(ULONG_PTR)f.data(); d[0].Size = (ULONG)f.size(); d[0].Type = EVENT_FILTER_TYPE_EVENT_ID;
        d[1].Ptr = (ULONGLONG)(ULONG_PTR)&pid; d[1].Size = sizeof pid; d[1].Type = EVENT_FILTER_TYPE_PID;
        ENABLE_TRACE_PARAMETERS p{}; p.Version = ENABLE_TRACE_PARAMETERS_VERSION_2; p.EnableFilterDesc = d; p.FilterDescCount = pid ? 2 : 1;
        if (EnableTraceEx2(sess, &g, EVENT_CONTROL_CODE_ENABLE_PROVIDER, TRACE_LEVEL_INFORMATION, chave, 0, 0, &p) != ERROR_SUCCESS)
            EnableTraceEx2(sess, &g, EVENT_CONTROL_CODE_ENABLE_PROVIDER, TRACE_LEVEL_INFORMATION, chave, 0, 0, nullptr);
    }
    bool abre(DWORD pid) {
        ControlTraceW(0, nome(), prop(), EVENT_TRACE_CONTROL_STOP);
        if (StartTraceW(&sess, nome(), prop()) != ERROR_SUCCESS) return false;
        liga(G_DXGI, {42, 55}, ~0ull, pid);
        EVENT_TRACE_LOGFILEW l{}; l.LoggerName = (LPWSTR)nome(); l.ProcessTraceMode = PROCESS_TRACE_MODE_REAL_TIME | PROCESS_TRACE_MODE_EVENT_RECORD | PROCESS_TRACE_MODE_RAW_TIMESTAMP; l.EventRecordCallback = evento;
        tr = OpenTraceW(&l); if (tr == INVALID_PROCESSTRACE_HANDLE) { ControlTraceW(sess, nome(), prop(), EVENT_TRACE_CONTROL_STOP); return false; }
        th = std::thread([this] { ProcessTrace(&tr, 1, nullptr, nullptr); acabou = true; }); return true;
    }
    // parada a escuta, o Windows ainda entrega o que estava na fila: espera ate 8 s antes de largar
    void fecha() { if (!sess) return; ControlTraceW(sess, nome(), prop(), EVENT_TRACE_CONTROL_STOP); for (int i = 0; i < 160 && !acabou; i++) Sleep(50); if (tr != INVALID_PROCESSTRACE_HANDLE) CloseTrace(tr); if (th.joinable()) th.join(); sess = 0; }
};

// ------------------------------------------------------------------ placa de video (consulta do proprio Windows, WDDM 2.4 ou mais novo)
typedef UINT KMT; struct AdLuid { LUID luid; KMT h; }; struct AdInfo { KMT h; int tipo; void* p; UINT n; }; struct AdFecha { KMT h; };
struct AdEnum { KMT h; LUID luid; ULONG fontes; BOOL precisa; }; struct AdLista { ULONG n; AdEnum* l; };
struct NoPerf { UINT32 no, fis; ULONGLONG freq, max, maxOC; ULONG v, vmax, vmaxOC; ULONGLONG lat; };
struct PlacaPerf { UINT32 fis; ULONGLONG mem, memMax, memMaxOC, banda, pcie; ULONG fan, energia, temp; UCHAR estado; };
typedef LONG (WINAPI* FAbre)(AdLuid*); typedef LONG (WINAPI* FInfo)(AdInfo*); typedef LONG (WINAPI* FFecha)(AdFecha*); typedef LONG (WINAPI* FLista)(AdLista*);
static FAbre kAbre; static FInfo kInfo; static FFecha kFecha; static FLista kLista;
struct Leitura { double clock = -1, clockMax = -1, mem = -1, temp = -1, energia = -1; };
static bool placa_api() { HMODULE g = LoadLibraryExW(L"gdi32.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32); if (!g) return false;
    kAbre = (FAbre)(void*)GetProcAddress(g, "D3DKMTOpenAdapterFromLuid"); kInfo = (FInfo)(void*)GetProcAddress(g, "D3DKMTQueryAdapterInfo"); kFecha = (FFecha)(void*)GetProcAddress(g, "D3DKMTCloseAdapter"); kLista = (FLista)(void*)GetProcAddress(g, "D3DKMTEnumAdapters2"); return kAbre && kInfo && kFecha && kLista; }
static Leitura placa_le(KMT h) {
    Leitura r; if (!h) return r;
    for (UINT no = 0; no < 2; no++) { NoPerf n{}; n.no = no; AdInfo i{h, 61, &n, sizeof n}; if (kInfo(&i) == 0 && n.freq > 1000000 && n.freq / 1e6 > r.clock) { r.clock = n.freq / 1e6; r.clockMax = (std::max)(n.max, n.maxOC) / 1e6; } } // 0 = 3D; em algumas placas o 3D e o 1
    PlacaPerf p{}; AdInfo i{h, 62, &p, sizeof p}; if (kInfo(&i) == 0) { if (p.mem > 1000000) r.mem = p.mem / 1e6; if (p.temp > 0 && p.temp < 1500) r.temp = p.temp / 10.0; if (p.energia > 0 && p.energia < 3000) r.energia = p.energia / 10.0; }
    return r;
}

// ------------------------------------------------------------------ processos: quem gastou processador e disco neste segundo
typedef LONG (WINAPI* FSis)(ULONG, void*, ULONG, ULONG*);
struct ProcInfo { ULONG prox, threads; LARGE_INTEGER r1[3], criado, usuario, kernel; UNICODE_STRING nome; LONG base; HANDLE pid, pai; ULONG handles, sessao; ULONG_PTR dir; SIZE_T vm[2]; ULONG falhas; SIZE_T ws[9]; LARGE_INTEGER io[6]; };
struct Pp { ULONGLONG cpu, io, criado; };
struct Quem { std::wstring cpu, disco; double cpuPct = 0, discoMB = 0, jogo = 0; bool vivo = false, leu = false; };
static FSis g_sis; static std::vector<char> g_pb(1 << 20); static std::map<DWORD, Pp> g_ant; static int64_t g_antT = 0;
static Quem processos(DWORD jogo, int cpus) {
    Quem q; ULONG n = 0; LONG st; while ((st = g_sis(5, g_pb.data(), (ULONG)g_pb.size(), &n)) == (LONG)0xC0000004) g_pb.resize(n + (1 << 18)); if (st) return q; q.leu = true;
    int64_t t = agora(); double dt = g_antT ? (t - g_antT) / g_freq : 0; std::map<DWORD, Pp> novo; std::map<std::wstring, std::pair<double, double>> por; DWORD eu = GetCurrentProcessId();
    for (char* p = g_pb.data();;) {
        auto i = (ProcInfo*)p; DWORD pid = (DWORD)(ULONG_PTR)i->pid;
        if (pid) {
            Pp a{ (ULONGLONG)(i->usuario.QuadPart + i->kernel.QuadPart), (ULONGLONG)(i->io[3].QuadPart + i->io[4].QuadPart), (ULONGLONG)i->criado.QuadPart }; novo[pid] = a; if (pid == jogo) q.vivo = true;
            auto v = g_ant.find(pid); bool mesmo = v != g_ant.end() && v->second.criado == a.criado;
            if (dt > 0.2) {
                double c = (mesmo ? a.cpu - v->second.cpu : g_ant.empty() ? 0 : a.cpu) / 1e7 / dt * 100, d = (mesmo ? a.io - v->second.io : 0) / 1048576.0 / dt; // % de UM nucleo; MB/s
                if (pid == jogo) q.jogo = c / cpus; else if (pid != eu && i->nome.Buffer) { auto& s = por[std::wstring(i->nome.Buffer, i->nome.Length / 2)]; s.first += c; s.second += d; }
            }
        }
        if (!i->prox) break; p += i->prox;
    }
    for (auto& x : por) { if (x.second.first > q.cpuPct) { q.cpuPct = x.second.first; q.cpu = x.first; } if (x.second.second > q.discoMB) { q.discoMB = x.second.second; q.disco = x.first; } }
    g_ant.swap(novo); g_antT = t; return q;
}

// ------------------------------------------------------------------ contadores do Windows (nomes em ingles, valem em qualquer idioma)
struct Contas { PDH_HQUERY q = nullptr; PDH_HCOUNTER perf = nullptr, pag = nullptr, livre = nullptr, lat = nullptr, dpc = nullptr, gpu = nullptr; bool ok = false;
    void abre() { if (PdhOpenQueryW(nullptr, 0, &q)) return; ok = true; auto s = [&](const wchar_t* n, PDH_HCOUNTER& c) { if (PdhAddEnglishCounterW(q, n, 0, &c)) c = nullptr; };
        s(L"\\Processor Information(_Total)\\% Processor Performance", perf); s(L"\\Memory\\Pages Input/sec", pag); s(L"\\PhysicalDisk(*)\\% Idle Time", livre); s(L"\\PhysicalDisk(*)\\Avg. Disk sec/Read", lat); s(L"\\Processor Information(_Total)\\% DPC Time", dpc); s(L"\\GPU Engine(*engtype_3D)\\Utilization Percentage", gpu); PdhCollectQueryData(q); }
    static double le(PDH_HCOUNTER c) { PDH_FMT_COUNTERVALUE v; if (!c || PdhGetFormattedCounterValue(c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, nullptr, &v) || v.CStatus > 1) return -1; return v.doubleValue; }
    // o disco mais ocupado (o _Total e a media: com o jogo num HD e o Windows num SSD, o HD a 100% apareceria como 50%)
    static double pior(PDH_HCOUNTER c, bool menor) {
        DWORD tam = 0, n = 0; if (!c) return -1; PdhGetFormattedCounterArrayW(c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &tam, &n, nullptr); if (!tam) return -1;
        std::vector<char> b(tam); auto v = (PDH_FMT_COUNTERVALUE_ITEM_W*)b.data(); if (PdhGetFormattedCounterArrayW(c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &tam, &n, v)) return -1;
        double r = -1; for (DWORD i = 0; i < n; i++) { if (v[i].FmtValue.CStatus > 1 || !wcscmp(v[i].szName, L"_Total")) continue; double x = v[i].FmtValue.doubleValue; if (r < 0 || (menor ? x < r : x > r)) r = x; } return r; }
    // uso da placa em que o jogo esta, e qual e ela (com integrada e dedicada juntas, a outra nao interessa)
    void placa(DWORD jogo, double& doJogo, double& total, LUID& luid) {
        doJogo = total = -1; DWORD tam = 0, n = 0; if (!gpu) return; PdhGetFormattedCounterArrayW(gpu, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &tam, &n, nullptr); if (!tam) return;
        std::vector<char> b(tam); auto v = (PDH_FMT_COUNTERVALUE_ITEM_W*)b.data(); if (PdhGetFormattedCounterArrayW(gpu, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &tam, &n, v)) return;
        std::map<std::wstring, std::pair<double, double>> m;
        for (DWORD i = 0; i < n; i++) { DWORD p = 0; std::wstring s = v[i].szName; size_t a = s.find(L"_luid_"), z = s.find(L"_phys_"); if (swscanf(s.c_str(), L"pid_%lu_", &p) != 1 || a == std::wstring::npos || z == std::wstring::npos || z <= a || v[i].FmtValue.CStatus > 1) continue; auto& x = m[s.substr(a + 6, z - a - 6)]; x.second += v[i].FmtValue.doubleValue; if (p == jogo) x.first += v[i].FmtValue.doubleValue; }
        for (auto& x : m) if (x.second.first > doJogo) { doJogo = x.second.first; total = x.second.second; unsigned a = 0, z = 0; if (swscanf(x.first.c_str(), L"0x%x_0x%x", &a, &z) == 2) { luid.HighPart = (LONG)a; luid.LowPart = z; } }
    } };

static DWORD na_frente(const std::set<std::wstring>& lista, std::wstring* exe) {
    HWND w = GetForegroundWindow(); DWORD p = 0; if (w) GetWindowThreadProcessId(w, &p); if (!p) return 0;
    HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, p); if (!h) return 0; wchar_t c[1024]; DWORD n = 1024; bool ok = QueryFullProcessImageNameW(h, 0, c, &n); CloseHandle(h); if (!ok) return 0;
    const wchar_t* b = wcsrchr(c, L'\\'); std::wstring e = minusc(b ? b + 1 : c); if (!lista.count(e)) return 0;
    if (e == L"javaw.exe" || e == L"java.exe") { wchar_t k[64] = L""; GetClassNameW(w, k, 64); if (wcsncmp(k, L"GLFW", 4) && wcscmp(k, L"LWJGL")) return 0; } // o launcher do Minecraft tambem e Java: quem diz que e o jogo e a janela
    if (exe) *exe = e; return p;
}
static BOOL WINAPI para(DWORD) { g_fim = true; return TRUE; }

struct Linha { int s; bool frente; double usoJogo, usoTotal; Leitura g; double cpu, perf, jogo, livre, pag, disco, lat, dpc; Quem q; };

int main() {
    int argc = 0; LPWSTR* v = CommandLineToArgvW(GetCommandLineW(), &argc); std::wstring saida, lista; int espera = 1800, maximo = 5400; bool so = false;
    for (int i = 1; i < argc; i++) { std::wstring a = v[i]; if (a == L"--placa") so = true; else if (i + 1 < argc) { if (a == L"--saida") saida = v[++i]; else if (a == L"--lista") lista = v[++i]; else if (a == L"--espera") espera = _wtoi(v[++i]); else if (a == L"--max") maximo = _wtoi(v[++i]); } }
    LARGE_INTEGER f; QueryPerformanceFrequency(&f); g_freq = (double)f.QuadPart; bool temPlaca = placa_api();
    if (so) { AdEnum l[16]; AdLista a{16, l}; if (!temPlaca || kLista(&a)) { printf("sem consulta de placa neste Windows\n"); return 1; }
        for (ULONG i = 0; i < a.n; i++) { Leitura r = placa_le(l[i].h); printf("luid=%08lx_%08lx clock=%.0f max=%.0f memoria=%.0f temp=%.1f energia=%.1f\n", (unsigned long)l[i].luid.HighPart, l[i].luid.LowPart, r.clock, r.clockMax, r.mem, r.temp, r.energia); AdFecha c{l[i].h}; kFecha(&c); } return 0; }
    if (saida.empty() || lista.empty()) { fprintf(stderr, "uso: REI_Queda.exe --saida arquivo.csv --lista jogos.txt [--espera s] [--max s]\n"); return 2; }
    HANDLE um = CreateMutexW(nullptr, TRUE, L"Global\\REI_Queda"); if (um && GetLastError() == ERROR_ALREADY_EXISTS) return 6;
    HANDLE sair = CreateEventW(nullptr, TRUE, FALSE, L"Global\\REI_Queda_Sair"); if (sair) ResetEvent(sair); SetConsoleCtrlHandler(para, TRUE);
    std::set<std::wstring> jogos; if (FILE* a = _wfopen(lista.c_str(), L"r, ccs=UTF-8")) { wchar_t l[600]; while (fgetws(l, 600, a)) { std::wstring s = l; while (!s.empty() && iswspace(s.back())) s.pop_back(); if (!s.empty()) jogos.insert(minusc(s)); } fclose(a); } if (jogos.empty()) return 2;
    auto pediu = [&](DWORD ms) { return g_fim || (sair && WaitForSingleObject(sair, ms) == WAIT_OBJECT_0); };
    std::wstring exe; DWORD pid = 0; for (int i = 0; i < espera && !(pid = na_frente(jogos, &exe)); i++) if (pediu(1000)) return 7; if (!pid) return 3;
    HANDLE hj = OpenProcess(SYNCHRONIZE, FALSE, pid); // so para saber quando ele fechou; se o anticheat recusar, a lista de processos responde
    g_pid = pid; g_t0 = agora(); Escuta e; if (!e.abre(pid)) return 4;
    g_sis = (FSis)(void*)GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "NtQuerySystemInformation"); Contas c; c.abre();
    SYSTEM_INFO si; GetSystemInfo(&si); int cpus = (int)GetActiveProcessorCount(ALL_PROCESSOR_GROUPS); if (cpus < 1) cpus = (int)si.dwNumberOfProcessors;
    std::wstring tmp = saida + L".tmp"; FILE* out = _wfopen(tmp.c_str(), L"wb"); if (!out) { e.fecha(); return 2; }
    SYSTEMTIME ini; GetLocalTime(&ini); fprintf(out, "#jogo=%s;inicio=%04d-%02d-%02dT%02d:%02d:%02d;cpus=%d\n", utf8(exe).c_str(), ini.wYear, ini.wMonth, ini.wDay, ini.wHour, ini.wMinute, ini.wSecond, cpus);
    fprintf(out, "s,fps,pior_ms,frente,gpu_jogo,gpu_total,clock,clock_max,mem_clock,temp,energia,cpu,cpu_perf,cpu_jogo,ram_livre_mb,paginas_s,disco_ocupado,disco_ms,dpc,quem_cpu,quem_cpu_pct,quem_disco,quem_disco_mb\n");
    std::vector<Linha> fila; KMT ad = 0; LUID luid{}, luidAd{}; FILETIME i0{}, k0{}, u0{}; GetSystemTimes(&i0, &k0, &u0); processos(pid, cpus); int gravados = 0, comQuadro = 0; long dxgi = 0; int64_t prox = g_t0; bool fechou = false;
    auto u = [](const FILETIME& x) { return ((ULONGLONG)x.dwHighDateTime << 32) | x.dwLowDateTime; };
    auto grava = [&](int ate) { while (!fila.empty() && fila.front().s <= ate && (g_ate > fila.front().s + 1 || fila.front().s <= ate - 27 || ate > INT_MAX - 20)) { Linha l = fila.front(); fila.erase(fila.begin()); Seg q; { std::lock_guard<std::mutex> t(g_mtx); int w = g_tot[0] >= g_tot[1] ? 0 : 1; auto x = g_seg[w].find(l.s); if (x != g_seg[w].end()) q = x->second; for (int k = 0; k < 2; k++) g_seg[k].erase(g_seg[k].begin(), g_seg[k].lower_bound(l.s - 5)); }
            fprintf(out, "%d,%d,%.1f,%d,%.0f,%.0f,%.0f,%.0f,%.0f,%.1f,%.0f,%.0f,%.0f,%.0f,%.0f,%.0f,%.0f,%.1f,%.1f,%s,%.0f,%s,%.1f\n", l.s, q.n, q.pior, l.frente ? 1 : 0, l.usoJogo, l.usoTotal, l.g.clock, l.g.clockMax, l.g.mem, l.g.temp, l.g.energia, l.cpu, l.perf, l.jogo, l.livre, l.pag, l.disco, l.lat, l.dpc, utf8(l.q.cpu).c_str(), l.q.cpuPct, utf8(l.q.disco).c_str(), l.q.discoMB); gravados++; if (q.n) comQuadro++; } fflush(out); };
    for (int s = 0; s < maximo; s++) {
        prox += (int64_t)g_freq; double falta = (prox - agora()) / g_freq * 1000; if (falta > 0) { if (pediu((DWORD)falta)) { fechou = true; } } else if (falta < -3000) prox = agora(); // o PC dormiu ou travou: segue do agora
        int seg = (int)((agora() - g_t0) / g_freq) - 1; if (seg < 0) seg = 0; // a linha fala do segundo que acabou de passar
        Linha l{}; l.s = seg; l.frente = na_frente(jogos, nullptr) == pid; l.q = processos(pid, cpus); if (c.ok) PdhCollectQueryData(c.q);
        l.perf = Contas::le(c.perf); l.pag = Contas::le(c.pag); double oc = Contas::pior(c.livre, true); l.disco = oc < 0 ? -1 : (std::max)(0.0, 100 - oc); double lt = Contas::pior(c.lat, false); l.lat = lt < 0 ? -1 : lt * 1000; l.dpc = Contas::le(c.dpc); c.placa(pid, l.usoJogo, l.usoTotal, luid);
        if (temPlaca && (luid.LowPart || luid.HighPart) && (!ad || luid.LowPart != luidAd.LowPart || luid.HighPart != luidAd.HighPart)) { if (ad) { AdFecha x{ad}; kFecha(&x); } AdLuid a{luid, 0}; ad = kAbre(&a) == 0 ? a.h : 0; luidAd = luid; }
        l.g = placa_le(ad); FILETIME i1, k1, u1; GetSystemTimes(&i1, &k1, &u1); ULONGLONG dt = u(k1) + u(u1) - u(k0) - u(u0), di = u(i1) - u(i0); l.cpu = dt ? 100.0 * (dt - di) / dt : 0; i0 = i1; k0 = k1; u0 = u1;
        MEMORYSTATUSEX m{}; m.dwLength = sizeof m; GlobalMemoryStatusEx(&m); l.livre = m.ullAvailPhys / 1048576.0; bool vivo = l.q.vivo || !l.q.leu; if (hj && WaitForSingleObject(hj, 0) == WAIT_OBJECT_0) vivo = false;
        if (!fila.empty() && fila.back().s >= l.s) l.s = fila.back().s + 1; fila.push_back(l); grava(l.s - 3); // o segundo so fecha quando os quadros ja passaram dele (ou 30 s depois, se nao veio quadro nenhum: menu, minimizado)
        // Vulkan e OpenGL nao passam pelo DXGI, mas podem soltar um ou outro quadro por ele: vale o ritmo, com o jogo na frente
        if (s && s % 12 == 0) { long t = g_tot[0]; if (!e.kernel && l.frente && t - dxgi < 12) { e.kernel = true; e.liga(G_DXGKRNL, {184}, 0x1ull, 0); } dxgi = t; }
        if (!vivo || fechou) break;
    }
    Sleep(1200); e.fecha(); grava(INT_MAX - 10); if (ad) { AdFecha x{ad}; kFecha(&x); } fclose(out);
    if (gravados < 60 || comQuadro < 30) { DeleteFileW(tmp.c_str()); return 5; }
    return MoveFileExW(tmp.c_str(), saida.c_str(), MOVEFILE_REPLACE_EXISTING) ? 0 : 2;
}
