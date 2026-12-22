// REI_GtaAudio — tira a travada do GTA V Legacy (modo historia) acima de uns 140 FPS.
// O motor de som do jogo obriga o jogo a esperar por ele a cada quadro; em FPS alto essa espera estoura e a tela para por um instante.
// O FiveM ja traz a mesma correcao como opcao oficial (game_useSynchronousAudio, em GameAudioState.cpp): duas variaveis do jogo mudam de
// valor (som assincrono 1 -> 0 e espera 1000 -> 0 ms). Aqui e igual, na memoria, sem tocar em nenhum arquivo: fechou o jogo, acabou.
// SO AGE SEM O BATTLEYE: confere o servico e o driver do anti-cheat no Windows; com qualquer um de pe (GTA Online) nao abre a memoria do jogo.
// O -nobattleye do commandline.txt NAO prova nada: visto em 18/12/2026, com ele no arquivo o launcher abriu o jogo com o anti-cheat mesmo assim.
// Com o BattlEye ligado a saida e outra, por fora do jogo: limite de 170 FPS do driver da NVIDIA, so no GTA5.exe e so enquanto ele esta aberto.
//   Medido em 18/12/2026 (RTX 5070, benchmark do jogo): sem nada 155 FPS e telas paradas de 235 ms; com 170 de limite, 150 FPS e pior quadro de 15 a 20 ms.
//   Se a pessoa ja tem um limite (no GTA ou geral), fica o dela.
// Se a Rockstar mudar o codigo, os padroes deixam de aparecer uma unica vez e nada e escrito.
// Uso: REI_GtaAudio.exe [--ver] [--semlimite] [--desfaz] [--espera 180] [--json]
//   --semlimite tira tambem o teto de 188 FPS do motor de som.   Saida: 0 feito, 1 nada a fazer ou recusado, 2 erro.
#include <windows.h>
#include <tlhelp32.h>
#include <psapi.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>

