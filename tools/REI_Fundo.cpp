// REI_Fundo: o que sobra do Otimizador Gabriel quando a janela fecha. Um icone perto do relogio e tres cuidados:
//   * com um jogo na frente, os programas de fundo cedem a vez (o mesmo freio do guardiao; se o guardiao ja faz isso, aqui fica desligado);
//   * o programa de voz (GABCORD, Discord, TeamSpeak) fica na frente do jogo na fila do processador, so enquanto o jogo esta aberto;
//   * memoria quase cheia: tira da memoria o que os programas parados estao segurando. Quem esta em uso, o jogo, a voz e o Windows ficam de fora.
// Parado, acorda a cada 2 s so para ver qual janela esta na frente. Config: REI_Fundo.ini (mesma pasta), escrito pelo app:
//   @app=caminho do Otimizador | @voz=a.exe,b.exe | @memoria=85 (por cento em uso que dispara a limpeza) | @medindo=PID (o app esta medindo: nada age) | @replay=1
//   e as linhas @fundo, @jogos e @pastas do guardiao.
#define REI_SEM_MAIN
#define REI_INI L"REI_Fundo.ini"
#include "REI_GameTuner.cpp"
#include <psapi.h>
#include <shlobj.h>

#ifndef VOZ_MIN
#define VOZ_MIN 2000 // intervalo das voltas, em ms
#endif
typedef std::multimap<std::wstring, DWORD> Procs;
static std::wstring g_app, g_estado; static std::set<std::wstring> g_voz; static int g_limite = 85; static DWORD g_dono = 0; static bool g_replay = false;
static HWND g_jan = nullptr; static UINT g_criada = 0; static HICON g_icone = nullptr; static HANDLE g_sair, g_mudou; static const UINT WM_ICONE = WM_APP + 1, WM_LIMPOU = WM_APP + 2;

static void ler_extra() {
    g_app.clear(); g_voz.clear(); g_limite = 85; g_dono = 0; g_replay = false; FILE* f = _wfopen((pasta_minha() + REI_INI).c_str(), L"r, ccs=UTF-8"); if (!f) return; static wchar_t b[16384];
    while (fgetws(b, 16384, f)) {
        std::wstring l = trim(b); auto v = [&](const wchar_t* k) { return l.rfind(k, 0) == 0 ? l.substr(wcslen(k)) : std::wstring(); }; std::wstring x;
        if (!(x = v(L"@app=")).empty()) g_app = x; if (!(x = v(L"@memoria=")).empty()) g_limite = _wtoi(x.c_str()); if (!(x = v(L"@medindo=")).empty()) g_dono = wcstoul(x.c_str(), nullptr, 10); if (l == L"@replay=1") g_replay = true;
        if (!(x = v(L"@voz=")).empty()) { size_t c = 0; while (c <= x.size()) { size_t d = x.find(L',', c); std::wstring y = lower(trim(x.substr(c, d == std::wstring::npos ? d : d - c))); if (!y.empty()) g_voz.insert(y); if (d == std::wstring::npos) break; c = d + 1; } }
    }
    fclose(f);
}
static bool medindo() { if (!g_dono) return false; HANDLE h = OpenProcess(SYNCHRONIZE, FALSE, g_dono); if (!h) return false; bool vivo = WaitForSingleObject(h, 0) == WAIT_TIMEOUT; CloseHandle(h); return vivo; }
static Procs foto() {
    Procs r; g_pai.clear(); HANDLE s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); if (s == INVALID_HANDLE_VALUE) return r; PROCESSENTRY32W e{}; e.dwSize = sizeof e;
    if (Process32FirstW(s, &e)) do { r.insert({ lower(e.szExeFile), e.th32ProcessID }); g_pai[e.th32ProcessID] = e.th32ParentProcessID; } while (Process32NextW(s, &e)); CloseHandle(s); return r;
}

