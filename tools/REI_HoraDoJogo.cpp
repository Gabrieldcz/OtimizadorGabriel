// "Hora do jogo": fecha com educação o que pesa atrás do jogo (navegador, nuvem, torrent...) e reabre tudo depois.
// Usa o Gerenciador de Reinicialização do Windows, o mesmo dos instaladores: cada programa salva o estado e fecha sozinho;
// quem tem algo não salvo pode recusar e continua aberto. Nada é morto à força. Roda como usuário comum, sem administrador.
//   REI_HoraDoJogo.exe                    uso normal (atalho)
//   REI_HoraDoJogo.exe --teste PID LOG    só esse processo, sem janela, escreve o que aconteceu em LOG
#include <windows.h>
#include <tlhelp32.h>
#include <restartmanager.h>
#include <shellapi.h>
#include <algorithm>
#include <cstdio>
#include <set>
#include <string>
#include <vector>

struct Alvo { const wchar_t* exe; const wchar_t* nome; bool chromium; };
// fora de propósito: lojas e launchers (o jogo precisa deles), Discord, OBS, música, antivírus e qualquer editor de texto ou planilha
static const Alvo ALVOS[] = {
    { L"chrome.exe", L"Chrome", true }, { L"brave.exe", L"Brave", true }, { L"msedge.exe", L"Edge", true }, { L"opera.exe", L"Opera", true }, { L"vivaldi.exe", L"Vivaldi", true },
    { L"firefox.exe", L"Firefox", false }, { L"onedrive.exe", L"OneDrive", false }, { L"dropbox.exe", L"Dropbox", false }, { L"googledrivefs.exe", L"Google Drive", false },
    { L"ms-teams.exe", L"Teams", false }, { L"slack.exe", L"Slack", false }, { L"telegram.exe", L"Telegram", false }, { L"creative cloud.exe", L"Creative Cloud", false },
    { L"qbittorrent.exe", L"qBittorrent", false }, { L"utorrent.exe", L"uTorrent", false } };

struct Proc { DWORD pid; const Alvo* alvo; std::wstring caminho; FILETIME ini; bool visivel; };

static std::set<DWORD> comJanela, naTela;
static BOOL CALLBACK VerJanela(HWND h, LPARAM) { DWORD p = 0; GetWindowThreadProcessId(h, &p); comJanela.insert(p); if (IsWindowVisible(h)) naTela.insert(p); return TRUE; }

static std::vector<Proc> Achar(DWORD so) {
    std::vector<Proc> r; DWORD minha = 0; ProcessIdToSessionId(GetCurrentProcessId(), &minha);
    comJanela.clear(); naTela.clear(); EnumWindows(VerJanela, 0);
    HANDLE s = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0); PROCESSENTRY32W e{}; e.dwSize = sizeof e;
    if (s == INVALID_HANDLE_VALUE) return r;
    for (BOOL ok = Process32FirstW(s, &e); ok; ok = Process32NextW(s, &e)) {
        DWORD ses = 0; if (!ProcessIdToSessionId(e.th32ProcessID, &ses) || ses != minha || (so && e.th32ProcessID != so) || !comJanela.count(e.th32ProcessID)) continue;
        for (auto& a : ALVOS) if (!_wcsicmp(a.exe, e.szExeFile)) {
            HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, e.th32ProcessID); if (!h) break;
            Proc p{ e.th32ProcessID, &a, L"", {}, naTela.count(e.th32ProcessID) > 0 }; wchar_t c[1024]; DWORD n = 1024; FILETIME x, y, z;
            if (QueryFullProcessImageNameW(h, 0, c, &n)) p.caminho.assign(c, n);
            if (GetProcessTimes(h, &p.ini, &x, &y, &z)) r.push_back(p);
            CloseHandle(h); break;
        }
    }
    CloseHandle(s); return r;
}
static bool Vivo(const Proc& p) {
    HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | SYNCHRONIZE, FALSE, p.pid); if (!h) return false;
    FILETIME i, x, y, z; bool v = GetProcessTimes(h, &i, &x, &y, &z) && CompareFileTime(&i, &p.ini) == 0 && WaitForSingleObject(h, 0) == WAIT_TIMEOUT; CloseHandle(h); return v;
}
static double LivreGB() { MEMORYSTATUSEX m{}; m.dwLength = sizeof m; GlobalMemoryStatusEx(&m); return m.ullAvailPhys / 1073741824.0; }
static std::wstring Nomes(const std::vector<Proc>& v) {
    std::vector<std::wstring> n; for (auto& p : v) if (std::find(n.begin(), n.end(), p.alvo->nome) == n.end()) n.push_back(p.alvo->nome);
    std::wstring r; for (size_t i = 0; i < n.size(); i++) r += (i ? (i + 1 == n.size() ? L" e " : L", ") : L"") + n[i]; return r;
}
static void Virgula(wchar_t* s) { for (; *s; s++) if (*s == L'.') *s = L','; }