static FILE* g_log;
static void diz(const char* f, ...) {
    SYSTEMTIME t; GetLocalTime(&t); char b[600]; va_list a; va_start(a, f); vsnprintf(b, sizeof b, f, a); va_end(a);
    printf("%s\n", b); fflush(stdout);
    if (g_log) { fprintf(g_log, "%04d-%02d-%02d %02d:%02d:%02d %s\n", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond, b); fflush(g_log); }
}
static DWORD acha(const wchar_t* nome) {
    HANDLE s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); if (s == INVALID_HANDLE_VALUE) return 0;
    PROCESSENTRY32W p{}; p.dwSize = sizeof p; DWORD r = 0;
    if (Process32FirstW(s, &p)) do { if (!_wcsicmp(p.szExeFile, nome)) { r = p.th32ProcessID; break; } } while (Process32NextW(s, &p));
    CloseHandle(s); return r;
}
static bool de_pe(SC_HANDLE m, const wchar_t* n) { // servico ou driver que nao da para consultar conta como ligado
    SC_HANDLE s = OpenServiceW(m, n, SERVICE_QUERY_STATUS); if (!s) return GetLastError() != ERROR_SERVICE_DOES_NOT_EXIST;
    SERVICE_STATUS st{}; bool r = !QueryServiceStatus(s, &st) || st.dwCurrentState != SERVICE_STOPPED; CloseServiceHandle(s); return r;
}
static bool protegido() { // o BattlEye em si; o GTA5_BE.exe e so o iniciador
    if (acha(L"BEService.exe") || acha(L"BEService_x64.exe") || acha(L"BEService_paradise.exe")) return true;
    SC_HANDLE m = OpenSCManagerW(nullptr, nullptr, SC_MANAGER_CONNECT); if (!m) return true;
    bool r = de_pe(m, L"BEService") || de_pe(m, L"BEDaisy"); CloseServiceHandle(m); return r;
}
static bool anticheat() { return acha(L"GTA5_BE.exe") || protegido(); }
// roda o REI_NvDrs.exe desta mesma pasta e devolve o que ele escreveu
static std::wstring pasta() { wchar_t p[MAX_PATH]; GetModuleFileNameW(nullptr, p, MAX_PATH); std::wstring s = p; return s.substr(0, s.find_last_of(L'\\') + 1); }
static std::string nvidia(const wchar_t* args) {
    std::wstring exe = pasta() + L"REI_NvDrs.exe", cmd = L"\"" + exe + L"\" app GTA5.exe " + args; if (GetFileAttributesW(exe.c_str()) == INVALID_FILE_ATTRIBUTES) return "";
    SECURITY_ATTRIBUTES sa{ sizeof sa, nullptr, TRUE }; HANDLE r, w; if (!CreatePipe(&r, &w, &sa, 0)) return ""; SetHandleInformation(r, HANDLE_FLAG_INHERIT, 0);
    STARTUPINFOW si{}; si.cb = sizeof si; si.dwFlags = STARTF_USESTDHANDLES; si.hStdOutput = si.hStdError = w; PROCESS_INFORMATION pi{}; std::string s;
    if (CreateProcessW(exe.c_str(), &cmd[0], nullptr, nullptr, TRUE, CREATE_NO_WINDOW, nullptr, nullptr, &si, &pi)) {
        CloseHandle(w); w = nullptr; char b[512]; DWORD n, tem = 0; ULONGLONG fim = GetTickCount64() + 20000; bool preso = false;
        // driver se instalando pode prender a ferramenta: sem um tempo maximo, o ajuste do GTA ficava esperando para sempre
        for (;;) {
            if (!PeekNamedPipe(r, nullptr, 0, nullptr, &tem, nullptr)) break; // ela fechou o lado dela
            if (tem) { if (!ReadFile(r, b, sizeof b, &n, nullptr) || !n) break; s.append(b, n); continue; }
            if (GetTickCount64() > fim) { preso = true; break; }
            Sleep(20);
        }
        if (preso || WaitForSingleObject(pi.hProcess, 10000) == WAIT_TIMEOUT) { TerminateProcess(pi.hProcess, 1); s.clear(); diz("a ferramenta da NVIDIA nao respondeu em 20 s"); }
        CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
    }
    if (w) CloseHandle(w); CloseHandle(r); return s;
}
static std::wstring marca() { return pasta() + L"gta_limite.txt"; }
static bool marcado() { return GetFileAttributesW(marca().c_str()) != INVALID_FILE_ATTRIBUTES; }
static void limite_tira(const char* porque) { // so tira o que esta ferramenta pos, e devolve o que havia (nada, ou "sem limite" escrito)
    if (!marcado()) return; std::string a = nvidia(L"get 0x10835002"); if (a.find("0x10835002=") == std::string::npos) { diz("o driver nao respondeu: a marca do limite fica, e o app confere de novo no proximo logon"); return; } FILE* f = _wfopen(marca().c_str(), L"r"); int c = f ? fgetc(f) : 0; if (f) fclose(f);
    if (a.find("=0xAA ") != std::string::npos) {
        nvidia(c == '0' ? L"ensure 0x10835002=0x0" : L"reset 0x10835002"); a = nvidia(L"get 0x10835002");
        // sem a marca, o app acharia que o limite e da pessoa e ele ficaria preso: ela so sai depois de o driver confirmar
        if (a.find("0x10835002=") == std::string::npos || a.find("=0xAA ") != std::string::npos) { diz("o driver nao confirmou a saida do limite: a marca fica, e o app confere de novo no proximo logon"); return; }
    }
    DeleteFileW(marca().c_str()); diz("limite de 170 FPS fora (%s)", porque);
}
// O driver le o perfil quando o jogo nasce: posto 4 s depois nao valeu (medido). Por isso o ajustador chama esta ferramenta ja no GTA5_BE.exe, o iniciador do BattlEye.
// devolve true quando o jogo que abriu e o modo historia (BattlEye desligado): ai quem chamou segue para o conserto do som
static bool limite_poe() {
    bool sem = false; // nao da para por o limite: mesmo assim espera para saber se e o modo historia, que so precisa do conserto do som
    DWORD ja = acha(L"GTA5.exe");
    std::string a = nvidia(L"get 0x10835002"); bool meu = marcado() && a.find("=0xAA ") != std::string::npos;
    bool zero = a.find("=0x0 ") != std::string::npos;
    if (!meu && !zero && a.find("PADRAO_DO_DRIVER") == std::string::npos) { diz(a.empty() || a.find("ERRO") != std::string::npos ? "sem driver da NVIDIA: nada a fazer com o BattlEye ligado" : "ja existe um limite de FPS para o GTA: fica o da pessoa"); sem = true; }
    if (!meu && !sem) { FILE* f = _wfopen(marca().c_str(), L"w"); if (!f) return false; fputs(zero ? "0" : "padrao", f); fclose(f); nvidia(L"ensure 0x10835002=0xAA"); a = nvidia(L"get 0x10835002"); if (a.find("0x10835002=") == std::string::npos) { diz("o driver nao respondeu depois de por o limite: a marca fica para conferir"); } else if (a.find("=0xAA ") == std::string::npos) { diz("o driver nao aceitou o limite"); DeleteFileW(marca().c_str()); sem = true; } }
    if (!sem) diz("BattlEye ligado: limite de 170 FPS no driver enquanto o GTA V estiver aberto%s", ja && !meu ? " (o jogo ja estava aberto: pode so valer na proxima)" : "");
    for (bool abriu = false;;) { // fechou e abriu de novo em seguida: o limite continua la, sem correr contra o jogo novo
        DWORD pid = 0; for (int sem = 0; sem < 15 && !(pid = acha(L"GTA5.exe")); Sleep(1000)) sem = acha(L"GTA5_BE.exe") ? 0 : sem + 1;
        if (!pid) { limite_tira(abriu ? "jogo fechado" : "o jogo nao chegou a abrir"); return false; }
        int livre = 0; for (int t = 0; t < 20 && livre < 3 && !protegido(); t++) { livre = acha(L"GTA5_BE.exe") ? 0 : livre + 1; Sleep(1000); } // no modo historia o iniciador pode demorar a sair
        if (livre == 3 && acha(L"GTA5.exe")) { limite_tira("modo historia"); return true; }
        HANDLE g = OpenProcess(SYNCHRONIZE, FALSE, pid); diz("GTA5.exe apareceu"); abriu = true; // so para saber quando o jogo fecha
        if (g) { WaitForSingleObject(g, INFINITE); CloseHandle(g); } else while (acha(L"GTA5.exe") == pid) Sleep(5000);
    }
}
// clientes de multijogador que rodam por cima do GTA5.exe e tem protecao propria: nem o limite nem a memoria
static bool outro_cliente() { for (auto n : { L"ragemp_v.exe", L"ragemp_game_ui.exe", L"altv.exe", L"altv-client.exe", L"altv-launcher.exe" }) if (acha(n)) return true; return false; }
struct Pad { std::vector<int> b; };
static Pad pad(const char* s) { Pad p; while (*s) { while (*s == ' ') s++; if (!*s) break; if (*s == '?') { p.b.push_back(-1); s++; } else { p.b.push_back((int)strtol(s, (char**)&s, 16)); } } return p; }
static int conta(const std::vector<BYTE>& m, const Pad& p, size_t& onde) {
    int n = 0; size_t k = p.b.size(); if (m.size() < k) return 0; size_t ini = 0; while (p.b[ini] < 0) ini++;
    const BYTE* d = m.data(); size_t fim = m.size() - k;
    for (size_t i = 0; i <= fim; i++) {
        const BYTE* q = (const BYTE*)memchr(d + i + ini, p.b[ini], fim - i + 1); if (!q) break;
        i = (q - d) - ini; size_t j = 0; for (; j < k; j++) if (p.b[j] >= 0 && d[i + j] != p.b[j]) break;
        if (j == k) { if (!n) onde = i; n++; }
    }
    return n;
}
struct Alvo { ULONG_PTR assinc = 0, espera = 0, limite = 0; };
static bool procura(HANDLE h, ULONG_PTR base, size_t tam, Alvo& a, bool fala) {
    // o codigo vem cifrado e e aberto pelo proprio jogo ao iniciar: le so as paginas que existem
    std::vector<BYTE> m(tam); for (size_t i = 0; i < tam; i += 65536) { SIZE_T n = 0; ReadProcessMemory(h, (void*)(base + i), m.data() + i, tam - i < 65536 ? tam - i : 65536, &n); }
    struct { const char* p; int off, fim; ULONG_PTR* v; const char* n; } l[] = {
        { "E8 ? ? ? ? 40 38 35 ? ? ? ? 75 05", 8, 4, &a.assinc, "som assincrono" },
        { "8B 15 ? ? ? ? 41 03 D6 3B", 2, 4, &a.espera, "espera do som" },
        { "80 3D ? ? ? ? 00 0F 84 ? 00 00 00 80 BB", 2, 5, &a.limite, "teto do som" } };
    bool ok = true;
    for (auto& x : l) {
        size_t o = 0; int n = conta(m, pad(x.p), o);
        if (n != 1) { if (fala) diz("%s: o padrao apareceu %d vez(es)", x.n, n); if (x.v != &a.limite) ok = false; *x.v = 0; continue; }
        int rel; memcpy(&rel, &m[o + x.off], 4); size_t alvo = o + x.off + x.fim + (long long)rel;
        if (alvo + 4 > tam) { ok = false; *x.v = 0; continue; }
        *x.v = base + alvo;
    }
    return ok;
}
template<class T> static bool le(HANDLE h, ULONG_PTR e, T& v) { SIZE_T n = 0; return e && ReadProcessMemory(h, (void*)e, &v, sizeof v, &n) && n == sizeof v; }
template<class T> static bool poe(HANDLE h, ULONG_PTR e, T v) { SIZE_T n = 0; return e && WriteProcessMemory(h, (void*)e, &v, sizeof v, &n) && n == sizeof v; }

