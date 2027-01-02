// REI_GameTuner — residente leve (sem janela, ~0% CPU). Quando um jogo configurado abre:
//   * aplica prioridade e afinidade provadas em A/B (CS2: High + sem CPU 4 = nucleo das interrupcoes da GPU)
//   * fecha programas que comprovadamente pioram 1%/0,1% low (HWiNFO64) e os reabre quando o jogo fecha.
// Config: REI_GameTuner.ini (mesma pasta). Linha: exe;priority=high;affinity=0xFFEF;pause=HWiNFO64.exe;resume_task=REI_HWiNFO64_Monitor
// Linha especial "@fundo;freio=chrome.exe,steamwebhelper.exe;jogos=meujogo.exe": enquanto um JOGO esta na frente (pasta de jogo da
//   Steam/Epic/Riot/Xbox/EA/Ubisoft ou exe da lista), os programas da lista ficam com prioridade baixa de CPU, placa de video, disco e memoria.
//   placa=x.exe: so a parte da placa de video. Linha "@jogos=a.exe,b.exe": executaveis que contam como jogo em qualquer pasta.
//   Programa da lista que esta usando o microfone (chamada no navegador, na Steam, no WhatsApp) nao e freado enquanto a chamada durar.
//   Saiu do jogo (Alt+Tab ou fechou): cada um volta para a prioridade que tinha. O jogo em si nunca e tocado.
// Linha especial "@wifi;jogos=meujogo.exe": enquanto um jogo esta na frente, o Wi-Fi para de procurar outras redes e entra no modo de
//   baixa latencia do driver (API oficial wlanapi). Vale so enquanto este programa mantem a conexao aberta: fechou ou travou, o Windows volta sozinho.
// Linha especial "@medir": com um jogo na frente, a cada 10 s le (so le) quanto da placa de video foi do jogo e de cada outro programa, o
//   processador e a memoria livre. Quando o jogo fecha, guarda o resumo em sessoes.txt (mesma pasta), que o app usa para dizer o que segura o FPS.
// Linha especial "@tela;jogos=a.exe": com um desses jogos em tela cheia na frente, o monitor baixa a resolucao (mesma proporcao, maior taxa de Hz)
//   e volta quando ele sai da frente. A troca e temporaria: nada fica gravado, e se o ajustador parar o Windows desfaz sozinho.
// Linha especial "@pausa=HWiNFO64.exe;resume_task=TAREFA": fecha esses programas quando qualquer jogo fica na frente e reabre pela tarefa quando ele fecha
//   (medido no CS2: HWiNFO fechado = 0,1% low +7%). Sair com Alt+Tab nao reabre; so o fim do jogo.
// Na linha de um jogo, "boost=0" tira o empurrao de prioridade que o Windows da a cada thread que acorda. Medido no CS2 em 02/01/2027 (Ryzen 7 5700X,
//   partida gravada, 2 sessoes): mesmo FPS, 99% dos quadros 6% mais rapidos e 4% menos atraso.
// Na linha de um jogo, "abrir=ferramenta.exe" roda uma ferramenta desta mesma pasta, uma vez, quando ele abre (GTA V: REI_GtaAudio.exe).
// Linha especial "@nvidia=ID=valor ID=valor": se o perfil da NVIDIA for apagado inteiro por outro programa (visto em 18/12/2026, com um jogo aberto), poe de volta.
//   So olha a data do arquivo do driver; mudar uma opcao no painel da NVIDIA nao e desfeito.
// Linha especial "@plano=GUID": outro programa (Armoury Crate, utilitario da placa-mae) deixou ativo um plano de energia mais lento que o do app? Enquanto
//   o jogo esta aberto vale o do app; quando ele fecha, volta o que estava. Na bateria nao mexe. Plano igual ou mais rapido fica como esta.
// Log: C:\PC_Opt_Run\LOGS\REI_GameTuner.log
#include <windows.h>
#include <tlhelp32.h>
#include <shellapi.h>
#include <wlanapi.h>
#include <pdh.h>
#include <powrprof.h>
#include <mmdeviceapi.h>
#include <audiopolicy.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <algorithm>
#include <vector>
#include <set>
#include <map>

#ifndef REI_INI
#define REI_INI L"REI_GameTuner.ini"
#endif
#ifndef SUF
#define SUF L"" // a copia de teste usa outro nome, para rodar ao lado da de verdade
#endif
struct Rule { std::wstring exe; DWORD prio = 0; DWORD_PTR aff = 0; ULONGLONG sets = 0; std::vector<std::wstring> pause; std::wstring resumeTask, abrir; bool active = false; bool paused = false; bool semBoost = false; };
static std::vector<Rule> g_rules;
static std::wstring g_log = L"C:\\PC_Opt_Run\\LOGS\\REI_GameTuner" SUF L".log";

static void logf(const char* fmt, ...) {
#ifndef REI_SEM_MAIN
    CreateDirectoryW(L"C:\\PC_Opt_Run\\LOGS", nullptr);
#endif
    WIN32_FILE_ATTRIBUTE_DATA fa; if (GetFileAttributesExW(g_log.c_str(), GetFileExInfoStandard, &fa) && fa.nFileSizeLow > 1024 * 1024) DeleteFileW(g_log.c_str());
    FILE* f = _wfopen(g_log.c_str(), L"a"); if (!f) return;
    SYSTEMTIME t; GetLocalTime(&t);
    fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    va_list ap; va_start(ap, fmt); vfprintf(f, fmt, ap); va_end(ap); fputc('\n', f); fclose(f);
}

// ---------------- freio dos programas de fundo
struct Freio { std::set<std::wstring> placa; bool on = false; std::set<std::wstring> freio, jogos; };
static Freio g_freio; static DWORD g_freio_classe = BELOW_NORMAL_PRIORITY_CLASS; static DWORD_PTR g_freio_nucleos = 0; static bool g_freio_eco = false;
// quem ja esta na pausa geral nao e fechado nem reaberto uma segunda vez pela linha do jogo
struct Pausa { std::set<std::wstring> quem; std::wstring tarefa, exe; DWORD pid = 0; }; static Pausa g_pausa; static std::wstring g_nvidia, g_plano;
struct Guardado { std::wstring exe; DWORD classe; ULONG mem; ULONG io; ULONGLONG nasc, quando, herda; DWORD_PTR aff; PROCESS_POWER_THROTTLING_STATE eco; };
static std::map<DWORD, Guardado> g_freados;
static std::map<DWORD, DWORD> g_pai; // processo -> quem o abriu (nesta volta)
static std::map<DWORD, ULONGLONG> g_vistos; // filhos de fora da lista que ja foram conferidos
typedef LONG (NTAPI* NtSIP)(HANDLE, ULONG, PVOID, ULONG);
typedef LONG (NTAPI* NtQIP)(HANDLE, ULONG, PVOID, ULONG, PULONG);
static const ULONG PROC_IO_PRIORITY = 33;
static NtSIP g_ntset = nullptr; static NtQIP g_ntget = nullptr;

// towlower sozinho so conhece A-Z: "D:\\JOGOS\\ACAO" com acento maiusculo nao batia com a lista que o app grava
static wchar_t minuscula(wchar_t c) { return c < 128 ? (wchar_t)towlower((wint_t)c) : (wchar_t)(ULONG_PTR)CharLowerW((LPWSTR)(ULONG_PTR)c); }
static std::wstring lower(std::wstring s) { for (auto& c : s) c = minuscula(c); return s; }
static std::string narrow(const std::wstring& w) { std::string s; for (wchar_t c : w) s += (c < 128 ? (char)c : '?'); return s; }

// "sets=0x5545": os nucleos que o jogo prefere (conjunto de CPUs do Windows 10 e 11). Diferente da afinidade, nao prende: thread que o proprio jogo manda para outro nucleo continua la.
// Medido no CS2 em 22/12/2026: mesmo ganho de FPS da trava, com o 1% low melhor.
typedef BOOL (WINAPI* SisConj)(PVOID, ULONG, PULONG, HANDLE, ULONG); typedef BOOL (WINAPI* PoeConj)(HANDLE, const ULONG*, ULONG); typedef BOOL (WINAPI* LeConj)(HANDLE, PULONG, ULONG, PULONG);
static const ULONGLONG CONJ_ERRO = ~0ULL; static PoeConj g_cpoe = nullptr; static LeConj g_cle = nullptr; static std::map<ULONG, int> g_cpus; // id do conjunto -> CPU
static ULONGLONG conj_todos() { ULONGLONG m = 0; for (auto& c : g_cpus) m |= 1ULL << c.second; return m; }
static void conj_inicia() {
    HMODULE k = GetModuleHandleW(L"kernel32.dll"); SisConj sis = (SisConj)(void*)GetProcAddress(k, "GetSystemCpuSetInformation"); g_cpoe = (PoeConj)(void*)GetProcAddress(k, "SetProcessDefaultCpuSets"); g_cle = (LeConj)(void*)GetProcAddress(k, "GetProcessDefaultCpuSets");
    if (!sis || !g_cpoe || !g_cle) { g_cpoe = nullptr; g_cle = nullptr; return; } ULONG n = 0; sis(nullptr, 0, &n, GetCurrentProcess(), 0); if (!n) return; std::vector<BYTE> b(n); if (!sis(b.data(), n, &n, GetCurrentProcess(), 0)) return;
    for (ULONG p = 0; p + 16 <= n;) { ULONG tam, tipo, id; WORD grupo; memcpy(&tam, &b[p], 4); memcpy(&tipo, &b[p + 4], 4); memcpy(&id, &b[p + 8], 4); memcpy(&grupo, &b[p + 12], 2); if (tam < 16) break; if (!tipo && !grupo && b[p + 14] < 64) g_cpus[id] = b[p + 14]; p += tam; }
}
static ULONGLONG conj_le(HANDLE h) { ULONG v[256], n = 0; if (!g_cle || g_cpus.empty() || !g_cle(h, v, 256, &n)) return CONJ_ERRO; ULONGLONG m = 0; for (ULONG i = 0; i < n && i < 256; i++) { auto c = g_cpus.find(v[i]); if (c != g_cpus.end()) m |= 1ULL << c->second; } return m; }
static bool conj_poe(HANDLE h, ULONGLONG m) { std::vector<ULONG> v; for (auto& c : g_cpus) if (m >> c.second & 1) v.push_back(c.first); return g_cpoe && g_cpoe(h, v.empty() ? nullptr : v.data(), (ULONG)v.size()); }

struct Era { ULONGLONG nasc = 0, sets = 0, posSets = 0; DWORD_PTR aff = 0, pos = 0; DWORD classe = 0, prio = 0; bool semBoost = false; }; // como o jogo estava antes de a regra mexer nele
static std::map<DWORD, Era> g_era;
static ULONGLONG nascimento(HANDLE h) { FILETIME a, b, c, d; if (!GetProcessTimes(h, &a, &b, &c, &d)) return 0; return ((ULONGLONG)a.dwHighDateTime << 32) | a.dwLowDateTime; }
// regra desligada com o jogo aberto: os nucleos e a prioridade voltam ao que eram, se ninguem mexeu neles depois
static void regra_soltar() {
    for (auto& kv : g_era) {
        HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, kv.first); if (!h) continue; const Era& e = kv.second;
        if (nascimento(h) == e.nasc) {
            DWORD_PTR pm = 0, sm = 0; if (e.pos && e.aff && GetProcessAffinityMask(h, &pm, &sm) && pm == e.pos && pm != e.aff) SetProcessAffinityMask(h, e.aff);
            if (e.prio && e.classe && GetPriorityClass(h) == e.prio && e.prio != e.classe) SetPriorityClass(h, e.classe);
            if (e.semBoost) SetProcessPriorityBoost(h, FALSE);
            if (e.posSets && e.posSets != e.sets && conj_le(h) == e.posSets) conj_poe(h, e.sets);
        }
        CloseHandle(h);
    }
    g_era.clear();
}