static void Reabrir(DWORD sessao, const std::vector<Proc>& fechados, DWORD so) {
    RmRestart(sessao, 0, nullptr); Sleep(4000);
    if (so) return;
    // o Windows reabre os registrados no tempo dele: espera a lista parar de crescer (até 15 s) para não abrir o navegador duas vezes
    size_t antes = Achar(0).size(); int iguais = 0;
    for (int i = 0; i < 11 && iguais < 3; i++) { Sleep(1000); size_t n = Achar(0).size(); iguais = n == antes && n > 0 ? iguais + 1 : 0; antes = n; }
    // quem não se registrou para reabrir sozinho volta pelo caminho do programa; navegador volta com as abas
    auto agora = Achar(0); std::set<std::wstring> feito;
    for (auto& p : fechados) {
        if (!p.visivel && (p.alvo->chromium || !_wcsicmp(p.alvo->exe, L"firefox.exe"))) continue; // navegador que so rodava escondido: a pessoa nao tinha ele aberto
        bool aberto = false; for (auto& a : agora) aberto |= a.alvo == p.alvo;
        if (aberto || p.caminho.empty() || !feito.insert(p.caminho).second) continue;
        ShellExecuteW(nullptr, L"open", p.caminho.c_str(), p.alvo->chromium ? L"--restore-last-session" : nullptr, nullptr, SW_SHOWMINNOACTIVE);
    }
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, PWSTR, int) {
    int n = 0; wchar_t** v = CommandLineToArgvW(GetCommandLineW(), &n);
    bool teste = n >= 4 && !wcscmp(v[1], L"--teste"); DWORD so = teste ? _wtoi(v[2]) : 0; FILE* log = teste ? _wfopen(v[3], L"w") : nullptr;
    HANDLE unico = CreateMutexW(nullptr, TRUE, teste ? L"REI_HoraDoJogo_teste" : L"REI_HoraDoJogo");
    if (unico && GetLastError() == ERROR_ALREADY_EXISTS) { if (!teste) MessageBoxW(nullptr, L"A Hora do jogo já está ligada. Use a janela dela para reabrir os programas.", L"Hora do jogo", MB_ICONINFORMATION | MB_SETFOREGROUND); return 0; }

    auto alvos = Achar(so); double antes = LivreGB();
    // programa aberto como administrador: um so faz o Windows recusar o pedido inteiro, entao ele fica de fora
    std::vector<Proc> adm; for (auto it = alvos.begin(); it != alvos.end();) { HANDLE h = OpenProcess(PROCESS_TERMINATE, FALSE, it->pid); if (h) { CloseHandle(h); ++it; } else { adm.push_back(*it); it = alvos.erase(it); } }
    std::wstring deAdm = adm.empty() ? L"" : L"\nAbertos como administrador (feche você): " + Nomes(adm) + L".";
    if (alvos.empty()) {
        if (log) { fprintf(log, "nada para fechar\nFIM\n"); fclose(log); } else MessageBoxW(nullptr, adm.empty() ? L"Nada pesado aberto: o PC já está livre para o jogo." : (L"Não consigo fechar os programas abertos como administrador. Feche você: " + Nomes(adm) + L".").c_str(), L"Hora do jogo", MB_ICONINFORMATION | MB_SETFOREGROUND);
        return 0;
    }
    // o navegador fecha como no desligar do Windows, sem perguntar "sair do site?": a pergunta fica aqui
    bool nav = false; for (auto& p : alvos) nav |= p.visivel && (p.alvo->chromium || !_wcsicmp(p.alvo->exe, L"firefox.exe"));
    // conversa aberta (Teams, Slack, Telegram) pode estar numa chamada: também pergunta antes
    bool conversa = false; for (auto& p : alvos) conversa |= !_wcsicmp(p.alvo->exe, L"ms-teams.exe") || !_wcsicmp(p.alvo->exe, L"slack.exe") || !_wcsicmp(p.alvo->exe, L"telegram.exe");
    if (!teste && (nav || conversa) && MessageBoxW(nullptr, (L"Vou fechar: " + Nomes(alvos) + L".\n\n" + (conversa ? L"Se estiver numa chamada, ela cai. " : L"") + L"Se estiver escrevendo algo numa página, salve antes. As abas voltam quando você terminar de jogar; texto não enviado, janela anônima e download no meio, não.\n\nFechar agora?").c_str(), L"Hora do jogo", MB_OKCANCEL | MB_ICONQUESTION | MB_SETFOREGROUND) != IDOK) return 0;
    DWORD sessao = 0; wchar_t chave[CCH_RM_SESSION_KEY + 1] = {}; DWORD r = RmStartSession(&sessao, 0, chave);
    std::vector<RM_UNIQUE_PROCESS> u; for (auto& p : alvos) u.push_back({ p.pid, p.ini });
    if (!r) r = RmRegisterResources(sessao, 0, nullptr, (UINT)u.size(), u.data(), 0, nullptr);
    if (!r) for (size_t i = 0; i < alvos.size(); i++) if (!alvos[i].visivel && (alvos[i].alvo->chromium || !_wcsicmp(alvos[i].alvo->exe, L"firefox.exe"))) RmAddFilter(sessao, nullptr, &u[i], nullptr, RmNoRestart);
    // sem isto o Windows não deixa pedir o fechamento: ele precisa primeiro montar a lista
    UINT precisa = 0, tem = 64; DWORD motivo = 0; std::vector<RM_PROCESS_INFO> info(tem);
    if (!r) r = RmGetList(sessao, &precisa, &tem, info.data(), &motivo);
    if (log && !r) for (UINT i = 0; i < tem; i++) fprintf(log, "lista pid=%lu tipo=%d reabre=%d\n", info[i].Process.dwProcessId, (int)info[i].ApplicationType, info[i].bRestartable);
    DWORD s = r ? r : RmShutdown(sessao, 0, nullptr);
    Sleep(1500);
    std::vector<Proc> fechados, ficaram; for (auto& p : alvos) (Vivo(p) ? ficaram : fechados).push_back(p);
    double depois = LivreGB();
    if (log) {
        fprintf(log, "iniciar=%lu fechar=%lu fechados=%zu ficaram=%zu livre=%.2f->%.2f\n", r, s, fechados.size(), ficaram.size(), antes, depois); fflush(log);
        Sleep(3000); Reabrir(sessao, fechados, so); RmEndSession(sessao); fprintf(log, "FIM\n"); fclose(log); return 0;
    }
    if (fechados.empty()) { RmEndSession(sessao); MessageBoxW(nullptr, (L"Estes programas não quiseram fechar (pode ter algo não salvo neles): " + Nomes(ficaram) + L"." + deAdm).c_str(), L"Hora do jogo", MB_ICONWARNING | MB_SETFOREGROUND); return 0; }
    wchar_t m[160]; swprintf(m, 160, L"\n\nMemória livre: de %.1f para %.1f GB.", antes, depois); Virgula(m + 2); if (wchar_t* f = wcsrchr(m, L',')) if (!f[1]) *f = L'.';
    std::wstring t = L"Fechei: " + Nomes(fechados) + L"." + (ficaram.empty() ? L"" : L"\nContinuam abertos (pode ter algo não salvo): " + Nomes(ficaram) + L".") + deAdm + m
        + L"\n\nBom jogo! Deixe esta janela aberta e, quando terminar, clique em OK para reabrir tudo.\nCancelar: não reabrir.";
    if (MessageBoxW(nullptr, t.c_str(), L"Hora do jogo", MB_OKCANCEL | MB_ICONINFORMATION | MB_SETFOREGROUND) == IDOK) Reabrir(sessao, fechados, 0);
    RmEndSession(sessao); return 0;
}