int main(int argc, char** argv) {
    bool ver = false, semlim = false, desfaz = false; int espera = 180;
    for (int i = 1; i < argc; i++) { if (!strcmp(argv[i], "--ver")) ver = true; else if (!strcmp(argv[i], "--semlimite")) semlim = true; else if (!strcmp(argv[i], "--desfaz")) desfaz = true; else if (!strcmp(argv[i], "--espera") && i + 1 < argc) espera = atoi(argv[++i]); }
    CreateDirectoryW(L"C:\\PC_Opt_Run", nullptr); CreateDirectoryW(L"C:\\PC_Opt_Run\\LOGS", nullptr); g_log = _wfopen(L"C:\\PC_Opt_Run\\LOGS\\REI_GtaAudio.log", L"a");
    HANDLE so = ver ? nullptr : CreateMutexW(nullptr, TRUE, L"Local\\REI_GtaAudio"); if (ver) {} else if (!so || GetLastError() == ERROR_ALREADY_EXISTS) return 1;
denovo:
    ULONGLONG fim = GetTickCount64() + (ULONGLONG)espera * 1000; DWORD pid = 0;
    if (!ver && acha(L"GTA5_BE.exe") && !limite_poe()) return 0;
    while (!(pid = acha(L"GTA5.exe"))) { if (GetTickCount64() > fim) { diz("GTA V Legacy nao esta aberto"); return 1; } Sleep(1000); }
    // o anti-cheat sobe antes do jogo; mesmo assim espera 15 s de jogo aberto e confere de novo antes de pedir acesso
    HANDLE q = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, FALSE, pid); if (!q) { diz("sem acesso ao jogo (%lu)", GetLastError()); return 2; }
    FILETIME ni, x1, x2, x3, ag; for (;;) {
        if (anticheat()) { CloseHandle(q); if (ver) { diz("BattlEye ligado: nao mexo no jogo"); return 1; } if (limite_poe()) goto denovo; return 0; }
        if (outro_cliente()) { diz("RAGE MP ou alt:V aberto: nao mexo no jogo"); CloseHandle(q); return 1; }
        if (!ver) limite_tira("modo historia");
        GetSystemTimeAsFileTime(&ag); if (!GetProcessTimes(q, &ni, &x1, &x2, &x3)) return 2;
        ULONGLONG vida = (((ULONGLONG)ag.dwHighDateTime << 32) | ag.dwLowDateTime) - (((ULONGLONG)ni.dwHighDateTime << 32) | ni.dwLowDateTime);
        if (vida >= 150000000ULL) break; if (WaitForSingleObject(q, 1000) == WAIT_OBJECT_0) return 1;
    }
    CloseHandle(q);
    if (anticheat() || outro_cliente()) { diz("anti-cheat ligado: nao mexo no jogo"); return 1; } // a ultima conferencia e colada no pedido de acesso
    HANDLE h = OpenProcess(PROCESS_QUERY_INFORMATION | PROCESS_VM_READ | (ver ? 0 : PROCESS_VM_WRITE | PROCESS_VM_OPERATION) | SYNCHRONIZE, FALSE, pid);
    if (!h) { diz("sem acesso ao jogo (%lu)", GetLastError()); return 2; }
    Alvo a; HMODULE mod = nullptr; DWORD ncb = 0; MODULEINFO mi{}; bool achei = false;
    for (;;) { // ate o jogo abrir o proprio codigo
        if (anticheat()) { CloseHandle(h); diz("BattlEye ligou: parei"); if (!ver && limite_poe()) goto denovo; return 1; }
        if (EnumProcessModules(h, &mod, sizeof mod, &ncb) && GetModuleInformation(h, mod, &mi, sizeof mi) && procura(h, (ULONG_PTR)mi.lpBaseOfDll, mi.SizeOfImage, a, GetTickCount64() > fim)) { achei = true; break; }
        if (GetTickCount64() > fim || WaitForSingleObject(h, 3000) == WAIT_OBJECT_0) break;
    }
    if (!achei) { diz("nao achei as variaveis nesta versao do jogo: nada foi mudado"); return 2; }
    BYTE as = 9, lim = 9; int es = -1; ULONGLONG calmo = 0; bool mudou = false;
    for (;;) {
        if (!le(h, a.assinc, as) || !le(h, a.espera, es)) { diz("o jogo fechou"); return mudou ? 0 : 1; }
        bool l = le(h, a.limite, lim);
        if (ver) { diz("som assincrono=%d espera=%d ms teto do som=%d", as, es, l ? lim : -1); return 0; }
        if (anticheat()) { CloseHandle(h); diz("BattlEye ligou: parei"); return 1; }
        // valores que ja vi no jogo (1/1000) ou que eu mesmo ponho (0/0); qualquer outra coisa quer dizer variavel errada
        if (as > 1 || (es != 0 && es != 1000) || (l && lim > 1)) { diz("valores inesperados (%d, %d, %d): nao mexo", as, es, l ? lim : -1); return 2; }
        BYTE qa = desfaz ? 1 : 0; int qe = desfaz ? 1000 : 0; BYTE ql = (semlim && !desfaz) ? 0 : 1;
        if (as != qa || es != qe || (l && (semlim || desfaz) && lim != ql)) {
            bool ok = poe(h, a.assinc, qa) && poe(h, a.espera, qe); if (l && (semlim || desfaz)) ok = poe(h, a.limite, ql) && ok;
            diz("%s: som assincrono %d->%d, espera %d->%d ms%s%s", desfaz ? "desfeito" : "travada do som corrigida", as, qa, es, qe, l && semlim && !desfaz ? ", teto de 188 FPS fora" : "", ok ? "" : " (FALHOU)");
            if (!ok) return 2;
            mudou = true; calmo = GetTickCount64();
        }
        if (!calmo) calmo = GetTickCount64();
        if (GetTickCount64() - calmo > (desfaz ? 1000 : 120000)) return 0; // dois minutos sem o jogo devolver os valores: pronto
        if (WaitForSingleObject(h, 2000) == WAIT_OBJECT_0) return mudou ? 0 : 1;
    }
}