// ---------------- voz
// Medido em 30/12/2026 com o processador cheio: quem acorda a cada 10 ms em prioridade normal atrasou mais de 20 ms em 34% das vezes e, com o jogo em prioridade
// alta, ficou 2,5 s sem vez. Um degrau acima do jogo: nenhum atraso. So sobe quem esta no normal: se a pessoa ou outro ajuste escolheu
// outra prioridade, fica a dela. A excecao e quem foi posto abaixo do normal e esta com o microfone aberto: na conversa ele sobe, e depois volta para onde estava.
struct Subiu { ULONGLONG nasc; DWORD classe, antes; }; static std::map<DWORD, Subiu> g_subiu;
static void voz_subir(const Procs& p) {
    DWORD jogo = NORMAL_PRIORITY_CLASS; if (g_frente_pid) if (HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, g_frente_pid)) { jogo = GetPriorityClass(h); CloseHandle(h); }
    DWORD quer = jogo == HIGH_PRIORITY_CLASS || jogo == ABOVE_NORMAL_PRIORITY_CLASS || jogo == REALTIME_PRIORITY_CLASS ? HIGH_PRIORITY_CLASS : ABOVE_NORMAL_PRIORITY_CLASS;
    for (auto& v : g_voz) { bool fala = em_chamada(v);
#ifdef REI_TESTE_FRENTE
        fala = GetFileAttributesW(L"chamada.txt") != INVALID_FILE_ATTRIBUTES;
#endif
        auto r = p.equal_range(v); for (auto it = r.first; it != r.second; ++it) {
        HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, it->second); if (!h) continue; ULONGLONG n = nascimento(h); DWORD c = GetPriorityClass(h); auto a = g_subiu.find(it->second); bool meu = a != g_subiu.end() && a->second.nasc == n && a->second.classe == c;
        if (c != quer && (c == NORMAL_PRIORITY_CLASS || meu || (fala && c == BELOW_NORMAL_PRIORITY_CLASS)) && SetPriorityClass(h, quer)) { if (!meu) logf("voz na frente do jogo: %s", narrow(v).c_str()); g_subiu[it->second] = Subiu{ n, quer, meu ? a->second.antes : c }; } CloseHandle(h);
    } }
}
static void voz_soltar() { for (auto& x : g_subiu) if (HANDLE h = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, x.first)) { if (nascimento(h) == x.second.nasc && GetPriorityClass(h) == x.second.classe) SetPriorityClass(h, x.second.antes); CloseHandle(h); } g_subiu.clear(); }