// programas que moram na pasta de jogos da Steam e nao sao jogo
static const std::set<std::wstring> NAO_JOGO = { L"obs64.exe", L"obs32.exe", L"blender.exe", L"soundpad.exe", L"aseprite.exe", L"krita.exe", L"losslessscaling.exe", L"vtube studio.exe", L"voicemod.exe", L"sharex.exe", L"rainmeter.exe",
    L"displayfusion.exe", L"godot.windows.opt.tools.64.exe", L"rpgmv.exe", L"3dmark.exe", L"vrmonitor.exe", L"vrserver.exe", L"vrdashboard.exe", L"borderless gaming.exe", L"borderlessgaming.exe", L"crosshairx.exe", L"fpsmonitor.exe", L"icue.exe" };
static std::vector<std::wstring> g_pastas; // pastas onde o app achou jogo instalado (outro disco, pasta escolhida pela pessoa)
static bool cobre(HWND w, const MONITORINFOEXW& m);
// a janela da frente e de um jogo?
static DWORD g_frente_pid = 0; static std::wstring g_frente_exe; // quem esta na frente
static bool jogo_na_frente() {
    g_frente_pid = 0; g_frente_exe.clear();
#ifdef REI_TESTE_FRENTE // so no teste: o numero do processo que faz o papel do jogo vem de um arquivo
    if (FILE* t = fopen("frente.txt", "r")) { unsigned long p = 0; if (fscanf(t, "%lu", &p) == 1) g_frente_pid = p; fclose(t); g_frente_exe = L"rei_jogo.exe"; return g_frente_pid != 0; }
    return false;
#endif
#ifdef REI_TESTE_WLAN
    return GetFileAttributesW(L"jogo") != INVALID_FILE_ATTRIBUTES; // so no teste
#endif
    QUERY_USER_NOTIFICATION_STATE q; // tela cheia exclusiva: e jogo, esteja instalado onde estiver
    bool cheia = SUCCEEDED(SHQueryUserNotificationState(&q)) && q == QUNS_RUNNING_D3D_FULL_SCREEN;
    HWND w = GetForegroundWindow(); DWORD pid = 0; if (!w) return cheia;
    GetWindowThreadProcessId(w, &pid); if (!pid) return cheia;
    HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid); if (!h) return cheia;
    wchar_t p[1024]; DWORD n = 1024; bool ok = QueryFullProcessImageNameW(h, 0, p, &n); CloseHandle(h); if (!ok) return cheia;
    std::wstring f = lower(p), exe = f.substr(f.find_last_of(L'\\') + 1);
    g_frente_pid = pid; g_frente_exe = exe;
    if (g_freio.jogos.count(exe)) return true;
    if (NAO_JOGO.count(exe)) return false; // programa comum que a Steam tambem vende
    if (cheia) { // jogo exclusivo num monitor e a pessoa em outro programa no segundo: o navegador tira o freio; Discord e Explorador mantem, mas nao viram "o jogo"
        if (g_freio.freio.count(exe)) return false;
        MONITORINFOEXW mi{}; mi.cbSize = sizeof mi;
        if (exe == L"explorer.exe" || !GetMonitorInfoW(MonitorFromWindow(w, MONITOR_DEFAULTTONEAREST), &mi) || !cobre(w, mi)) { g_frente_pid = 0; g_frente_exe.clear(); }
        return true;
    }
    // Minecraft Java em qualquer launcher (oficial, Modrinth, Prism, CurseForge): o processo e o Java, entao quem diz que e jogo e a janela (GLFW ou LWJGL)
    if (exe == L"javaw.exe" || exe == L"java.exe") { wchar_t c[64] = L""; GetClassNameW(w, c, 64); return !wcsncmp(c, L"GLFW", 4) || !wcscmp(c, L"LWJGL"); }
    if (g_freio.freio.count(exe) || f.find(L"wallpaper_engine") != std::wstring::npos || f.find(L"\\launcher\\") != std::wstring::npos || f.find(L"\\riot client\\") != std::wstring::npos
        || f.find(L"\\social club\\") != std::wstring::npos || exe == L"robloxstudiobeta.exe") return false;
    for (const wchar_t* s : { L"\\steamapps\\common\\", L"\\epic games\\", L"\\riot games\\", L"\\xboxgames\\", L"\\ea games\\", L"\\ubisoft game launcher\\games\\", L"\\gog galaxy\\games\\",
        L"\\rockstar games\\", L"\\fivem.app\\", L"\\roblox\\versions\\", L"\\bluestacks_nxt\\", L"\\gog games\\", L"\\origin games\\", L"\\amazon games\\library\\" })
        if (f.find(s) != std::wstring::npos) return true;
    for (auto& s : g_pastas) if (f.compare(0, s.size(), s) == 0) return true;
    // jogo da Microsoft Store instalado direto em WindowsApps: o pacote de jogo traz um MicrosoftGame.config na raiz
    size_t a = f.find(L"\\windowsapps\\"), b = a == std::wstring::npos ? a : f.find(L'\\', a + 13);
    return b != std::wstring::npos && GetFileAttributesW((f.substr(0, b) + L"\\microsoftgame.config").c_str()) != INVALID_FILE_ATTRIBUTES;
}

// ---------------- Wi-Fi sem busca de redes durante o jogo
static bool g_wifi = false; static HANDLE g_wlan = nullptr; static ULONGLONG g_wifi_prox = 0, g_wifi_visto = 0; static int g_wifi_ok = -1;
struct WlanApi {
    decltype(&WlanOpenHandle) abrir = nullptr; decltype(&WlanCloseHandle) fechar = nullptr; decltype(&WlanEnumInterfaces) listar = nullptr;
    decltype(&WlanSetInterface) mudar = nullptr; decltype(&WlanFreeMemory) livre = nullptr; bool tentou = false, ok = false;
};
static WlanApi g_wapi;
static bool wifi_api() {
    if (g_wapi.tentou) return g_wapi.ok;
    g_wapi.tentou = true;
#ifdef REI_TESTE_WLAN
    HMODULE m = LoadLibraryW(REI_TESTE_WLAN);
#else
    HMODULE m = LoadLibraryExW(L"wlanapi.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32);
#endif
    if (!m) return false;
    g_wapi.abrir = (decltype(g_wapi.abrir))(void*)GetProcAddress(m, "WlanOpenHandle"); g_wapi.fechar = (decltype(g_wapi.fechar))(void*)GetProcAddress(m, "WlanCloseHandle");
    g_wapi.listar = (decltype(g_wapi.listar))(void*)GetProcAddress(m, "WlanEnumInterfaces"); g_wapi.mudar = (decltype(g_wapi.mudar))(void*)GetProcAddress(m, "WlanSetInterface");
    g_wapi.livre = (decltype(g_wapi.livre))(void*)GetProcAddress(m, "WlanFreeMemory");
    return g_wapi.ok = g_wapi.abrir && g_wapi.fechar && g_wapi.listar && g_wapi.mudar && g_wapi.livre;
}
static void wifi_soltar() {
    if (!g_wlan) return;
    g_wapi.fechar(g_wlan, nullptr); g_wlan = nullptr; g_wifi_prox = 0; g_wifi_ok = -1;
    logf("Wi-Fi: busca de redes normal de novo");
}
// chamado a cada volta. Reaplica de 30 em 30 s porque o Windows religa a busca quando a conexao cai.
static void wifi(bool jogo) {
    ULONGLONG t = GetTickCount64();
    if (!jogo) { if (g_wlan && t - g_wifi_visto > 20000) wifi_soltar(); return; } // 20 s de folga: um Alt+Tab rapido nao religa a busca
    g_wifi_visto = t;
    if (t < g_wifi_prox || !wifi_api()) return;
    g_wifi_prox = t + 30000;
    DWORD ver = 0;
    if (!g_wlan && g_wapi.abrir(2, nullptr, &ver, &g_wlan) != ERROR_SUCCESS) { g_wlan = nullptr; return; } // servico de Wi-Fi parado: PC so com cabo
    PWLAN_INTERFACE_INFO_LIST l = nullptr;
    DWORD e = g_wapi.listar(g_wlan, nullptr, &l);
    if (e != ERROR_SUCCESS || !l) { g_wapi.fechar(g_wlan, nullptr); g_wlan = nullptr; g_wifi_ok = -1; return; } // servico reiniciou: abre de novo na proxima
    int ok = 0, conectadas = 0;
    for (DWORD i = 0; i < l->dwNumberOfItems; i++) {
        if (l->InterfaceInfo[i].isState != wlan_interface_state_connected) continue; // as duas opcoes so valem conectado
        conectadas++;
        const GUID* g = &l->InterfaceInfo[i].InterfaceGuid; BOOL nao = FALSE, sim = TRUE;
        DWORD a = g_wapi.mudar(g_wlan, g, wlan_intf_opcode_background_scan_enabled, sizeof(BOOL), &nao, nullptr);
        DWORD b = g_wapi.mudar(g_wlan, g, wlan_intf_opcode_media_streaming_mode, sizeof(BOOL), &sim, nullptr);
        if (a == ERROR_SUCCESS || b == ERROR_SUCCESS) ok++;
        if (g_wifi_ok < 0) logf("Wi-Fi durante o jogo: sem busca de redes %s, modo de baixa latencia %s", a == ERROR_SUCCESS ? "OK" : "recusado", b == ERROR_SUCCESS ? "OK" : "recusado");
    }
    g_wapi.livre(l);
    if (conectadas) g_wifi_ok = ok;
}

static void mem_prio(HANDLE h, ULONG v) { MEMORY_PRIORITY_INFORMATION m{ v }; SetProcessInformation(h, ProcessMemoryPriority, &m, sizeof(m)); }

static ULONGLONG agora() { FILETIME f; GetSystemTimeAsFileTime(&f); return ((ULONGLONG)f.dwHighDateTime << 32) | f.dwLowDateTime; }

// quem nasce de um processo freado herda os nucleos e a prioridade baixa dele: acha o valor de antes do freio no pai
static const Guardado* pai_freado(DWORD pid, ULONGLONG nasc, bool solta = false) {
    auto p = g_pai.find(pid); if (p == g_pai.end()) return nullptr;
    auto f = g_freados.find(p->second); return f != g_freados.end() && nasc > (solta ? f->second.herda : f->second.quando) ? &f->second : nullptr;
}

// programa fora da lista (um jogo aberto pelo launcher, por exemplo) que herdou o freio do pai: solta na hora
static void soltar_filhos() {
    for (auto& kv : g_pai) {
        if (g_freados.count(kv.first) || !g_freados.count(kv.second)) continue;
        // primeiro so olha, e uma vez por processo: pode ser um jogo com anti-cheat. Acesso de mudanca so para quem herdou mesmo o freio, e uma vez
        HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, kv.first); if (!h) continue;
        ULONGLONG nasc = nascimento(h); auto v = g_vistos.find(kv.first);
        const Guardado* p = v != g_vistos.end() && v->second == nasc ? nullptr : pai_freado(kv.first, nasc, true);
        g_vistos[kv.first] = nasc;
        DWORD_PTR pm = 0, sm = 0; bool aff = false, cls = false;
        if (p) { aff = p->aff && p->aff != (p->aff & g_freio_nucleos) && GetProcessAffinityMask(h, &pm, &sm) && pm == (p->aff & g_freio_nucleos); cls = p->classe && p->classe != g_freio_classe && GetPriorityClass(h) == g_freio_classe; }
        CloseHandle(h); if (!p || (!aff && !cls)) continue;
        h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, kv.first); if (!h) continue;
        if (nascimento(h) == nasc) {
            if (aff) SetProcessAffinityMask(h, p->aff);
            if (cls) SetPriorityClass(h, p->classe);
            MEMORY_PRIORITY_INFORMATION m{ MEMORY_PRIORITY_NORMAL };
            if (GetProcessInformation(h, ProcessMemoryPriority, &m, sizeof(m)) && m.MemoryPriority == MEMORY_PRIORITY_LOW && p->mem > MEMORY_PRIORITY_LOW) mem_prio(h, p->mem);
            ULONG io = 2; if (g_ntget && g_ntset && g_ntget(h, PROC_IO_PRIORITY, &io, sizeof(io), nullptr) == 0 && io == 1 && p->io > 1) { io = p->io; g_ntset(h, PROC_IO_PRIORITY, &io, sizeof(io)); }
        }
        CloseHandle(h);
    }
}

// ---------------- fila da placa de video: com o jogo usando a placa toda, quem esta na classe ociosa (0) so desenha no tempo que sobrar.
// Medido com a placa fraca e um programa de fundo desenhando: Minecraft de 226 para 524 FPS; CS2 +4,5% de FPS e +20% no 1% low. A classe "abaixo do
// normal" e subir a do jogo nao mudaram nada. O Windows recusa quem ainda nao usa a placa, entao tenta de novo a cada 10 s. Os filhos nao herdam.
typedef LONG (WINAPI* KmtPor)(HANDLE, int);
typedef LONG (WINAPI* KmtLer)(HANDLE, int*);
static KmtPor g_kpor = nullptr; static KmtLer g_kler = nullptr;
struct NaFila { ULONGLONG nasc; int antes; };
static std::map<DWORD, NaFila> g_fila; static ULONGLONG g_fila_prox = 0;
// navegador embutido que o proprio jogo abriu (loja, passe, mapa dentro do jogo): e parte dele, nao e fundo
static bool do_jogo(const std::wstring& nome, DWORD pid) { if (nome != L"msedgewebview2.exe") return false; /* o navegador comum que o jogo abriu num link e fundo */ for (int k = 0; k < 5 && pid && g_frente_pid; k++) { auto a = g_pai.find(pid); if (a == g_pai.end()) return false; pid = a->second; if (pid == g_frente_pid) return true; } return false; }
// estes desenham a sobreposicao por cima do jogo (Shift+Tab da Steam): ociosos, ela travaria justo quando a pessoa abre. Ficam so com o freio de CPU, disco e memoria
static const std::set<std::wstring> SOBREPOE = { L"steamwebhelper.exe", L"epicwebhelper.exe", L"epicgameslauncher.exe", L"eadesktop.exe", L"eabackgroundservice.exe", L"ubisoftconnect.exe", L"upc.exe", L"uplaywebcore.exe", L"battle.net.exe", L"galaxyclient.exe", L"galaxyclient helper.exe" };
// devolve a classe de antes; se o Windows recusar a alta, fica pelo menos na normal
static bool fila_devolver(HANDLE h, int antes) { return g_kpor(h, antes) == 0 || (antes > 3 && g_kpor(h, 3) == 0) || g_kpor(h, 2) == 0; }
static void fila_ceder(const std::multimap<std::wstring, DWORD>& procs) {
    ULONGLONG t = GetTickCount64(); if (!g_kpor || !g_kler || t < g_fila_prox) return;
    g_fila_prox = t + 10000; int novos = 0;
    for (auto* lista : { &g_freio.freio, &g_freio.placa }) for (auto& nome : *lista) {
        if (SOBREPOE.count(nome)) continue;
        auto r = procs.equal_range(nome);
        for (auto it = r.first; it != r.second; ++it) {
            if (do_jogo(nome, it->second)) continue;
            HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, FALSE, it->second); if (!h) continue;
            ULONGLONG n = nascimento(h); auto ja = g_fila.find(it->second); int c = -1;
            if ((ja == g_fila.end() || ja->second.nasc != n) && g_kler(h, &c) == 0 && c >= 0 && g_kpor(h, 0) == 0) { g_fila[it->second] = NaFila{ n, c ? c : 2 }; novos++; } // ja ocioso: sobra de um ajustador morto no meio do jogo
            CloseHandle(h);
        }
    }
    if (novos) logf("jogo na frente: %d processo(s) de fundo cedem a placa de video", novos);
}
// Com a placa cheia o tempo todo, quem esta ocioso pode ficar minutos sem vez: no teste, o Edge reiniciou o processo de video dele (2 de 2 vezes) e
// depois de varias quedas ele desenharia sem a placa ate ser reaberto. Com um respiro curto isso nao aconteceu mais (5 de 5, de 8 a 60 ms, a cada 4 a 8 s), sem mudar o FPS do jogo.
// A cada volta (2 s) em vez de 6 s: mesmo FPS e mesmo 1% low no Minecraft, e um video aberto ao lado fica bem menos tempo seguido sem vez.
static ULONGLONG g_respiro = 0;
static void fila_respirar() {
    ULONGLONG t = GetTickCount64(); if (g_fila.empty() || t < g_respiro) return;
    if (!g_respiro) { g_respiro = t + 1500; return; }
    g_respiro = t + 1500; std::vector<std::pair<HANDLE, DWORD>> hs;
    for (auto& x : g_fila) if (HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, FALSE, x.first)) {
        int c = -1; if (nascimento(h) == x.second.nasc && g_kler(h, &c) == 0 && c == 0 && fila_devolver(h, x.second.antes)) hs.push_back({ h, x.first }); else CloseHandle(h);
    }
    Sleep(15);
    for (auto& x : hs) { if (g_kpor(x.first, 0) != 0) g_fila.erase(x.second); CloseHandle(x.first); } // recusou: fila_ceder tenta de novo
}
static void fila_soltar() {
    for (auto& x : g_fila) if (HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, FALSE, x.first)) {
        int c = -1; if (nascimento(h) == x.second.nasc && g_kler(h, &c) == 0 && c == 0) fila_devolver(h, x.second.antes); // so devolve se ninguem mexeu depois
        CloseHandle(h);
    }
    g_fila.clear(); g_fila_prox = g_respiro = 0;
}

// ---------------- chamada de voz: quem esta com o microfone aberto nao pode ficar no ultimo nucleo com prioridade baixa, a voz picota.
// So pergunta ao Windows quem tem sessao de gravacao ativa; nao abre o microfone. Em thread propria: o servico de audio pode demorar, e o freio nao espera
static CRITICAL_SECTION g_mic_cs; static std::map<std::wstring, ULONGLONG> g_mic; static volatile LONG g_mic_jogo = 0; /* processo do jogo na frente; 1 = jogo sem processo conhecido */ static HANDLE g_mic_acorda = nullptr, g_mic_pronto = nullptr;
static std::wstring exe_do(DWORD pid) {
    std::wstring r; HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid); if (!h) return r;
    wchar_t p[MAX_PATH * 2]; DWORD n = MAX_PATH * 2; if (QueryFullProcessImageNameW(h, 0, p, &n)) { r = p; r = r.substr(r.find_last_of(L'\\') + 1); for (auto& c : r) c = minuscula(c); }
    CloseHandle(h); return r;
}
static void ver_mic() {
    static const GUID C_ENUM = { 0xBCDE0395, 0xE52F, 0x467C, { 0x8E, 0x3D, 0xC4, 0x57, 0x92, 0x91, 0x69, 0x2E } }, I_ENUM = { 0xA95664D2, 0x9614, 0x4F35, { 0xA7, 0x46, 0xDE, 0x8D, 0xB6, 0x36, 0x17, 0xE6 } },
        I_MAN2 = { 0x77AA99A0, 0x1BD6, 0x484F, { 0x8B, 0xC7, 0x2C, 0x65, 0x4C, 0x9A, 0x9B, 0x6F } }, I_CTL2 = { 0xBFB7FF88, 0x7239, 0x4FC9, { 0x8F, 0xA2, 0x07, 0xC9, 0x50, 0xBE, 0x9C, 0x6D } };
    std::set<DWORD> pids; IMMDeviceEnumerator* e = nullptr; IMMDeviceCollection* l = nullptr; UINT nd = 0;
    if (FAILED(CoCreateInstance(C_ENUM, nullptr, CLSCTX_ALL, I_ENUM, (void**)&e))) return;
    if (SUCCEEDED(e->EnumAudioEndpoints(eCapture, DEVICE_STATE_ACTIVE, &l))) { l->GetCount(&nd); for (UINT i = 0; i < nd; i++) {
        IMMDevice* d = nullptr; IAudioSessionManager2* m = nullptr; IAudioSessionEnumerator* s = nullptr; int ns = 0;
        if (SUCCEEDED(l->Item(i, &d)) && SUCCEEDED(d->Activate(I_MAN2, CLSCTX_ALL, nullptr, (void**)&m)) && SUCCEEDED(m->GetSessionEnumerator(&s)) && SUCCEEDED(s->GetCount(&ns)))
            for (int k = 0; k < ns; k++) {
                IAudioSessionControl* c = nullptr; IAudioSessionControl2* c2 = nullptr; AudioSessionState st = AudioSessionStateInactive; DWORD pid = 0;
                if (SUCCEEDED(s->GetSession(k, &c)) && SUCCEEDED(c->GetState(&st)) && st == AudioSessionStateActive && SUCCEEDED(c->QueryInterface(I_CTL2, (void**)&c2)) && SUCCEEDED(c2->GetProcessId(&pid)) && pid) pids.insert(pid);
                if (c2) c2->Release(); if (c) c->Release();
            }
        if (s) s->Release(); if (m) m->Release(); if (d) d->Release();
    } l->Release(); }
    e->Release(); std::set<std::wstring> nomes;
    if (!pids.empty()) { // o navegador grava por um processo filho dele mesmo; o WhatsApp e o Teams, pelo WebView; a Steam, por ela ou pela janela dela
        std::map<DWORD, DWORD> pai; HANDLE f = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); PROCESSENTRY32W pe{}; pe.dwSize = sizeof pe;
        if (f != INVALID_HANDLE_VALUE) { if (Process32FirstW(f, &pe)) do pai[pe.th32ProcessID] = pe.th32ParentProcessID; while (Process32NextW(f, &pe)); CloseHandle(f); }
        auto sobe = [&](DWORD p) -> DWORD { auto a = pai.find(p); return a == pai.end() ? 0 : a->second; };
        for (DWORD p : pids) {
            bool jogo = false; DWORD a = p; for (int k = 0; k < 5 && a && !jogo; k++, a = sobe(a)) jogo = a == (DWORD)g_mic_jogo;
            if (jogo) continue; // voz do proprio jogo: quem o abriu (Steam, Epic, navegador do Roblox) continua freado
            for (int k = 0; k < 4 && p; k++, p = sobe(p)) { std::wstring x = exe_do(p); if (x.empty() || (k && !g_freio.freio.count(x))) break; nomes.insert(x); }
        }
        if (nomes.count(L"steam.exe")) nomes.insert(L"steamwebhelper.exe");
        if (nomes.count(L"whatsapp.exe") || nomes.count(L"whatsapp.root.exe") || nomes.count(L"ms-teams.exe")) nomes.insert(L"msedgewebview2.exe");
    }
    EnterCriticalSection(&g_mic_cs); for (auto& x : nomes) g_mic[x] = GetTickCount64(); LeaveCriticalSection(&g_mic_cs);
}
static DWORD WINAPI vigia_mic(void*) {
    if (FAILED(CoInitializeEx(nullptr, COINIT_MULTITHREADED))) return 0;
    for (;;) { WaitForSingleObject(g_mic_acorda, g_mic_jogo ? 3000 : INFINITE); if (g_mic_jogo) ver_mic(); SetEvent(g_mic_pronto); }
}
// 20 s de folga: programa que fecha e abre o microfone no meio da conversa nao fica indo e voltando
static bool em_chamada(const std::wstring& exe) { EnterCriticalSection(&g_mic_cs); auto m = g_mic.find(exe); bool r = m != g_mic.end() && GetTickCount64() - m->second < 20000; LeaveCriticalSection(&g_mic_cs); return r; }
static void mic(bool jogo) {
    if (!g_mic_acorda) {
        InitializeCriticalSection(&g_mic_cs); g_mic_acorda = CreateEventW(nullptr, FALSE, FALSE, nullptr); g_mic_pronto = CreateEventW(nullptr, FALSE, FALSE, nullptr);
        if (HANDLE t = CreateThread(nullptr, 0, vigia_mic, nullptr, 0, nullptr)) { SetThreadPriority(t, THREAD_PRIORITY_LOWEST); CloseHandle(t); } // conversa com o servico de audio: tem menos pressa que o freio, mas precisa rodar com a CPU cheia
    }
    LONG novo = !jogo ? 0 : g_frente_pid ? (LONG)g_frente_pid : g_mic_jogo ? g_mic_jogo : 1, velho = InterlockedExchange(&g_mic_jogo, novo);
    if (!jogo || velho) return;
    ResetEvent(g_mic_pronto); SetEvent(g_mic_acorda); WaitForSingleObject(g_mic_pronto, 1000); // a conversa que ja estava aberta nao engasga nem no comeco
}