// ---------------- memoria
// Partes do Windows, seguranca, anti-cheat, maquina virtual e gravacao: nunca
static bool intocavel(const std::wstring& e) {
    static const std::set<std::wstring> S = { L"[system process]", L"system", L"registry", L"memory compression", L"secure system", L"smss.exe", L"csrss.exe", L"wininit.exe", L"winlogon.exe", L"services.exe", L"lsass.exe", L"lsaiso.exe", L"svchost.exe", L"dwm.exe", L"audiodg.exe", L"fontdrvhost.exe", L"explorer.exe", L"wudfhost.exe", L"sihost.exe", L"ctfmon.exe", L"taskmgr.exe",
        L"textinputhost.exe", L"startmenuexperiencehost.exe", L"shellexperiencehost.exe", L"msmpeng.exe", L"mpdefendercoreservice.exe", L"nissrv.exe", L"securityhealthservice.exe", L"vgc.exe", L"vgtray.exe", L"beservice.exe", L"faceit.exe", L"faceitservice.exe", L"faceitclient.exe", L"vmmem", L"vmmemwsl", L"vmwp.exe", L"vmcompute.exe", L"vmware-vmx.exe", L"virtualboxvm.exe", L"obs64.exe", L"obs32.exe", L"otimizadorgabriel.exe" };
    if (S.count(e)) return true; for (const wchar_t* p : { L"rei_", L"easyanticheat", L"riotclient", L"valorant", L"leagueclient" }) if (e.rfind(p, 0) == 0) return true; return false;
}
static ULONGLONG livre(DWORD* carga = nullptr, ULONGLONG* total = nullptr) { MEMORYSTATUSEX m{}; m.dwLength = sizeof m; GlobalMemoryStatusEx(&m); if (carga) *carga = m.dwMemoryLoad; if (total) *total = m.ullTotalPhys; return m.ullAvailPhys; }
struct Pedido { std::vector<std::pair<std::wstring, DWORD>> alvos; bool manual, grava; }; static volatile LONG g_limpando = 0; static ULONGLONG g_prox_limpa = 0; static int g_vezes = 0; static ULONGLONG g_soma = 0; static WORD g_dia = 0;
static void anotar(ULONGLONG mb) { SYSTEMTIME t; GetLocalTime(&t); WORD d = t.wMonth * 100 + t.wDay; if (d != g_dia) { g_dia = d; g_vezes = 0; g_soma = 0; } g_vezes++; g_soma += mb; if (FILE* f = _wfopen(g_estado.c_str(), L"wb")) { fprintf(f, "%04d-%02d-%02d|%d|%llu", t.wYear, t.wMonth, t.wDay, g_vezes, g_soma); fclose(f); } }
static DWORD WINAPI limpar(void* x) {
    Pedido* p = (Pedido*)x; ULONGLONG antes = livre(), fim = 0; int n = 0; std::vector<std::pair<SIZE_T, DWORD>> v;
    for (auto& a : p->alvos) if (HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, a.second)) { PROCESS_MEMORY_COUNTERS c{}; c.cb = sizeof c; if (GetProcessMemoryInfo(h, &c, sizeof c) && c.WorkingSetSize > (30u << 20)) v.push_back({ c.WorkingSetSize, a.second }); CloseHandle(h); }
    std::sort(v.rbegin(), v.rend()); if (v.size() > 80) v.resize(80);
    for (auto& a : v) { if (HANDLE h = OpenProcess(PROCESS_SET_QUOTA | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, a.second)) { n += EmptyWorkingSet(h) != 0; CloseHandle(h); } Sleep(15); } // um de cada vez, com folga: nao pesa num jogo aberto
    // o que saiu so vira memoria livre depois de gravado no arquivo de paginacao. Medido em 30/12/2026: sem pedir, 600 MB ficaram 10 s parados; pedindo, livres em 0,25 s.
    // No meio do jogo isso disputaria o disco com ele: ai quem grava e o Windows, aos poucos, quando precisar
    if (p->grava) { typedef LONG (NTAPI* Set)(int, void*, ULONG); int k = 3; if (auto f = (Set)(void*)GetProcAddress(GetModuleHandleW(L"ntdll.dll"), "NtSetSystemInformation")) f(80, &k, sizeof k); }
    Sleep(p->grava ? 300 : 3000); fim = livre(); LONGLONG mb = ((LONGLONG)fim - (LONGLONG)antes) >> 20; if (mb < 0) mb = 0; bool manual = p->manual; delete p; PostMessageW(g_jan, WM_LIMPOU, manual ? 1 : 0, (LPARAM)mb); logf("memoria%s: %d programa(s), %lld MB liberados", manual ? " (pedido)" : "", n, mb); InterlockedExchange(&g_limpando, 0); return 0;
}
static void pedir_limpeza(const Procs& p, bool manual, bool grava = true) {
    if (InterlockedExchange(&g_limpando, 1)) return; HWND w = GetForegroundWindow(); DWORD pf = 0; if (w) GetWindowThreadProcessId(w, &pf); std::wstring frente = pf ? exe_do(pf) : L""; Pedido* q = new Pedido{ {}, manual, grava };
    for (auto& x : p) { if (intocavel(x.first) || x.first == frente || x.second == g_frente_pid || (!g_frente_exe.empty() && x.first == g_frente_exe) || g_voz.count(x.first) || (g_mic_acorda && em_chamada(x.first))) continue;
#ifdef REI_TESTE_RAM
        if (x.first.rfind(REI_TESTE_RAM, 0) != 0) continue; // so no teste
#endif
        q->alvos.push_back(x); }
    HANDLE t = CreateThread(nullptr, 0, limpar, q, 0, nullptr); if (!t) { delete q; InterlockedExchange(&g_limpando, 0); return; } SetThreadPriority(t, THREAD_PRIORITY_LOWEST); CloseHandle(t);
}