static bool soltar_um(DWORD pid, const Guardado& g, NtSIP set) {
    HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, FALSE, pid); if (!h) return false;
    bool mesmo = nascimento(h) == g.nasc; // o numero pode ter sido reaproveitado pelo Windows
    if (mesmo) {
        if (g.classe && GetPriorityClass(h) == g_freio_classe) SetPriorityClass(h, g.classe);
        mem_prio(h, g.mem); ULONG io = g.io; if (set) set(h, PROC_IO_PRIORITY, &io, sizeof(io));
        DWORD_PTR pm = 0, sm = 0; // so devolve os nucleos se ninguem mexeu neles depois
        if (g.aff && GetProcessAffinityMask(h, &pm, &sm) && pm == (g.aff & g_freio_nucleos)) SetProcessAffinityMask(h, g.aff);
        if (g_freio_eco) { PROCESS_POWER_THROTTLING_STATE e = g.eco; SetProcessInformation(h, ProcessPowerThrottling, &e, sizeof e); }
    }
    CloseHandle(h); return mesmo;
}
static void soltar_chamada(const std::wstring& nome, NtSIP set) {
    int n = 0; for (auto it = g_freados.begin(); it != g_freados.end();) if (it->second.exe == nome) { n += soltar_um(it->first, it->second, set); it = g_freados.erase(it); } else ++it;
    if (n) logf("jogo na frente: %s esta com o microfone aberto, %d processo(s) sem freio", narrow(nome).c_str(), n);
}

static void recuperar(const std::multimap<std::wstring, DWORD>& procs, const std::wstring* so = nullptr);
static void frear(const std::multimap<std::wstring, DWORD>& procs, NtSIP set, NtQIP get) {
    int novos = 0;
    bool chamada = false; for (auto& kv : g_freados) if (em_chamada(kv.second.exe)) { chamada = true; break; }
    if (chamada) { soltar_filhos(); for (auto& nome : g_freio.freio) if (em_chamada(nome)) soltar_chamada(nome, set); }
    for (auto& nome : g_freio.freio) {
        if (em_chamada(nome)) { recuperar(procs, &nome); continue; } // o filho que nasceu freado no instante em que o pai foi solto
        auto r = procs.equal_range(nome);
        for (auto it = r.first; it != r.second; ++it) {
            if (g_freados.count(it->second) || do_jogo(nome, it->second)) continue;
            HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, FALSE, it->second); if (!h) continue;
            Guardado g; g.exe = nome; g.classe = GetPriorityClass(h); g.nasc = nascimento(h); g.quando = agora();
            const Guardado* pai = pai_freado(it->second, g.nasc); if (pai) g.quando = g.nasc; /* ja nasceu freado: os filhos dele tambem */ if (pai && g.classe == g_freio_classe) g.classe = pai->classe;
            MEMORY_PRIORITY_INFORMATION m{ MEMORY_PRIORITY_NORMAL }; GetProcessInformation(h, ProcessMemoryPriority, &m, sizeof(m)); g.mem = m.MemoryPriority; if (pai && g.mem == MEMORY_PRIORITY_LOW) g.mem = pai->mem;
            ULONG io = 2; if (get) get(h, PROC_IO_PRIORITY, &io, sizeof(io), nullptr); g.io = pai && io == 1 ? pai->io : io; // filho herda o disco baixo do pai
            // sobra de um ajustador morto no meio do jogo: ninguem mais deixa as quatro marcas juntas. O original dele se perdeu; vale o padrao do Windows
            PROCESS_POWER_THROTTLING_STATE ec{ 1, 0, 0 }; GetProcessInformation(h, ProcessPowerThrottling, &ec, sizeof(ec));
            bool sobra = !pai && g_freio_eco && (ec.StateMask & 1) && g.mem == MEMORY_PRIORITY_LOW && io == 1 && (g.classe == g_freio_classe || g.classe == IDLE_PRIORITY_CLASS);
            if (sobra) { if (g.classe == g_freio_classe) g.classe = NORMAL_PRIORITY_CLASS; g.mem = MEMORY_PRIORITY_NORMAL; g.io = 2; }
            // quem ja esta em prioridade ociosa (aba escondida do navegador) continua assim
            if (g.classe && g.classe != IDLE_PRIORITY_CLASS) SetPriorityClass(h, g_freio_classe);
            mem_prio(h, MEMORY_PRIORITY_LOW);
            ULONG baixa = 1; if (set && io > 1) set(h, PROC_IO_PRIORITY, &baixa, sizeof(baixa));
            // so prioridade recupera pouco (o Windows poe a thread do jogo na fila de um nucleo ocupado); confinar em poucos nucleos resolve
            DWORD_PTR sm = 0; g.aff = 0;
            if (g_freio_nucleos && GetProcessAffinityMask(h, &g.aff, &sm) && (g.aff & g_freio_nucleos)) {
                if (pai && pai->aff && g.aff == (pai->aff & g_freio_nucleos)) g.aff = pai->aff; else if (sobra && g.aff == (sm & g_freio_nucleos)) g.aff = sm;
                SetProcessAffinityMask(h, g.aff & g_freio_nucleos);
            } else g.aff = 0;
            g.eco = PROCESS_POWER_THROTTLING_STATE{ 1, 0, 0 };
            if (g_freio_eco) { if (!sobra) g.eco = ec; g.eco.Version = 1; PROCESS_POWER_THROTTLING_STATE e = g.eco; e.ControlMask |= 1; e.StateMask |= 1; SetProcessInformation(h, ProcessPowerThrottling, &e, sizeof(e)); }
            CloseHandle(h); g.herda = sobra ? g.nasc : g.quando; /* sobra: o jogo que ela abriu antes desta volta tambem herdou o freio */ g_freados[it->second] = g; novos++;
        }
    }
    soltar_filhos();
    if (novos) logf("jogo na frente: %d processo(s) de fundo com prioridade baixa", novos);
}

// ajustador morto no meio do jogo (Gerenciador de Tarefas, antivirus): os programas ficavam freados ate o proximo jogo. Ao abrir, devolve ao padrao do Windows
// quem tem as quatro marcas juntas, que so o freio deixa
static void recuperar(const std::multimap<std::wstring, DWORD>& procs, const std::wstring* so) {
    int n = 0;
    if (g_freio_eco) for (auto& nome : g_freio.freio) {
        if (so && nome != *so) continue;
        auto r = procs.equal_range(nome);
        for (auto it = r.first; it != r.second; ++it) {
            HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, FALSE, it->second); if (!h) continue;
            MEMORY_PRIORITY_INFORMATION m{ MEMORY_PRIORITY_NORMAL }; GetProcessInformation(h, ProcessMemoryPriority, &m, sizeof(m));
            ULONG io = 2; if (g_ntget) g_ntget(h, PROC_IO_PRIORITY, &io, sizeof(io), nullptr);
            PROCESS_POWER_THROTTLING_STATE ec{ 1, 0, 0 }; GetProcessInformation(h, ProcessPowerThrottling, &ec, sizeof(ec)); DWORD c = GetPriorityClass(h);
            if ((ec.StateMask & 1) && m.MemoryPriority == MEMORY_PRIORITY_LOW && io == 1 && (c == g_freio_classe || c == IDLE_PRIORITY_CLASS)) {
                if (c == g_freio_classe) SetPriorityClass(h, NORMAL_PRIORITY_CLASS);
                mem_prio(h, MEMORY_PRIORITY_NORMAL); io = 2; if (g_ntset) g_ntset(h, PROC_IO_PRIORITY, &io, sizeof(io));
                DWORD_PTR pm = 0, sm = 0; if (g_freio_nucleos && GetProcessAffinityMask(h, &pm, &sm) && pm == (sm & g_freio_nucleos)) SetProcessAffinityMask(h, sm);
                PROCESS_POWER_THROTTLING_STATE livre{ 1, 0, 0 }; SetProcessInformation(h, ProcessPowerThrottling, &livre, sizeof(livre)); n++;
            }
            CloseHandle(h);
        }
    }
    if (so) return;
    int v = 0;
    if (g_kpor && g_kler) for (auto* lista : { &g_freio.freio, &g_freio.placa }) for (auto& nome : *lista) {
        auto r = procs.equal_range(nome);
        for (auto it = r.first; it != r.second; ++it) if (HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_INFORMATION, FALSE, it->second)) { int c = -1; if (g_kler(h, &c) == 0 && c == 0 && g_kpor(h, 2) == 0) v++; CloseHandle(h); }
    }
    if (n || v) logf("sobra de um ajustador que parou no meio do jogo: %d processo(s) de volta ao normal, %d na placa de video", n, v);
}

static void soltar(NtSIP set) {
    int n = 0; soltar_filhos(); // quem nasceu entre a ultima volta e a saida do jogo
    for (auto& kv : g_freados) n += soltar_um(kv.first, kv.second, set);
    if (n) logf("saiu do jogo: %d processo(s) de volta ao normal", n);
    g_freados.clear(); g_vistos.clear();
}