// ---------------- icone
static void icone(DWORD que, const wchar_t* titulo = nullptr, const std::wstring& texto = L"") {
    NOTIFYICONDATAW n{}; n.cbSize = sizeof n; n.hWnd = g_jan; n.uID = 1; n.uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP | NIF_SHOWTIP; n.uCallbackMessage = WM_ICONE; n.hIcon = g_icone; wcscpy(n.szTip, L"Otimizador Gabriel, em segundo plano");
    if (titulo) { n.uFlags |= NIF_INFO; n.dwInfoFlags = NIIF_USER | NIIF_LARGE_ICON | NIIF_NOSOUND | NIIF_RESPECT_QUIET_TIME; wcsncpy(n.szInfoTitle, titulo, 63); wcsncpy(n.szInfo, texto.c_str(), 255); n.hBalloonIcon = g_icone; }
    BOOL ok = Shell_NotifyIconW(que, &n); if (que == NIM_ADD && ok) { n.uVersion = NOTIFYICON_VERSION_4; Shell_NotifyIconW(NIM_SETVERSION, &n); }
}
static void abrir_app() { if (g_app.empty()) return; std::wstring c = L"\"" + g_app + L"\""; STARTUPINFOW si{}; si.cb = sizeof si; PROCESS_INFORMATION pi{}; if (CreateProcessW(g_app.c_str(), &c[0], nullptr, nullptr, FALSE, NORMAL_PRIORITY_CLASS, nullptr, nullptr, &si, &pi)) { AllowSetForegroundWindow(pi.dwProcessId); CloseHandle(pi.hThread); CloseHandle(pi.hProcess); } }
static std::wstring tamanho(ULONGLONG mb) { wchar_t b[40]; if (mb < 1000) swprintf(b, 40, L"%llu MB", mb); else { swprintf(b, 40, L"%.1f GB", mb / 1024.0); for (wchar_t* c = b; *c; c++) if (*c == L'.') *c = L','; } return b; }
static void menu() {
    HMENU m = CreatePopupMenu(); DWORD carga = 0; livre(&carga); wchar_t t[80]; swprintf(t, 80, L"Mem\x00F3ria em uso: %lu%%", carga); AppendMenuW(m, MF_STRING, 1, L"Abrir o Otimizador"); SetMenuDefaultItem(m, 1, FALSE); AppendMenuW(m, MF_SEPARATOR, 0, nullptr); AppendMenuW(m, MF_STRING | MF_GRAYED, 9, t); AppendMenuW(m, MF_STRING, 2, L"Liberar mem\x00F3ria agora");
    if (g_replay) AppendMenuW(m, MF_STRING, 3, L"Salvar o replay"); AppendMenuW(m, MF_SEPARATOR, 0, nullptr); AppendMenuW(m, MF_STRING, 4, L"Sair"); POINT p; GetCursorPos(&p); SetForegroundWindow(g_jan); int e = TrackPopupMenu(m, TPM_RETURNCMD | TPM_RIGHTBUTTON | TPM_BOTTOMALIGN, p.x, p.y, 0, g_jan, nullptr); PostMessageW(g_jan, WM_NULL, 0, 0); DestroyMenu(m);
    if (e == 1) abrir_app(); else if (e == 2) pedir_limpeza(foto(), true); else if (e == 3) { if (HANDLE s = OpenEventW(EVENT_MODIFY_STATE, FALSE, L"Local\\REI_Clipes_Salvar" SUF)) { SetEvent(s); CloseHandle(s); } } else if (e == 4) SetEvent(g_sair);
}
static LRESULT CALLBACK janela(HWND h, UINT m, WPARAM w, LPARAM l) {
    if (m == WM_ICONE) { UINT e = LOWORD(l); if (e == NIN_SELECT || e == NIN_KEYSELECT || e == NIN_BALLOONUSERCLICK) abrir_app(); else if (e == WM_CONTEXTMENU) menu(); return 0; }
    if (m == g_criada && g_criada) { icone(NIM_ADD); return 0; } // o Explorer reiniciou
    if (m == WM_LIMPOU) { ULONGLONG total; livre(nullptr, &total); anotar((ULONGLONG)l); if (w) icone(NIM_MODIFY, L"Mem\x00F3ria", l > 20 ? tamanho((ULONGLONG)l) + L" liberados." : L"N\x00E3o havia o que liberar agora."); else if ((ULONGLONG)l < (total >> 20) / 30) g_prox_limpa = GetTickCount64() + 900000; return 0; } // rendeu pouco: so tenta de novo em 15 min
    return DefWindowProcW(h, m, w, l);
}