// ---------------- resolucao menor so durante o jogo
static bool g_tela = false; static std::set<std::wstring> g_tela_jogos;
struct Tela { std::wstring monitor; HWND jan = nullptr; DWORD pid = 0; ULONGLONG fora = 0, quando = 0; bool conferiu = false, falhou = false; int sumiu = 0; };
static Tela g_t; static std::set<DWORD> g_tela_nao; // jogos que nao acompanharam a troca: nao tenta de novo
static bool cobre(HWND w, const MONITORINFOEXW& m) {
    RECT r; return GetWindowRect(w, &r) && abs(r.left - m.rcMonitor.left) <= 2 && abs(r.top - m.rcMonitor.top) <= 2 && abs(r.right - m.rcMonitor.right) <= 2 && abs(r.bottom - m.rcMonitor.bottom) <= 2;
}
static void tela_volta(const char* por) {
    if (g_t.monitor.empty()) return;
    if (GetTickCount64() - g_t.quando < 10000) g_tela_nao.insert(g_t.pid); // voltou logo depois da troca: o jogo nao se deu bem com ela, e insistir faria a tela piscar
    LONG r = ChangeDisplaySettingsExW(g_t.monitor.c_str(), nullptr, nullptr, 0, nullptr);
    if (r == DISP_CHANGE_SUCCESSFUL) { logf("tela: resolucao de volta (%s)", por); g_t = Tela(); return; }
    DEVMODEW a{}, f{}; a.dmSize = f.dmSize = sizeof a; // monitor tirado do cabo, ou ja no modo gravado: nao ha o que devolver
    bool leu = EnumDisplaySettingsExW(g_t.monitor.c_str(), ENUM_CURRENT_SETTINGS, &a, 0); if (leu) g_t.sumiu = 0; else g_t.sumiu++; // uma falha so pode ser o driver reiniciando
    if (g_t.sumiu >= 5 || (leu && EnumDisplaySettingsExW(g_t.monitor.c_str(), ENUM_REGISTRY_SETTINGS, &f, 0) && f.dmPelsWidth == a.dmPelsWidth && f.dmPelsHeight == a.dmPelsHeight)) { logf("tela: nada a devolver neste monitor"); g_t = Tela(); return; }
    if (!g_t.falhou) logf("tela: nao deu para voltar agora (%ld); tento de novo a cada 2 s", r); // tela de bloqueio ou UAC aberto
    g_t.falhou = true;
}
// 720 linhas, ou o mais perto disso com a mesma proporcao: entre 540 linhas e 70% da altura nativa, na maior taxa de Hz que o monitor da nesse tamanho
static bool tela_modo(const wchar_t* mon, const DEVMODEW& agora, DEVMODEW& melhor) {
    bool tem = false; DEVMODEW m{}; m.dmSize = sizeof m; bool pe = agora.dmPelsHeight > agora.dmPelsWidth; DWORD la = pe ? agora.dmPelsHeight : agora.dmPelsWidth, aa = pe ? agora.dmPelsWidth : agora.dmPelsHeight;
    for (DWORD i = 0; EnumDisplaySettingsExW(mon, i, &m, 0); i++) {
        DWORD l = m.dmPelsWidth, a = m.dmPelsHeight; if (pe) { DWORD x = l; l = a; a = x; }
        if (m.dmDisplayFrequency + 1 < agora.dmDisplayFrequency) continue; // monitor que so faz 720p a 60 Hz fica como esta: perder Hz piora o jogo
        if (m.dmBitsPerPel != agora.dmBitsPerPel || a < 540 || a * 10 > aa * 7 || labs((long)(l * aa) - (long)(a * la)) > (long)(aa * 12)) continue;
        long d = labs((long)a - 720), dm = 0; if (tem) dm = labs((long)(pe ? melhor.dmPelsWidth : melhor.dmPelsHeight) - 720);
        if (!tem || d < dm || (d == dm && m.dmDisplayFrequency > melhor.dmDisplayFrequency)) { melhor = m; tem = true; }
    }
    return tem;
}
static void tela(bool jogo) {
    HWND w = GetForegroundWindow(); MONITORINFOEXW m{}; m.cbSize = sizeof m;
    if (!g_t.monitor.empty()) {
        if (g_t.falhou) { tela_volta("nova tentativa"); return; }
        if (!IsWindow(g_t.jan) || !IsWindowVisible(g_t.jan) || IsIconic(g_t.jan)) { tela_volta("o jogo fechou ou foi minimizado"); return; }
        if (!g_t.conferiu && GetTickCount64() - g_t.quando > 3500) {
            g_t.conferiu = true;
            if (GetMonitorInfoW(MonitorFromWindow(g_t.jan, MONITOR_DEFAULTTONEAREST), &m) && !cobre(g_t.jan, m)) { g_tela_nao.insert(g_t.pid); tela_volta("o jogo nao acompanhou a troca"); return; }
        }
        if (w == g_t.jan) g_t.fora = 0; else if (!g_t.fora) g_t.fora = GetTickCount64(); else if (GetTickCount64() - g_t.fora > 8000) tela_volta("a pessoa saiu do jogo");
        return;
    }
    if (!jogo || !w || !g_tela_jogos.count(g_frente_exe) || g_tela_nao.count(g_frente_pid)) return;
    if (!GetMonitorInfoW(MonitorFromWindow(w, MONITOR_DEFAULTTONEAREST), &m) || !cobre(w, m)) return; // so em tela cheia
    DEVMODEW a{}, n{}; a.dmSize = n.dmSize = sizeof a; if (!EnumDisplaySettingsExW(m.szDevice, ENUM_CURRENT_SETTINGS, &a, 0) || !tela_modo(m.szDevice, a, n)) { g_tela_nao.insert(g_frente_pid); logf("tela: o monitor nao tem resolucao menor na mesma proporcao e com os mesmos Hz"); return; }
    DEVMODEW f{}; f.dmSize = sizeof f; // a volta usa o modo gravado no Windows: se outro programa ja deixou a tela num modo temporario, nao mexe
    if (!EnumDisplaySettingsExW(m.szDevice, ENUM_REGISTRY_SETTINGS, &f, 0) || f.dmPelsWidth != a.dmPelsWidth || f.dmPelsHeight != a.dmPelsHeight || labs((long)f.dmDisplayFrequency - (long)a.dmDisplayFrequency) > 1) { g_tela_nao.insert(g_frente_pid); logf("tela: outro programa ja mudou a resolucao; nao mexo"); return; }
    n.dmDisplayOrientation = a.dmDisplayOrientation; n.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY | DM_DISPLAYORIENTATION;
    LONG r = ChangeDisplaySettingsExW(m.szDevice, &n, nullptr, CDS_FULLSCREEN, nullptr);
    logf("tela: %s em %lux%lu a %lu Hz -> %s", narrow(g_frente_exe).c_str(), n.dmPelsWidth, n.dmPelsHeight, n.dmDisplayFrequency, r == DISP_CHANGE_SUCCESSFUL ? "OK" : "ERRO");
    if (r != DISP_CHANGE_SUCCESSFUL) { g_tela_nao.insert(g_frente_pid); return; }
    g_t.monitor = m.szDevice; g_t.jan = w; g_t.pid = g_frente_pid; g_t.quando = GetTickCount64();
}