int WINAPI WinMain(HINSTANCE inst, HINSTANCE, LPSTR, int) {
    HANDLE um = CreateMutexW(nullptr, TRUE, L"Local\\REI_Fundo_Unico" SUF); if (!um || GetLastError() == ERROR_ALREADY_EXISTS) return 0;
    wchar_t* la = nullptr; std::wstring d; if (SUCCEEDED(SHGetKnownFolderPath(FOLDERID_LocalAppData, 0, nullptr, &la))) d = std::wstring(la) + L"\\OtimizadorGabriel"; CoTaskMemFree(la); CreateDirectoryW(d.c_str(), nullptr); g_log = d + L"\\fundo" SUF L".log"; g_estado = d + L"\\fundo" SUF L".estado";
    g_sair = CreateEventW(nullptr, TRUE, FALSE, L"Local\\REI_Fundo_Sair" SUF); g_mudou = CreateEventW(nullptr, TRUE, FALSE, L"Local\\REI_Fundo_Mudou" SUF); ResetEvent(g_sair); ResetEvent(g_mudou);
    SetPriorityClass(GetCurrentProcess(), HIGH_PRIORITY_CLASS); privilegio(); if (HANDLE k; OpenProcessToken(GetCurrentProcess(), TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, &k)) { TOKEN_PRIVILEGES v{}; v.PrivilegeCount = 1; v.Privileges[0].Attributes = SE_PRIVILEGE_ENABLED; if (LookupPrivilegeValueW(nullptr, L"SeProfileSingleProcessPrivilege", &v.Privileges[0].Luid)) AdjustTokenPrivileges(k, FALSE, &v, sizeof v, nullptr, nullptr); CloseHandle(k); } load_config(); ler_extra(); // alta: precisa agir mesmo com o jogo usando o processador todo
    HMODULE nt = GetModuleHandleW(L"ntdll.dll"); g_ntset = (NtSIP)(void*)GetProcAddress(nt, "NtSetInformationProcess"); g_ntget = (NtQIP)(void*)GetProcAddress(nt, "NtQueryInformationProcess");
    if (HMODULE g = LoadLibraryExW(L"gdi32.dll", nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32)) { g_kpor = (KmtPor)(void*)GetProcAddress(g, "D3DKMTSetProcessSchedulingPriorityClass"); g_kler = (KmtLer)(void*)GetProcAddress(g, "D3DKMTGetProcessSchedulingPriorityClass"); }
    if (auto dpi = (BOOL(WINAPI*)(HANDLE))(void*)GetProcAddress(GetModuleHandleW(L"user32.dll"), "SetProcessDpiAwarenessContext")) dpi((HANDLE)-4); // menu nitido em tela com escala
    WNDCLASSW c{}; c.lpfnWndProc = janela; c.hInstance = inst; c.lpszClassName = L"REI_FUNDO" SUF; RegisterClassW(&c); g_jan = CreateWindowExW(0, c.lpszClassName, L"Otimizador Gabriel", 0, 0, 0, 0, 0, nullptr, nullptr, inst, nullptr); g_criada = RegisterWindowMessageW(L"TaskbarCreated"); ChangeWindowMessageFilterEx(g_jan, g_criada, MSGFLT_ALLOW, nullptr);
    HICON pequeno = nullptr; if (!g_app.empty()) ExtractIconExW(g_app.c_str(), 0, nullptr, &pequeno, 1); g_icone = pequeno ? pequeno : LoadIconW(nullptr, (LPCWSTR)IDI_APPLICATION); icone(NIM_ADD); logf("em segundo plano: voz %zu, memoria %d%%, freio %s", g_voz.size(), g_limite, g_freio.on ? "aqui" : "no guardiao");
    std::wstring visto = d + L"\\fundo" SUF L".visto"; if (GetFileAttributesW(visto.c_str()) == INVALID_FILE_ATTRIBUTES) { if (FILE* f = _wfopen(visto.c_str(), L"wb")) fclose(f); icone(NIM_MODIFY, L"Continuo aqui em segundo plano", L"D\x00E1 a vez ao jogo e \x00E0 voz, e libera mem\x00F3ria quando ela enche. Clique para abrir o app. Para desligar, v\x00E1 em Ajustes."); }
    if (g_freio.on) recuperar(foto()); SetProcessWorkingSetSize(GetCurrentProcess(), (SIZE_T)-1, (SIZE_T)-1);
    HANDLE h[2] = { g_sair, g_mudou }; ULONGLONG prox = 0, fora = 0; bool enxuto = false; auto soltaTudo = [&] { voz_soltar(); if (!g_freados.empty()) soltar(g_ntset); if (!g_fila.empty()) fila_soltar(); };
    for (;;) {
        ULONGLONG t = GetTickCount64(); DWORD r = MsgWaitForMultipleObjects(2, h, FALSE, prox > t ? (DWORD)(prox - t) : 0, QS_ALLINPUT); if (r == WAIT_OBJECT_0) break;
        MSG m; while (PeekMessageW(&m, nullptr, 0, 0, PM_REMOVE)) { TranslateMessage(&m); DispatchMessageW(&m); }
        if (r == WAIT_OBJECT_0 + 1) { ResetEvent(g_mudou); soltaTudo(); g_freio = Freio(); g_pastas.clear(); g_rules.clear(); load_config(); ler_extra(); prox = 0; }
        if ((t = GetTickCount64()) < prox) continue; prox = t + VOZ_MIN; if (medindo()) { if (g_mic_acorda) mic(false); soltaTudo(); continue; }
        bool jogo = jogo_na_frente(); static ULONGLONG g_desde = 0; Procs p; DWORD carga = 0; livre(&carga); if (jogo && !g_desde) g_desde = t; else if (!jogo && fora && t - fora > 60000) g_desde = 0; bool abrindo = jogo && t - g_desde < 20000, cheia = (int)carga >= g_limite - (abrindo ? 15 : 0) && t >= g_prox_limpa; // o jogo esta abrindo: da espaco antes de ele pedir
        if (jogo || cheia) p = foto();
        if (jogo) { fora = 0; mic(true); if (g_freio.on) { frear(p, g_ntset, g_ntget); fila_ceder(p); fila_respirar(); } voz_subir(p); }
        else { if (!fora) fora = t; if (g_mic_acorda) mic(false); if (!g_subiu.empty() || !g_freados.empty() || !g_fila.empty()) { if (t - fora >= 8000) soltaTudo(); } } // Alt+Tab rapido nao solta e prende tudo de novo
        if (cheia) { g_prox_limpa = t + 180000; pedir_limpeza(p, false, !jogo || abrindo); }
        if (!jogo && !enxuto && g_freados.empty()) { enxuto = true; SetProcessWorkingSetSize(GetCurrentProcess(), (SIZE_T)-1, (SIZE_T)-1); } else if (jogo) enxuto = false;
    }
    soltaTudo(); icone(NIM_DELETE); logf("encerrado"); return 0;
}