// ---------------- medidor: o que segura o FPS, medido enquanto a pessoa joga
static bool g_medir = false;
struct Sessao { std::wstring exe; DWORD pid = 0; int n = 0, cheia = 0; double jogo = 0, outros = 0, cpu = 0; std::map<std::wstring, double> quem; DWORDLONG livre = ~0ull; ULONGLONG visto = 0; };
static Sessao g_ses; static bool g_med_seguido = false; static ULONGLONG g_med_prox = 0; static ULONGLONG g_cpu0[2];
struct PdhApi {
    decltype(&PdhOpenQueryW) abrir = nullptr; decltype(&PdhAddEnglishCounterW) somar = nullptr; decltype(&PdhCollectQueryData) colher = nullptr;
    decltype(&PdhGetFormattedCounterArrayW) ler = nullptr; bool tentou = false, ok = false; PDH_HQUERY q = nullptr; PDH_HCOUNTER c = nullptr;
};
static PdhApi g_pdh;
static bool pdh_api() { // so carrega quando o primeiro jogo aparece (leva uns 350 ms, uma vez)
    if (g_pdh.tentou) return g_pdh.ok;
    g_pdh.tentou = true;
    HMODULE m = LoadLibraryExW(L"pdh.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32); if (!m) return false;
    g_pdh.abrir = (decltype(g_pdh.abrir))(void*)GetProcAddress(m, "PdhOpenQueryW"); g_pdh.somar = (decltype(g_pdh.somar))(void*)GetProcAddress(m, "PdhAddEnglishCounterW");
    g_pdh.colher = (decltype(g_pdh.colher))(void*)GetProcAddress(m, "PdhCollectQueryData"); g_pdh.ler = (decltype(g_pdh.ler))(void*)GetProcAddress(m, "PdhGetFormattedCounterArrayW");
    if (!g_pdh.abrir || !g_pdh.somar || !g_pdh.colher || !g_pdh.ler) return false;
    if (g_pdh.abrir(nullptr, 0, &g_pdh.q) != 0) return false;
    g_pdh.ok = g_pdh.somar(g_pdh.q, L"\\GPU Engine(*engtype_3D)\\Utilization Percentage", 0, &g_pdh.c) == 0;
    if (!g_pdh.ok) logf("medidor: este Windows nao conta o uso da placa de video");
    return g_pdh.ok;
}
static ULONGLONG u64(const FILETIME& f) { return ((ULONGLONG)f.dwHighDateTime << 32) | f.dwLowDateTime; }
static std::wstring pasta_minha() { wchar_t p[MAX_PATH]; GetModuleFileNameW(nullptr, p, MAX_PATH); std::wstring d = p; return d.substr(0, d.find_last_of(L'\\') + 1); }
// uma linha por jogo, a mais nova em cima, ate 8 jogos. Sessao com menos de 2 min na frente nao diz nada
static void ses_fechar() {
    Sessao s = g_ses; g_ses = Sessao(); g_med_seguido = false;
    if (s.n < 12 || s.exe.empty()) return;
    auto txt = [](const std::wstring& w) { std::string r; int k = WideCharToMultiByte(CP_UTF8, 0, w.c_str(), -1, nullptr, 0, nullptr, nullptr); if (k > 1) { r.resize(k - 1); WideCharToMultiByte(CP_UTF8, 0, w.c_str(), -1, &r[0], k, nullptr, nullptr); } return r; };
    std::string quem; std::vector<std::pair<double, std::wstring>> o; for (auto& x : s.quem) if (x.second / s.n >= 1) o.push_back({ x.second / s.n, x.first });
    std::sort(o.rbegin(), o.rend()); char b[400];
    for (size_t i = 0; i < o.size() && i < 4; i++) { snprintf(b, sizeof b, "%s%s:%.0f", i ? "," : "", txt(o[i].second).c_str(), o[i].first); quem += b; }
    SYSTEMTIME t; GetLocalTime(&t); std::string exe = txt(s.exe);
    snprintf(b, sizeof b, ";min=%d;cheia=%.0f;placa=%.0f;outros=%.0f;cpu=%.0f;livreMB=%llu;quando=%04d-%02d-%02d;quem=", s.n / 6, 100.0 * s.cheia / s.n, s.jogo / s.n, s.outros / s.n, s.cpu / s.n, s.livre / 1048576, t.wYear, t.wMonth, t.wDay);
    std::vector<std::string> l{ "exe=" + exe + b + quem }; std::wstring arq = pasta_minha() + L"sessoes.txt", novo = arq + L".tmp";
    if (FILE* f = _wfopen(arq.c_str(), L"rb")) { char x[2048]; while (l.size() < 8 && fgets(x, sizeof x, f)) { std::string y = x; while (!y.empty() && (y.back() == '\n' || y.back() == '\r')) y.pop_back(); if (!y.empty() && y.rfind("exe=" + exe + ";", 0) != 0) l.push_back(y); } fclose(f); }
    if (FILE* f = _wfopen(novo.c_str(), L"wb")) { for (auto& y : l) fprintf(f, "%s\r\n", y.c_str()); fclose(f); MoveFileExW(novo.c_str(), arq.c_str(), MOVEFILE_REPLACE_EXISTING); }
    logf("medidor: %s, %d min: placa %.0f%% do jogo e %.0f%% de outros, processador %.0f%%", narrow(s.exe).c_str(), s.n / 6, s.jogo / s.n, s.outros / s.n, s.cpu / s.n);
}
static void medir(bool jogo, const std::multimap<std::wstring, DWORD>& procs) {
    ULONGLONG t = GetTickCount64();
    if (g_ses.pid) { // o jogo fechou, ou a pessoa saiu dele ha mais de 10 min
        bool vivo = false; auto r = procs.equal_range(g_ses.exe); for (auto it = r.first; it != r.second; ++it) vivo |= it->second == g_ses.pid;
        if (!vivo || t - g_ses.visto > 600000) ses_fechar();
    }
    if (!jogo || !g_frente_pid) { g_med_seguido = false; return; } // a media so junta intervalos inteiros com o jogo na frente
    if (g_ses.pid && g_ses.pid != g_frente_pid) ses_fechar(); // passou para outro jogo
    g_ses.visto = t; g_ses.pid = g_frente_pid; g_ses.exe = g_frente_exe;
    if ((g_med_seguido && t < g_med_prox) || !pdh_api()) return;
    g_med_prox = t + 10000;
    FILETIME i, k, u; GetSystemTimes(&i, &k, &u); ULONGLONG tot = u64(k) + u64(u), oc = u64(i), dt = tot - g_cpu0[0], doc = oc - g_cpu0[1]; g_cpu0[0] = tot; g_cpu0[1] = oc;
    bool conta = g_med_seguido; g_med_seguido = g_pdh.colher(g_pdh.q) == 0;
    if (!conta || !g_med_seguido) return; // a primeira coleta so marca o comeco
    DWORD tam = 0, n = 0; g_pdh.ler(g_pdh.c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &tam, &n, nullptr); if (!tam) return;
    std::vector<char> b(tam); auto v = (PDH_FMT_COUNTERVALUE_ITEM_W*)b.data(); if (g_pdh.ler(g_pdh.c, PDH_FMT_DOUBLE | PDH_FMT_NOCAP100, &tam, &n, v) != 0) return;
    // por placa: com integrada e dedicada juntas, o que roda na outra placa nao atrapalha o jogo
    std::map<std::wstring, std::map<DWORD, double>> placas;
    for (DWORD j = 0; j < n; j++) {
        DWORD p = 0; std::wstring i = v[j].szName; size_t l1 = i.find(L"_luid_"), l2 = i.find(L"_phys_");
        if (swscanf(i.c_str(), L"pid_%lu_", &p) == 1 && l1 != std::wstring::npos && l2 != std::wstring::npos && l2 > l1 && v[j].FmtValue.CStatus <= 1) placas[i.substr(l1, l2 - l1)][p] += v[j].FmtValue.doubleValue;
    }
    std::map<DWORD, double> uso; double maior = -1; for (auto& x : placas) { auto y = x.second.find(g_ses.pid); double u = y == x.second.end() ? 0 : y->second; if (u > maior) { maior = u; uso = x.second; } }
    std::map<DWORD, std::wstring> nome; for (auto& x : procs) nome[x.second] = x.first;
    g_ses.n++; double total = 0;
    for (auto& x : uso) {
        std::wstring e = nome.count(x.first) ? nome[x.first] : L"";
        total += x.second; if (x.first == g_ses.pid || e == g_ses.exe) { g_ses.jogo += x.second; continue; }
        if (e.empty() || x.second < 0.05) continue;
        g_ses.outros += x.second; if (e != L"dwm.exe" && e != L"system" && e != L"csrss.exe") g_ses.quem[e] += x.second; // o dwm e quem junta as janelas na tela: conta, mas nao e programa de ninguem
    }
    if (total >= 78) g_ses.cheia++; // medido no CS2: com a placa segurando o FPS o contador marca 79 a 86%; com folga, 35 a 64%
    if (dt) g_ses.cpu += 100.0 * (dt - doc) / dt;
    MEMORYSTATUSEX m{}; m.dwLength = sizeof m; if (GlobalMemoryStatusEx(&m) && m.ullAvailPhys < g_ses.livre) g_ses.livre = m.ullAvailPhys;
}

static std::wstring trim(const std::wstring& s) { size_t a = s.find_first_not_of(L" \t\r\n"), b = s.find_last_not_of(L" \t\r\n"); return a == std::wstring::npos ? L"" : s.substr(a, b - a + 1); }

// marca em disco de "fui eu que fechei": sobrevive ao tuner reiniciado no meio do jogo e evita abrir o HWiNFO de quem nunca usou
static std::wstring marca(const Rule& r) {
    wchar_t p[MAX_PATH]; GetModuleFileNameW(nullptr, p, MAX_PATH);
    std::wstring d = p; d = d.substr(0, d.find_last_of(L'\\') + 1); std::wstring n = r.exe; for (auto& c : n) if (!iswalnum(c)) c = L'_';
    return d + L"pausado_" + n + L".txt";
}

static void load_config() {
    wchar_t path[MAX_PATH]; GetModuleFileNameW(nullptr, path, MAX_PATH);
    std::wstring ini = path; ini = ini.substr(0, ini.find_last_of(L'\\') + 1) + REI_INI;
    FILE* f = _wfopen(ini.c_str(), L"r, ccs=UTF-8"); if (!f) { logf("ERRO: nao achei %s", narrow(REI_INI).c_str()); return; }
    static wchar_t line[16384];
    while (fgetws(line, 16384, f)) {
        std::wstring l = trim(line); if (l.empty() || l[0] == L'#') continue;
        if (l.rfind(L"@fundo", 0) == 0) {
            g_freio.on = true; size_t a = 0;
            while (a < l.size()) {
                size_t b = l.find(L';', a); std::wstring tok = trim(l.substr(a, b == std::wstring::npos ? std::wstring::npos : b - a));
                if (tok == L"classe=idle") g_freio_classe = IDLE_PRIORITY_CLASS;
                if (tok == L"eco=1") g_freio_eco = true;
                if (tok.rfind(L"nucleos=", 0) == 0) g_freio_nucleos = (DWORD_PTR)wcstoull(tok.substr(8).c_str(), nullptr, 0);
                std::set<std::wstring>* alvo = tok.rfind(L"freio=", 0) == 0 ? &g_freio.freio : tok.rfind(L"jogos=", 0) == 0 ? &g_freio.jogos : tok.rfind(L"placa=", 0) == 0 ? &g_freio.placa : nullptr;
                if (alvo) { std::wstring v = tok.substr(6); size_t c = 0; while (c <= v.size()) { size_t d = v.find(L',', c); std::wstring x = lower(trim(v.substr(c, d == std::wstring::npos ? std::wstring::npos : d - c))); if (!x.empty()) alvo->insert(x); if (d == std::wstring::npos) break; c = d + 1; } }
                if (b == std::wstring::npos) break; a = b + 1;
            }
            logf("freio do fundo: %zu programa(s)", g_freio.freio.size());
            continue;
        }
        if (l.rfind(L"@jogos=", 0) == 0) { // jogo fora das pastas de loja (WoW, Genshin, emulador portatil) tambem conta
            std::wstring v = l.substr(7); size_t c = 0;
            while (c <= v.size()) { size_t d = v.find(L',', c); std::wstring x = lower(trim(v.substr(c, d == std::wstring::npos ? std::wstring::npos : d - c))); if (!x.empty()) g_freio.jogos.insert(x); if (d == std::wstring::npos) break; c = d + 1; }
            continue;
        }
        if (l.rfind(L"@pastas=", 0) == 0) { // separadas por | ; pasta curta demais (raiz do disco) nao vale
            std::wstring v = l.substr(8); size_t c = 0;
            while (c <= v.size()) { size_t d = v.find(L'|', c); std::wstring x = lower(trim(v.substr(c, d == std::wstring::npos ? std::wstring::npos : d - c))); if (x.size() > 5 && x.find(L'\\', 3) != std::wstring::npos) { if (x.back() != L'\\') x += L'\\'; g_pastas.push_back(x); } if (d == std::wstring::npos) break; c = d + 1; }
            logf("jogos: %zu pasta(s) a mais", g_pastas.size());
            continue;
        }
        if (l.rfind(L"@wifi", 0) == 0) {
            g_wifi = true; size_t a = l.find(L";jogos=");
            if (a != std::wstring::npos) { std::wstring x = lower(trim(l.substr(a + 7))); if (!x.empty()) g_freio.jogos.insert(x); }
            logf("Wi-Fi: sem busca de redes durante o jogo");
            continue;
        }
        if (l.rfind(L"@tela;jogos=", 0) == 0) {
            g_tela = true; std::wstring v = l.substr(12); size_t c = 0;
            while (c <= v.size()) { size_t d = v.find(L',', c); std::wstring x = lower(trim(v.substr(c, d == std::wstring::npos ? std::wstring::npos : d - c))); if (!x.empty()) { g_tela_jogos.insert(x); g_freio.jogos.insert(x); } if (d == std::wstring::npos) break; c = d + 1; }
            logf("tela: resolucao menor em %zu jogo(s)", g_tela_jogos.size());
            continue;
        }
        if (l.rfind(L"@pausa=", 0) == 0) {
            std::wstring v = l.substr(7); size_t a = v.find(L";resume_task="); if (a != std::wstring::npos) { g_pausa.tarefa = trim(v.substr(a + 13)); v = v.substr(0, a); }
            size_t c = 0; while (c <= v.size()) { size_t d = v.find(L',', c); std::wstring x = lower(trim(v.substr(c, d == std::wstring::npos ? std::wstring::npos : d - c))); if (!x.empty()) g_pausa.quem.insert(x); if (d == std::wstring::npos) break; c = d + 1; }
            logf("pausa: %zu programa(s) em qualquer jogo", g_pausa.quem.size());
            continue;
        }
        if (l.rfind(L"@nvidia=", 0) == 0) { // os valores viram linha de comando: so o formato esperado passa
            g_nvidia = l.substr(8); for (wchar_t c : g_nvidia) if (!iswxdigit(c) && c != L'x' && c != L'=' && c != L' ') { g_nvidia.clear(); break; }
            if (!g_nvidia.empty()) logf("perfil da NVIDIA: vigiado"); continue;
        }
        if (l.rfind(L"@plano=", 0) == 0) { GUID x; std::wstring v = L"{" + trim(l.substr(7)) + L"}"; if (SUCCEEDED(CLSIDFromString(v.c_str(), &x))) { g_plano = v; logf("plano de energia: o do app durante o jogo"); } continue; }
        if (l.rfind(L"@medir", 0) == 0) {
            g_medir = true; size_t a = l.find(L";jogos=");
            if (a != std::wstring::npos) { std::wstring x = lower(trim(l.substr(a + 7))); if (!x.empty()) g_freio.jogos.insert(x); }
            logf("medidor: ligado");
            continue;
        }
        if (l[0] == L'@') continue; // linha de outra versao ou do REI_Fundo
        Rule r; size_t p = 0; bool first = true;
        while (p <= l.size()) {
            size_t q = l.find(L';', p); std::wstring tok = trim(l.substr(p, q == std::wstring::npos ? std::wstring::npos : q - p));
            if (first) { r.exe = tok; first = false; }
            else if (tok.rfind(L"priority=", 0) == 0) { std::wstring v = tok.substr(9); r.prio = v == L"high" ? HIGH_PRIORITY_CLASS : v == L"abovenormal" ? ABOVE_NORMAL_PRIORITY_CLASS : v == L"normal" ? NORMAL_PRIORITY_CLASS : v == L"belownormal" ? BELOW_NORMAL_PRIORITY_CLASS : v == L"idle" ? IDLE_PRIORITY_CLASS : 0; }
            else if (tok.rfind(L"affinity=", 0) == 0) r.aff = (DWORD_PTR)wcstoull(tok.substr(9).c_str(), nullptr, 0);
            else if (tok == L"boost=0") r.semBoost = true;
            else if (tok.rfind(L"sets=", 0) == 0) r.sets = wcstoull(tok.substr(5).c_str(), nullptr, 0);
            else if (tok.rfind(L"pause=", 0) == 0) { std::wstring v = tok.substr(6); size_t a = 0; while (a <= v.size()) { size_t b = v.find(L',', a); std::wstring x = trim(v.substr(a, b == std::wstring::npos ? std::wstring::npos : b - a)); if (!x.empty()) r.pause.push_back(x); if (b == std::wstring::npos) break; a = b + 1; } }
            else if (tok.rfind(L"resume_task=", 0) == 0) r.resumeTask = tok.substr(12);
            else if (tok.rfind(L"abrir=", 0) == 0 && tok.find_first_of(L"\\/:\"") == std::wstring::npos) r.abrir = tok.substr(6); // so nome, e so desta pasta
            if (q == std::wstring::npos) break; p = q + 1;
        }
        if (!r.exe.empty()) { g_rules.push_back(r); logf("regra: %s prio=%lu aff=0x%llX sets=0x%llX pause=%zu", narrow(r.exe).c_str(), r.prio, (unsigned long long)r.aff, r.sets, r.pause.size()); }
    }
    fclose(f);
    if (!g_pausa.quem.empty()) for (auto& r : g_rules) for (size_t i = r.pause.size(); i-- > 0;) if (g_pausa.quem.count(lower(r.pause[i]))) r.pause.erase(r.pause.begin() + i);
}

static void run_task(const std::wstring& task) {
    std::wstring cmd = L"schtasks.exe /Run /TN \"" + task + L"\"";
    STARTUPINFOW si{}; si.cb = sizeof(si); si.dwFlags = STARTF_USESHOWWINDOW; si.wShowWindow = SW_HIDE; PROCESS_INFORMATION pi{};
    if (CreateProcessW(nullptr, &cmd[0], nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, nullptr, &si, &pi)) { WaitForSingleObject(pi.hProcess, 10000); CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
}

// abre uma ferramenta da propria pasta, sem janela e sem esperar
static bool abrir_ferramenta(const std::wstring& exe, const std::wstring& args = L"", DWORD espera = 0) {
    std::wstring p = pasta_minha() + exe, cmd = L"\"" + p + L"\"" + args;
    STARTUPINFOW si{}; si.cb = sizeof(si); si.dwFlags = STARTF_USESHOWWINDOW; si.wShowWindow = SW_HIDE; PROCESS_INFORMATION pi{};
    BOOL ok = CreateProcessW(p.c_str(), &cmd[0], nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, pasta_minha().c_str(), &si, &pi);
    DWORD cod = 0; if (ok) { if (espera) { if (WaitForSingleObject(pi.hProcess, espera) == WAIT_TIMEOUT) { TerminateProcess(pi.hProcess, 1); cod = 1; } else GetExitCodeProcess(pi.hProcess, &cod); } CloseHandle(pi.hThread); CloseHandle(pi.hProcess); } // travada (driver se instalando): nao fica pendurada
    if (!ok || !espera || cod) logf("  %s %s", narrow(exe).c_str(), !ok ? "nao abriu" : cod ? "devolveu erro" : "aberta");
    return ok && !cod;
}
// data do banco de perfis do driver: mudou e assentou por 10 s, confere se o nosso perfil sumiu
static ULONGLONG banco_nvidia() {
    ULONGLONG m = 0; wchar_t p[MAX_PATH]; ExpandEnvironmentStringsW(L"%ProgramData%\\NVIDIA Corporation\\Drs\\", p, MAX_PATH);
    for (auto n : { L"nvdrsdb0.bin", L"nvdrsdb1.bin", L"nvdrssel.bin" }) { WIN32_FILE_ATTRIBUTE_DATA d; if (GetFileAttributesExW((std::wstring(p) + n).c_str(), GetFileExInfoStandard, &d)) { ULONGLONG t = ((ULONGLONG)d.ftLastWriteTime.dwHighDateTime << 32) | d.ftLastWriteTime.dwLowDateTime; if (t > m) m = t; } }
    return m;
}
static void nvidia() {
    static ULONGLONG visto = 0, novo = 0, prox = 0, desde = 0; ULONGLONG ag = GetTickCount64(); if (ag < prox) return; prox = ag + 5000;
    ULONGLONG m = banco_nvidia(); if (!m || m == visto) return;
    if (m != novo) { novo = m; desde = ag; return; }
    if (ag - desde < 10000) return;
    if (!abrir_ferramenta(L"REI_NvDrs.exe", L" seapagou " + g_nvidia, 90000)) { static int falhas = 0; prox = ag + 60000; if (++falhas >= 10) { visto = m; falhas = 0; } return; } // driver ainda se instalando: tenta de novo em um minuto; dez vezes e desiste ate o banco mudar
    visto = banco_nvidia(); if (visto != m) logf("o perfil da NVIDIA tinha sido apagado: posto de volta");
}
// programas que atrapalham qualquer jogo: fecha quando o jogo vem para a frente, reabre quando o processo dele acaba
static std::wstring marca_pausa() { return pasta_minha() + L"pausado_geral.txt"; }
static void pausar(bool jogo, const std::multimap<std::wstring, DWORD>& procs) {
    if (jogo && g_frente_pid) {
        if (g_pausa.pid != g_frente_pid) { g_pausa.pid = g_frente_pid; g_pausa.exe = g_frente_exe; }
        for (auto& q : g_pausa.quem) { // a cada volta: aberto no meio do jogo pelo logon ou por outra tarefa tambem sai
            if (q == g_frente_exe) continue;
            auto r = procs.equal_range(q);
            for (auto it = r.first; it != r.second; ++it) {
                HANDLE h = OpenProcess(PROCESS_TERMINATE, FALSE, it->second); if (!h) continue;
                if (TerminateProcess(h, 0)) { logf("%s na frente: fechado %s", narrow(g_frente_exe).c_str(), narrow(q).c_str()); if (FILE* m = _wfopen(marca_pausa().c_str(), L"w")) { fwprintf(m, L"%lu %ls", g_pausa.pid, g_pausa.exe.c_str()); fclose(m); } }
                CloseHandle(h);
            }
        }
        return;
    }
    static bool lida = false; // ajustador que reiniciou no meio do jogo: a marca diz qual jogo era
    if (!lida) { lida = true; if (!g_pausa.pid) if (FILE* m = _wfopen(marca_pausa().c_str(), L"r")) { wchar_t l[300] = L""; if (fgetws(l, 300, m)) { wchar_t* f = nullptr; DWORD p = wcstoul(l, &f, 10); if (p && f && *f == L' ') { g_pausa.pid = p; g_pausa.exe = lower(trim(f + 1)); } } fclose(m); } }
    if (g_pausa.pid) { // o jogo ainda esta aberto (Alt+Tab)?
        auto r = procs.equal_range(g_pausa.exe); for (auto it = r.first; it != r.second; ++it) if (it->second == g_pausa.pid) return;
        g_pausa.pid = 0;
    }
    if (GetFileAttributesW(marca_pausa().c_str()) == INVALID_FILE_ATTRIBUTES) return;
    DeleteFileW(marca_pausa().c_str()); bool falta = false; for (auto& q : g_pausa.quem) falta |= procs.find(q) == procs.end();
    if (falta && !g_pausa.tarefa.empty()) { run_task(g_pausa.tarefa); logf("jogo fechado: reaberto via tarefa %s", narrow(g_pausa.tarefa).c_str()); }
}

// plano de energia do app so enquanto o jogo esta aberto, e so se o ativo for mais lento
#ifndef REI_SEM_MAIN
static std::wstring marca_plano() { return pasta_minha() + L"plano_jogo" SUF L".txt"; }
static std::wstring guid_txt(const GUID& g) { wchar_t t[64] = L""; StringFromGUID2(g, t, 64); return t; }
static bool plano_lento(const GUID& ativo, const GUID& nosso) {
    static const GUID CPU = { 0x54533251, 0x82be, 0x4824, { 0x96, 0xc1, 0x47, 0xb6, 0x0b, 0x74, 0x0d, 0x00 } };
    struct Aj { GUID g; int sentido; }; // +1 = numero maior e mais rapido; -1 = menor e mais rapido; 0 = so importa estar desligado
    static const Aj AJ[] = { { { 0x36687f9e, 0xe3a5, 0x4dbf, { 0xb1, 0xdc, 0x15, 0xeb, 0x38, 0x1c, 0x68, 0x63 } }, -1 }, // preferencia de energia
        { { 0x36687f9e, 0xe3a5, 0x4dbf, { 0xb1, 0xdc, 0x15, 0xeb, 0x38, 0x1c, 0x68, 0x64 } }, -1 },  // idem nos nucleos de desempenho do Intel hibrido
        { { 0x893dee8e, 0x2bef, 0x41e0, { 0x89, 0xc6, 0xb5, 0x5d, 0x09, 0x29, 0x96, 0x4c } }, 1 },   // minimo do processador
        { { 0x0cc5b647, 0xc1df, 0x4637, { 0x89, 0x1a, 0xde, 0xc3, 0x5c, 0x31, 0x85, 0x83 } }, 1 },   // nucleos acordados
        { { 0xbc5038f7, 0x23e0, 0x4960, { 0x96, 0xda, 0x33, 0xab, 0xaf, 0x59, 0x35, 0xec } }, 1 },   // teto do processador
        { { 0xbe337238, 0x0d82, 0x4146, { 0xa9, 0x60, 0x4f, 0x37, 0x49, 0xd4, 0x70, 0xc7 } }, 0 } }; // turbo
    for (auto& a : AJ) {
        DWORD x = 0, y = 0; if (PowerReadACValueIndex(nullptr, &ativo, &CPU, &a.g, &x) || PowerReadACValueIndex(nullptr, &nosso, &CPU, &a.g, &y)) continue;
        if (a.sentido > 0 ? x < y : a.sentido < 0 ? x > y + 10 : !x && y) return true;
    }
    return false;
}
static void plano_volta() {
    FILE* m = _wfopen(marca_plano().c_str(), L"r"); if (!m) return;
    wchar_t l[300] = L"", v[100] = L""; fgetws(l, 300, m); fgetws(v, 100, m); fclose(m); DeleteFileW(marca_plano().c_str());
    GUID antes, nosso, *a = nullptr; if (FAILED(CLSIDFromString(trim(v).c_str(), &antes)) || FAILED(CLSIDFromString(g_plano.c_str(), &nosso)) || PowerGetActiveScheme(nullptr, &a) || !a) return;
    bool meu = IsEqualGUID(*a, nosso); LocalFree(a); if (!meu) return; // alguem ja escolheu outro: vale a escolha
    logf("jogo fechado: plano de energia de antes %s", PowerSetActiveScheme(nullptr, &antes) ? "NAO VOLTOU" : "de volta");
}
static void plano(bool jogo, const std::multimap<std::wstring, DWORD>& procs) {
    static DWORD pid = 0; static std::wstring exe; static ULONGLONG desde = 0; static int vezes = 0; static bool lida = false;
    if (!lida) { lida = true; if (FILE* m = _wfopen(marca_plano().c_str(), L"r")) { wchar_t l[300] = L""; if (fgetws(l, 300, m)) { wchar_t* f = nullptr; DWORD p = wcstoul(l, &f, 10); if (p && f && *f == L' ') { pid = p; exe = lower(trim(f + 1)); vezes = 2; } } fclose(m); } } // reiniciado no meio do jogo
    if (jogo && g_frente_pid) {
        if (pid != g_frente_pid) { pid = g_frente_pid; exe = g_frente_exe; desde = GetTickCount64(); vezes = 0; }
        if (vezes >= 2 || (vezes && GetTickCount64() - desde > 120000)) return; // o programa da fabricante costuma trocar logo que o jogo abre: uma segunda vez e chega, sem briga
        SYSTEM_POWER_STATUS e; if (GetSystemPowerStatus(&e) && e.ACLineStatus == 0) return;
        GUID nosso, *a = nullptr; if (FAILED(CLSIDFromString(g_plano.c_str(), &nosso)) || PowerGetActiveScheme(nullptr, &a) || !a) return;
        GUID at = *a; LocalFree(a); if (IsEqualGUID(at, nosso) || !plano_lento(at, nosso)) { if (!vezes) vezes = 1; return; }
        vezes++; FILE* m = _wfopen(marca_plano().c_str(), L"w"); if (!m) return; fwprintf(m, L"%lu %ls\n%ls\n", pid, exe.c_str(), guid_txt(at).c_str()); fclose(m);
        DWORD r = PowerSetActiveScheme(nullptr, &nosso); if (r) DeleteFileW(marca_plano().c_str()); // o plano do app foi apagado: o guardiao o traz de volta no logon
        logf("%s na frente: plano de energia mais lento trocado pelo do app -> %s", narrow(exe).c_str(), r ? "FALHOU" : "OK");
        return;
    }
    if (!pid) return;
    auto r = procs.equal_range(exe); for (auto it = r.first; it != r.second; ++it) if (it->second == pid) return; // ainda aberto (Alt+Tab)
    pid = 0; plano_volta();
}
#endif

// Windows Update e busca rodam como SYSTEM: sem este privilegio (que o administrador ja tem, so vem desligado) o Windows recusa baixar a prioridade deles
static void privilegio() {
    HANDLE t; if (!OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, &t)) return;
    TOKEN_PRIVILEGES p{}; p.PrivilegeCount = 1; p.Privileges[0].Attributes = SE_PRIVILEGE_ENABLED;
    if (LookupPrivilegeValueW(nullptr, L"SeDebugPrivilege", &p.Privileges[0].Luid)) AdjustTokenPrivileges(t, FALSE, &p, sizeof p, nullptr, nullptr);
    CloseHandle(t);
}

#ifndef REI_SEM_MAIN // o REI_Fundo.cpp usa este arquivo inteiro, menos o laco
int WINAPI WinMain(HINSTANCE, HINSTANCE, LPSTR, int) {
    HANDLE mtx = CreateMutexW(nullptr, TRUE, L"Global\\REI_GameTuner_Singleton" SUF);
    if (!mtx || GetLastError() == ERROR_ALREADY_EXISTS) return 0;
    // o freio precisa agir mesmo com a CPU toda ocupada pelo jogo (ele acorda a cada 2 s e trabalha menos de 1 ms). Quase todo jogo roda em prioridade Alta:
    // em Normal, num processador de 4 threads cheio, o ajustador ficava sem vez e o respiro da fila da placa (15 ms) podia esticar no meio da partida
    SetPriorityClass(GetCurrentProcess(), HIGH_PRIORITY_CLASS); conj_inicia();
    HANDLE sair = CreateEventW(nullptr, TRUE, FALSE, L"Global\\REI_GameTuner_Sair" SUF);
    if (sair) ResetEvent(sair);
    privilegio();
    load_config(); if (g_rules.empty() && !g_freio.on && !g_wifi && !g_medir && !g_tela && g_pausa.quem.empty() && g_nvidia.empty() && g_plano.empty()) return 1;
    HMODULE nt = GetModuleHandleW(L"ntdll.dll");
    NtSIP ntset = (NtSIP)(void*)GetProcAddress(nt, "NtSetInformationProcess"); NtQIP ntget = (NtQIP)(void*)GetProcAddress(nt, "NtQueryInformationProcess"); g_ntset = ntset; g_ntget = ntget;
    if (HMODULE g = LoadLibraryExW(L"gdi32.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32)) { g_kpor = (KmtPor)(void*)GetProcAddress(g, "D3DKMTSetProcessSchedulingPriorityClass"); g_kler = (KmtLer)(void*)GetProcAddress(g, "D3DKMTGetProcessSchedulingPriorityClass"); }
    logf("REI_GameTuner iniciado (%zu regra(s))", g_rules.size());
    std::set<DWORD> tuned; std::map<DWORD, int> recusas; // anti-cheat que recusa a mudanca: tres vezes e nao pede mais
    bool primeira = true;
    for (;;) {
        std::multimap<std::wstring, DWORD> procs;
        g_pai.clear(); HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snap != INVALID_HANDLE_VALUE) {
            PROCESSENTRY32W pe{}; pe.dwSize = sizeof(pe);
            if (Process32FirstW(snap, &pe)) do { std::wstring n = pe.szExeFile; for (auto& c : n) c = minuscula(c); procs.insert({n, pe.th32ProcessID}); g_pai[pe.th32ProcessID] = pe.th32ParentProcessID; } while (Process32NextW(snap, &pe));
            CloseHandle(snap);
        }
        if (primeira && g_freio.on) recuperar(procs);
        bool naFrente = (g_freio.on || g_wifi || g_medir || g_tela || !g_pausa.quem.empty() || !g_plano.empty()) && jogo_na_frente();
        if (!g_pausa.quem.empty()) pausar(naFrente, procs);
        if (!g_nvidia.empty()) nvidia();
        if (!g_plano.empty()) plano(naFrente, procs);
        if (g_tela) tela(naFrente);
        if (g_wifi) wifi(naFrente);
        if (g_medir) medir(naFrente, procs);
        if (g_freio.on) {
            mic(naFrente);
            // Alt+Tab rapido (Discord, mapa no navegador) nao solta e prende tudo de novo: so solta depois de 8 s fora do jogo
            static ULONGLONG fora = 0;
            if (naFrente) { fora = 0; frear(procs, ntset, ntget); fila_ceder(procs); fila_respirar(); }
            else { if (!fora) fora = GetTickCount64(); if (GetTickCount64() - fora >= 8000) { if (!g_freados.empty()) soltar(ntset); if (!g_fila.empty()) fila_soltar(); } }
        }
        std::set<DWORD> alive;
        for (auto& r : g_rules) {
            std::wstring key = r.exe; for (auto& c : key) c = minuscula(c);
            auto range = procs.equal_range(key); bool running = range.first != range.second;
            // marca que sobrou de um tuner que saiu no meio do jogo: com o jogo fechado agora, ela não vale mais
            if (primeira && !running) DeleteFileW(marca(r).c_str());
            for (auto it = range.first; it != range.second; ++it) {
                DWORD pid = it->second; alive.insert(pid); if (!r.prio && !r.aff && !r.sets) continue; // linha que so abre ferramenta ou pausa: nem pede acesso ao jogo
                HANDLE hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid); if (!hp) continue;
                { DWORD_PTR pm = 0, sm = 0; DWORD pc = GetPriorityClass(hp); bool temAff = r.aff && GetProcessAffinityMask(hp, &pm, &sm); ULONGLONG cj = r.sets ? conj_le(hp) : CONJ_ERRO, quer = r.sets & conj_todos(); bool temConj = quer && cj != CONJ_ERRO;
                  bool falta = (r.prio && pc != r.prio) || (temAff && pm != (r.aff & sm)) || (temConj && cj != quer); BOOL sb = TRUE; if (r.semBoost && GetProcessPriorityBoost(hp, &sb) && !sb) falta = true; CloseHandle(hp); if (!falta) { tuned.insert(pid); continue; } // ja esta certo: nem pede acesso de mudanca
                  // ja ajustado e mudado por outro (Process Lasso, a pessoa): so volta se for o padrao do Windows (o CS2 zera a afinidade ~10 s depois de abrir); brigar a cada 2 s troca as threads de nucleo o tempo todo
                  if (tuned.count(pid) && (!r.prio || pc != NORMAL_PRIORITY_CLASS) && (!temAff || pm != sm) && (!temConj || cj != 0)) continue; }
                if (recusas[pid] >= 3) continue;
                hp = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
                if (!hp) { recusas[pid]++; continue; }
                bool first = tuned.insert(pid).second;
                Era& era = g_era[pid]; { ULONGLONG n = nascimento(hp); if (era.nasc != n) { era = Era{}; era.nasc = n; DWORD_PTR pm = 0, sm = 0; if (GetProcessAffinityMask(hp, &pm, &sm)) era.aff = pm; era.classe = GetPriorityClass(hp); ULONGLONG cj = conj_le(hp); era.sets = cj == CONJ_ERRO ? 0 : cj; } if (r.prio) era.prio = r.prio; if (r.sets) era.posSets = r.sets & conj_todos(); if (r.aff) { DWORD_PTR pm = 0, sm = 0; if (GetProcessAffinityMask(hp, &pm, &sm)) era.pos = r.aff & sm; } }
                if (r.prio && GetPriorityClass(hp) != r.prio) { BOOL ok = SetPriorityClass(hp, r.prio); if (!ok) recusas[pid]++; if (first || !ok) logf("%s pid=%lu prioridade -> %s", narrow(r.exe).c_str(), pid, ok ? "OK" : "FALHOU"); }
                if (r.aff) { DWORD_PTR pm = 0, sm = 0; if (GetProcessAffinityMask(hp, &pm, &sm) && pm != (r.aff & sm)) { BOOL ok = SetProcessAffinityMask(hp, r.aff & sm); if (!ok) recusas[pid]++; logf("%s pid=%lu afinidade 0x%llX -> 0x%llX %s", narrow(r.exe).c_str(), pid, (unsigned long long)pm, (unsigned long long)(r.aff & sm), ok ? "OK" : "FALHOU"); } }
                if (BOOL sb = TRUE; r.semBoost && GetProcessPriorityBoost(hp, &sb) && !sb) { BOOL ok = SetProcessPriorityBoost(hp, TRUE); if (ok) era.semBoost = true; else recusas[pid]++; logf("%s pid=%lu sem empurrao de prioridade -> %s", narrow(r.exe).c_str(), pid, ok ? "OK" : "FALHOU"); }
                if (ULONGLONG quer = r.sets & conj_todos()) { ULONGLONG cj = conj_le(hp); if (cj != CONJ_ERRO && cj != quer) { bool ok = conj_poe(hp, quer); if (!ok) recusas[pid]++; logf("%s pid=%lu nucleos preferidos 0x%llX -> 0x%llX %s", narrow(r.exe).c_str(), pid, cj, quer, ok ? "OK" : "FALHOU"); } }
                CloseHandle(hp);
            }
            if (running && !r.active) {
                r.active = true; if (!r.abrir.empty()) { logf("%s aberto", narrow(r.exe).c_str()); abrir_ferramenta(r.abrir); }
                if (!r.pause.empty()) logf("%s aberto -> pausando %zu programa(s)", narrow(r.exe).c_str(), r.pause.size());
                for (auto& pn : r.pause) {
                    std::wstring k = pn; for (auto& c : k) c = minuscula(c);
                    auto pr = procs.equal_range(k);
                    for (auto it = pr.first; it != pr.second; ++it) {
                        HANDLE hk = OpenProcess(PROCESS_TERMINATE, FALSE, it->second);
                        if (hk) { if (TerminateProcess(hk, 0)) { r.paused = true; logf("  fechado %s pid=%lu", narrow(pn).c_str(), it->second); } CloseHandle(hk); }
                    }
                }
                if (r.paused) { HANDLE hm = CreateFileW(marca(r).c_str(), GENERIC_WRITE, 0, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, nullptr); if (hm != INVALID_HANDLE_VALUE) CloseHandle(hm); }
            } else if (!running && r.active) {
                r.active = false; if (!r.pause.empty()) logf("%s fechado", narrow(r.exe).c_str());
                // Reabre só o que o tuner fechou (nesta execução ou numa anterior, pela marca em disco): quem não usava o HWiNFO não ganha ele aberto
                bool missing = false, fechei = r.paused || GetFileAttributesW(marca(r).c_str()) != INVALID_FILE_ATTRIBUTES;
                for (auto& pn : r.pause) { std::wstring k = pn; for (auto& c : k) c = minuscula(c); if (procs.find(k) == procs.end()) missing = true; }
                DeleteFileW(marca(r).c_str());
                if (missing && fechei && !r.resumeTask.empty()) { Sleep(3000); run_task(r.resumeTask); logf("  reaberto via tarefa %s", narrow(r.resumeTask).c_str()); }
                r.paused = false;
            }
        }
        for (auto it = tuned.begin(); it != tuned.end();) { if (!alive.count(*it)) it = tuned.erase(it); else ++it; }
        for (auto it = g_era.begin(); it != g_era.end();) { if (!alive.count(it->first)) it = g_era.erase(it); else ++it; }
        for (auto it = recusas.begin(); it != recusas.end();) { if (!alive.count(it->first)) it = recusas.erase(it); else ++it; }
        primeira = false;
        // o app pede para sair por este evento: antes de fechar, devolve a prioridade de quem estava freado
        if (!sair) Sleep(2000);
        else if (WaitForSingleObject(sair, 2000) == WAIT_OBJECT_0) { regra_soltar(); soltar(ntset); fila_soltar(); wifi_soltar(); tela_volta("ajustador encerrado"); if (!g_plano.empty()) plano_volta(); ses_fechar(); logf("REI_GameTuner encerrado pelo app"); return 0; }
    }
}
#endif
