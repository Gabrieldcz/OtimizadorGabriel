// REI_Clipes: guarda na memoria os ultimos segundos do jogo e salva em MP4 quando a pessoa aperta a tecla.
//
// Sao dois processos do mesmo programa:
//   REI_Clipes.exe            o vigia: olha a janela da frente a cada 4 s e nao faz mais nada (uns 2 MB, processador em zero)
//   REI_Clipes.exe --gravar   o gravador: so existe enquanto ha um jogo na frente. Quando o jogo fecha, ele sai e devolve tudo
//   REI_Clipes.exe --testar   diz se este PC consegue gravar (codigo 0 = sim, 2 = sem codificador de video, 3 = Windows antigo)
//
// Como grava: a imagem pronta do monitor (duplicacao de tela, a mesma API do OBS) ou so a janela do jogo quando ele nao cobre a tela
// (Windows Graphics Capture) -> a placa reduz e converte -> o codificador de video da propria placa comprime -> fica na memoria.
// Nao injeta nada no jogo, nao abre o processo dele para leitura e nao grava enquanto a pessoa esta em outro programa.
// Compila com: g++ -O2 -std=c++17 -static -s -municode -mwindows -D_WIN32_WINNT=0x0A00 REI_Clipes.cpp (ver build_tools.cmd)
#define UNICODE
#define INITGUID
#include <windows.h>
#include <shlobj.h>
#include <knownfolders.h>
#include <shellapi.h>
#include <d3d11_1.h>
#include <dxgi1_5.h>
#include <mfapi.h>
#include <mfidl.h>
#include <mferror.h>
#include <mftransform.h>
#include <mfreadwrite.h>
#include <codecapi.h>
#include <icodecapi.h>
#include <mmdeviceapi.h>
#include <audioclient.h>
#include <mmsystem.h>
#define ____FIReference_1_boolean_INTERFACE_DEFINED__ // o MinGW declara a mesma interface duas vezes em C++ (boolean e BYTE sao o mesmo tipo)
#include <windows.graphics.capture.h>
#include <windows.graphics.capture.interop.h>
#include <roapi.h>
#include <winstring.h>
#include <cstdio>
#include <cstdarg>
#include <cmath>
#include <atomic>
#include <condition_variable>
#include <deque>
#include <memory>
#include <mutex>
#include <set>
#include <string>
#include <thread>
#include <vector>

namespace WGC = ABI::Windows::Graphics::Capture;
namespace WD3D = ABI::Windows::Graphics::DirectX::Direct3D11;
#ifndef SUF
#define SUF L"" // no teste, outro sufixo: nao se mistura com o que ja esta rodando no PC
#endif

// ---------------------------------------------------------------- pecas pequenas
template<class T> struct P { // ponteiro COM que solta sozinho
    T* p = nullptr;
    P() {} P(const P& o) : p(o.p) { if (p) p->AddRef(); } P(P&& o) : p(o.p) { o.p = nullptr; } ~P() { solta(); }
    P& operator=(const P& o) { if (o.p) o.p->AddRef(); solta(); p = o.p; return *this; }
    P& operator=(P&& o) { std::swap(p, o.p); return *this; }
    void solta() { if (p) { T* q = p; p = nullptr; q->Release(); } }
    T** out() { solta(); return &p; } void** outv() { return (void**)out(); }
    T* operator->() const { return p; } operator T*() const { return p; }
    template<class U> HRESULT como(P<U>& u) const { return p ? p->QueryInterface(__uuidof(U), u.outv()) : E_POINTER; }
};
template<class F> static F api(const wchar_t* dll, const char* nome) { // tudo que e pesado so e carregado por quem grava: o vigia fica pequeno
    HMODULE m = LoadLibraryExW(dll, nullptr, LOAD_LIBRARY_SEARCH_SYSTEM32); return m ? (F)(void*)GetProcAddress(m, nome) : nullptr;
}
#define API(dll, nome) static auto p##nome = api<decltype(&nome)>(dll, #nome)

static std::wstring pasta_minha() { wchar_t p[MAX_PATH]; GetModuleFileNameW(nullptr, p, MAX_PATH); std::wstring s = p; return s.substr(0, s.find_last_of(L'\\') + 1); }
static std::wstring pasta_conhecida(REFKNOWNFOLDERID id) { PWSTR w = nullptr; std::wstring s; if (SUCCEEDED(SHGetKnownFolderPath(id, 0, nullptr, &w))) s = w; CoTaskMemFree(w); return s; }
static std::wstring pasta_dados() { // sem privilegio de administrador: estado e registro ficam na pasta da pessoa
    static std::wstring d;
#ifdef REI_TESTE_ALVO
    if (d.empty()) d = pasta_minha();
#endif
    if (d.empty()) { d = pasta_conhecida(FOLDERID_LocalAppData) + L"\\OtimizadorGabriel"; CreateDirectoryW(d.c_str(), nullptr); d += L"\\"; } return d;
}
static std::string estreita(const std::wstring& w) { int n = WideCharToMultiByte(CP_UTF8, 0, w.c_str(), (int)w.size(), nullptr, 0, nullptr, nullptr); std::string s(n, 0); WideCharToMultiByte(CP_UTF8, 0, w.c_str(), (int)w.size(), &s[0], n, nullptr, nullptr); return s; }
static std::wstring minusc(std::wstring s) { for (auto& c : s) c = (wchar_t)(ULONG_PTR)CharLowerW((LPWSTR)(ULONG_PTR)(WORD)c); return s; }
static std::wstring apara(const std::wstring& s) { size_t a = s.find_first_not_of(L" \t\r\n\xFEFF"), b = s.find_last_not_of(L" \t\r\n"); return a == std::wstring::npos ? L"" : s.substr(a, b - a + 1); }
static std::vector<std::wstring> partes(const std::wstring& s, wchar_t sep) { std::vector<std::wstring> v; size_t a = 0; while (a <= s.size()) { size_t b = s.find(sep, a); if (b == std::wstring::npos) b = s.size(); std::wstring x = apara(s.substr(a, b - a)); if (!x.empty()) v.push_back(x); a = b + 1; } return v; }

static std::mutex g_log;
static void logf(const char* f, ...) {
    std::lock_guard<std::mutex> l(g_log); std::wstring arq = pasta_dados() + L"clipes.log"; WIN32_FILE_ATTRIBUTE_DATA d;
    if (GetFileAttributesExW(arq.c_str(), GetFileExInfoStandard, &d) && d.nFileSizeLow > 200000) MoveFileExW(arq.c_str(), (arq + L".antigo").c_str(), MOVEFILE_REPLACE_EXISTING);
    FILE* a = _wfopen(arq.c_str(), L"a"); if (!a) return; SYSTEMTIME t; GetLocalTime(&t); fprintf(a, "%02d/%02d %02d:%02d:%02d  ", t.wDay, t.wMonth, t.wHour, t.wMinute, t.wSecond);
    va_list v; va_start(v, f); vfprintf(a, f, v); va_end(v); fputc('\n', a); fclose(a);
}
// o app le este arquivo para dizer na tela o que esta acontecendo: "parado", "gravando|jogo" ou "erro|motivo"
static void estado(const std::wstring& s) { std::wstring a = pasta_dados() + L"clipes.estado", t = a + L".tmp"; if (FILE* f = _wfopen(t.c_str(), L"wb")) { std::string u = estreita(s); fwrite(u.data(), 1, u.size(), f); fclose(f); MoveFileExW(t.c_str(), a.c_str(), MOVEFILE_REPLACE_EXISTING); } }
static LONGLONG agora() { static LARGE_INTEGER f = [] { LARGE_INTEGER x; QueryPerformanceFrequency(&x); return x; }(); LARGE_INTEGER c; QueryPerformanceCounter(&c); return c.QuadPart / f.QuadPart * 10000000 + c.QuadPart % f.QuadPart * 10000000 / f.QuadPart; } // 100 ns

// ---------------------------------------------------------------- o que a pessoa escolheu no app
struct Config {
    bool ligado = false, tela = false; int seg = 120, som = 1, nivel = 1; UINT tecla = VK_F10, mod = MOD_CONTROL | MOD_SHIFT; std::wstring pasta; std::set<std::wstring> jogos; std::vector<std::wstring> pastas; DWORD pausa = 0;
    void ler() {
        *this = Config(); FILE* f = _wfopen((pasta_minha() + L"REI_Clipes.ini").c_str(), L"r, ccs=UTF-8"); if (!f) return; static wchar_t l[32768];
        while (fgetws(l, 32768, f)) {
            std::wstring s = apara(l); size_t i = s.find(L'='); if (i == std::wstring::npos) continue; std::wstring k = s.substr(0, i), v = apara(s.substr(i + 1)); int n = _wtoi(v.c_str());
            if (k == L"ligado") ligado = n == 1; else if (k == L"segundos") seg = n < 10 ? 10 : n > 1200 ? 1200 : n; else if (k == L"modo") tela = v == L"tela"; else if (k == L"som") som = n; else if (k == L"nivel") nivel = n; else if (k == L"tecla") tecla = (UINT)n; else if (k == L"mod") mod = (UINT)n & 7; else if (k == L"pasta") pasta = v;
            else if (k == L"pausa") pausa = (DWORD)_wtoi64(v.c_str()); // o app esta medindo FPS: numero do processo dele
            else if (k == L"jogos") { for (auto& x : partes(minusc(v), L',')) jogos.insert(x); } else if (k == L"pastas") { for (auto& x : partes(minusc(v), L'|')) if (x.size() > 5) pastas.push_back(x.back() == L'\\' ? x : x + L"\\"); }
        }
        fclose(f); if (tela && som == 1) som = 2; /* com a tela toda nao ha um programa so para ouvir */ if (pasta.empty()) pasta = pasta_conhecida(FOLDERID_Videos) + L"\\Clipes";
    }
    bool pausado() const { if (!pausa) return false; HANDLE h = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pausa); if (!h) return GetLastError() == ERROR_ACCESS_DENIED; bool vivo = WaitForSingleObject(h, 0) == WAIT_TIMEOUT; CloseHandle(h); return vivo; }
};
static Config g_cfg;

// ---------------------------------------------------------------- a janela da frente e um jogo? (mesmas regras do REI_GameTuner)
static DWORD versao() { static DWORD b = 0; if (!b) { typedef LONG(WINAPI* RV)(OSVERSIONINFOW*); OSVERSIONINFOW v{ sizeof v }; if (auto rv = api<RV>(L"ntdll.dll", "RtlGetVersion")) rv(&v); b = v.dwBuildNumber ? v.dwBuildNumber : 1; } return b; }
// medido com a placa no limite, em tela cheia: copiar a tela custa 10 a 12% do FPS, copiar so a janela custa 1 a 4%.
// a tela inteira fica para o Windows 10, que desenha uma moldura amarela na janela capturada, e para o jogo que nao entrega a janela
static bool SEM_MOLDURA() { return versao() >= 20348; }
static bool cobre_tela(HWND w, RECT* onde = nullptr) {
    MONITORINFO m{ sizeof m }; RECT r; if (!GetMonitorInfoW(MonitorFromWindow(w, MONITOR_DEFAULTTONEAREST), &m) || !GetClientRect(w, &r)) return false;
    POINT a{ r.left, r.top }, b{ r.right, r.bottom }; ClientToScreen(w, &a); ClientToScreen(w, &b); if (onde) *onde = { a.x, a.y, b.x, b.y };
    return a.x <= m.rcMonitor.left && a.y <= m.rcMonitor.top && b.x >= m.rcMonitor.right && b.y >= m.rcMonitor.bottom;
}
// quem esta na frente. No teste quem manda e a janela de teste, para nao roubar o foco de quem esta usando o PC
static HWND frente() {
#ifdef REI_TESTE_ALVO
    return GetFileAttributesW(L"fora") != INVALID_FILE_ATTRIBUTES ? nullptr : FindWindowW(L"REI_ALVO", nullptr);
#else
    return GetForegroundWindow();
#endif
}
static bool e_jogo(HWND w, DWORD& pid, std::wstring& exe) {
    static const std::set<std::wstring> NAO = { L"obs64.exe", L"obs32.exe", L"blender.exe", L"soundpad.exe", L"aseprite.exe", L"krita.exe", L"losslessscaling.exe", L"vtube studio.exe", L"voicemod.exe", L"sharex.exe", L"rainmeter.exe", L"displayfusion.exe",
        L"godot.windows.opt.tools.64.exe", L"rpgmv.exe", L"vrmonitor.exe", L"vrserver.exe", L"vrdashboard.exe", L"borderless gaming.exe", L"borderlessgaming.exe", L"crosshairx.exe", L"fpsmonitor.exe", L"icue.exe", L"explorer.exe", L"otimizadorgabriel.exe", L"robloxstudiobeta.exe",
        L"steam.exe", L"steamwebhelper.exe", L"discord.exe", L"chrome.exe", L"brave.exe", L"msedge.exe", L"firefox.exe", L"opera.exe", L"vlc.exe", L"spotify.exe" };
    if (!w || !IsWindowVisible(w)) return false; GetWindowThreadProcessId(w, &pid); if (!pid) return false;
    HANDLE h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid); if (!h) return false; // so o nome do programa: nao le a memoria dele
    wchar_t p[1024]; DWORD n = 1024; bool ok = QueryFullProcessImageNameW(h, 0, p, &n); CloseHandle(h); if (!ok) return false;
    std::wstring f = minusc(p); exe = f.substr(f.find_last_of(L'\\') + 1);
#ifdef REI_TESTE_ALVO
    return exe == REI_TESTE_ALVO; // so no teste: nenhuma outra janela do PC e gravada
#endif
    if (NAO.count(exe) || f.find(L"wallpaper_engine") != std::wstring::npos) return false;
    RECT r; if (!GetClientRect(w, &r) || r.right < 640 || r.bottom < 480) return false; // tela de abertura e lancador pequeno
    if (g_cfg.jogos.count(exe)) return true;
    if (exe == L"javaw.exe" || exe == L"java.exe") { wchar_t c[64] = L""; GetClassNameW(w, c, 64); return !wcsncmp(c, L"GLFW", 4) || !wcscmp(c, L"LWJGL"); }
    if (f.find(L"\\launcher\\") != std::wstring::npos || f.find(L"\\riot client\\") != std::wstring::npos || f.find(L"\\social club\\") != std::wstring::npos) return false;
    QUERY_USER_NOTIFICATION_STATE q; if (SUCCEEDED(SHQueryUserNotificationState(&q)) && q == QUNS_RUNNING_D3D_FULL_SCREEN && cobre_tela(w)) return true;
    for (auto s : { L"\\steamapps\\common\\", L"\\epic games\\", L"\\riot games\\", L"\\xboxgames\\", L"\\ea games\\", L"\\ubisoft game launcher\\games\\", L"\\gog galaxy\\games\\", L"\\rockstar games\\", L"\\fivem.app\\", L"\\roblox\\versions\\", L"\\bluestacks_nxt\\", L"\\gog games\\",
        L"\\origin games\\", L"\\amazon games\\library\\" }) if (f.find(s) != std::wstring::npos) return true;
    for (auto& s : g_cfg.pastas) if (f.compare(0, s.size(), s) == 0) return true;
    size_t a = f.find(L"\\windowsapps\\"), b = a == std::wstring::npos ? a : f.find(L'\\', a + 13);
    return b != std::wstring::npos && GetFileAttributesW((f.substr(0, b) + L"\\microsoftgame.config").c_str()) != INVALID_FILE_ATTRIBUTES;
}

// ---------------------------------------------------------------- a fita: os ultimos segundos, ja comprimidos
// Replay longo (de mais de um minuto): em vez de ocupar a memoria do jogo, a fita vai para um arquivo em roda, em blocos de 1 MB. O arquivo e temporario:
// o Windows apaga quando o gravador fecha, mesmo que ele caia. Sem passar pelo cache do Windows, que empurraria para fora os arquivos do jogo.
struct Disco {
    static const size_t BL = 1 << 20; struct Bloco { BYTE* p; ULONGLONG n; ~Bloco() { VirtualFree(p, 0, MEM_RELEASE); } };
    HANDLE f = INVALID_HANDLE_VALUE, le = INVALID_HANDLE_VALUE; ULONGLONG blocos = 0, fim = 0; std::mutex m; std::condition_variable cv; std::deque<std::shared_ptr<Bloco>> fila; std::thread linha; bool acabou = false; std::atomic<bool> quebrou{ false };
    static std::shared_ptr<Bloco> novo(ULONGLONG n) { BYTE* p = (BYTE*)VirtualAlloc(nullptr, BL, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE); return p ? std::shared_ptr<Bloco>(new Bloco{ p, n }) : nullptr; }
    bool abrir(const std::wstring& arq, ULONGLONG bytes) {
        blocos = bytes / BL + 4; f = CreateFileW(arq.c_str(), GENERIC_WRITE | DELETE, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, CREATE_ALWAYS, FILE_ATTRIBUTE_HIDDEN | FILE_ATTRIBUTE_TEMPORARY | FILE_FLAG_NO_BUFFERING | FILE_FLAG_DELETE_ON_CLOSE, nullptr); if (f == INVALID_HANDLE_VALUE) return false;
        LARGE_INTEGER t; t.QuadPart = (LONGLONG)(blocos * BL); if (!SetFilePointerEx(f, t, nullptr, FILE_BEGIN) || !SetEndOfFile(f)) return false; // reserva o espaco de uma vez: se faltar, da para saber agora
        le = CreateFileW(arq.c_str(), GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, nullptr, OPEN_EXISTING, FILE_FLAG_NO_BUFFERING, nullptr); if (le == INVALID_HANDLE_VALUE) return false;
        FILE_IO_PRIORITY_HINT_INFO pr{ IoPriorityHintLow }; SetFileInformationByHandle(f, FileIoPriorityHintInfo, &pr, sizeof pr); // o jogo lendo o disco passa na frente
        linha = std::thread([this] { gravar(); }); return true;
    }
    static bool vai(HANDLE h, bool escreve, BYTE* p, ULONGLONG em) { OVERLAPPED o{}; o.Offset = (DWORD)em; o.OffsetHigh = (DWORD)(em >> 32); DWORD n = 0; return (escreve ? WriteFile(h, p, (DWORD)BL, &n, &o) : ReadFile(h, p, (DWORD)BL, &n, &o)) && n == BL; }
    void gravar() {
        std::unique_lock<std::mutex> l(m);
        for (;;) { cv.wait(l, [&] { return acabou || (!fila.empty() && (fila.front()->n + 1) * BL <= fim); }); if (acabou) return; auto b = fila.front(); l.unlock(); bool ok = vai(f, true, b->p, b->n % blocos * BL); l.lock(); if (!ok) { quebrou = true; return; } fila.pop_front(); }
    }
    // devolve onde ficou; -1 = o disco nao acompanha ou deu erro
    LONGLONG por(const void* p, size_t n) {
        std::lock_guard<std::mutex> l(m); if (quebrou || fila.size() > 64) return -1; ULONGLONG em = fim; const BYTE* q = (const BYTE*)p;
        while (n) { size_t o = fim % BL, k = std::min(n, BL - o); if (!o) { auto b = novo(fim / BL); if (!b) { quebrou = true; return -1; } fila.push_back(b); } memcpy(fila.back()->p + o, q, k); fim += k; q += k; n -= k; if (o + k == BL) cv.notify_one(); } return (LONGLONG)em;
    }
    bool vale(ULONGLONG pos) { std::lock_guard<std::mutex> l(m); return pos / BL + blocos > fim / BL + 1; } // ainda nao passaram por cima
    struct Leitor { std::shared_ptr<Bloco> b; ULONGLONG n = ~0ull; };
    bool ler(Leitor& c, ULONGLONG pos, void* p, size_t n) {
        BYTE* q = (BYTE*)p;
        while (n) {
            ULONGLONG i = pos / BL; size_t o = pos % BL, k = std::min(n, BL - o); bool aqui = false; { std::lock_guard<std::mutex> l(m); for (auto& b : fila) if (b->n == i) { memcpy(q, b->p + o, k); aqui = true; break; } }
            if (!aqui) { if (c.n != i) { if (!c.b && !(c.b = novo(0))) return false; c.n = ~0ull; if (!vale(i * BL) || !vai(le, false, c.b->p, i % blocos * BL) || !vale(i * BL)) return false; c.n = i; } memcpy(q, c.b->p + o, k); }
            pos += k; q += k; n -= k;
        }
        return true;
    }
    void fechar() { { std::lock_guard<std::mutex> l(m); acabou = true; } cv.notify_all(); if (linha.joinable()) linha.join(); if (le != INVALID_HANDLE_VALUE) CloseHandle(le); if (f != INVALID_HANDLE_VALUE) CloseHandle(f); le = f = INVALID_HANDLE_VALUE; }
};
struct Quadro { std::vector<BYTE> b; LONGLONG t; bool chave; LONGLONG pos = -1; UINT32 n = 0; }; // b vazio = esta no disco, em pos
struct Trecho { LONGLONG de, n, pos; }; // som no disco: a partir da amostra "de"; o que falta entre dois trechos e silencio
struct Fita {
    std::mutex m; std::deque<std::shared_ptr<Quadro>> v; size_t bytes = 0; LONGLONG limite = 0; std::vector<BYTE> cabeca; // SPS e PPS do H.264
    std::vector<short> som; LONGLONG somFim = 0; bool temSom = false; // som em roda, 48 kHz estereo; a posicao e o proprio tempo do video
    std::shared_ptr<Disco> disco, somDisco; std::deque<Trecho> trechos; bool pulando = false;
    void tira() { size_t i = 1; while (i < v.size() && !v[i]->chave) i++; for (size_t k = 0; k < i && !v.empty(); k++) { bytes -= v.front()->n; v.pop_front(); } }
    void por(std::shared_ptr<Quadro> q) {
        std::lock_guard<std::mutex> l(m); q->n = (UINT32)q->b.size();
        if (disco) { if (pulando && !q->chave) return; q->pos = disco->por(q->b.data(), q->b.size()); pulando = q->pos < 0; if (pulando) return; q->b = std::vector<BYTE>(); } // disco atrasado: recomeca no proximo quadro completo
        bytes += q->n; v.push_back(q);
        // sai um trecho inteiro por vez: o clipe tem que comecar num quadro completo
        for (;;) { size_t i = 1; while (i < v.size() && !v[i]->chave) i++; if (i >= v.size() || q->t - v[i]->t < limite) break; tira(); }
        if (disco) while (v.size() > 1 && !disco->vale((ULONGLONG)v.front()->pos)) tira();
    }
    void porSomNoDisco(const short* s, UINT32 n, LONGLONG em) {
        if (temSom && em < somFim + 2400) { if (somFim - em > 2400) { LONGLONG pula = somFim - em; if (pula >= n) return; if (s) s += pula * 2; n -= (UINT32)pula; } em = somFim; } if (!s) { if (temSom) somFim = em + n; return; } // silencio nao ocupa disco
        LONGLONG pos = somDisco->por(s, (size_t)n * 4); if (pos < 0) return; if (!trechos.empty() && trechos.back().de + trechos.back().n == em && trechos.back().pos + trechos.back().n * 4 == pos) trechos.back().n += n; else trechos.push_back({ em, n, pos }); somFim = em + n; temSom = true;
        while (trechos.size() > 1 && trechos.front().de + trechos.front().n < somFim - limite * 48 / 10000 - 480000) trechos.pop_front();
    }
    void porSom(const short* s, UINT32 n, LONGLONG t) {
        std::lock_guard<std::mutex> l(m); LONGLONG cap = (LONGLONG)som.size() / 2, em = t * 48 / 10000; if (em < 0) return; if (somDisco) { porSomNoDisco(s, n, em); return; } if (som.empty()) return;
        if (!temSom || llabs(em - somFim) > 2400) { if (temSom && em < somFim) { LONGLONG pula = somFim - em; if (pula >= n) return; if (s) s += pula * 2; n -= (UINT32)pula; em = somFim; } LONGLONG vazio = temSom ? (em - somFim < cap ? em - somFim : cap) : cap; for (LONGLONG k = em - vazio; k < em; k++) { LONGLONG i = ((k % cap) + cap) % cap; som[i * 2] = som[i * 2 + 1] = 0; } somFim = em; temSom = true; } // buraco (nada tocando): silencio
        for (UINT32 k = 0; k < n; k++, somFim++) { LONGLONG i = somFim % cap; som[i * 2] = s ? s[k * 2] : 0; som[i * 2 + 1] = s ? s[k * 2 + 1] : 0; }
    }
};

// ---------------------------------------------------------------- o gravador
static const GUID IID_AcessoDxgi = { 0xA9B3D012, 0x3DF2, 0x4EE3, { 0xB8, 0xD1, 0x86, 0x95, 0xF4, 0x57, 0xD3, 0xC1 } }; // IDirect3DDxgiInterfaceAccess
struct AcessoDxgi : IUnknown { virtual HRESULT STDMETHODCALLTYPE GetInterface(REFIID iid, void** p) = 0; };
static const GUID IID_Sessao5 = { 0x67c0ea62, 0x1f85, 0x5061, { 0x92, 0x5a, 0x23, 0x9b, 0xe0, 0xac, 0x09, 0xcb } }; // IGraphicsCaptureSession5 (Windows 11 24H2)
struct Sessao5 : IInspectable { virtual HRESULT STDMETHODCALLTYPE get_MinUpdateInterval(LONGLONG*) = 0; virtual HRESULT STDMETHODCALLTYPE put_MinUpdateInterval(LONGLONG) = 0; };

struct Gravador {
    static const int FPS = 60; static const LONGLONG PASSO = 10000000 / FPS;
    HWND alvo = nullptr; DWORD pid = 0; std::wstring exe, titulo; Fita fita; std::atomic<bool> fim{ false }, parado{ false }; std::atomic<LONGLONG> zero{ 0 }; // zero = instante que vale 0 no video; anda para a frente a cada pausa
    LONGLONG pausouEm = 0; std::string erro; std::atomic<unsigned> feitos{ 0 }, perdidos{ 0 }; std::atomic<bool> pronto{ false };
    // video
    P<ID3D11Device> dev; P<ID3D11DeviceContext> ctx; P<ID3D11VideoDevice> vdev; P<ID3D11VideoContext> vctx; P<IDXGIOutputDuplication> dup; bool segura = false; DXGI_MODE_ROTATION giro = DXGI_MODE_ROTATION_IDENTITY;
    P<WGC::IDirect3D11CaptureFramePool> piscina; P<WGC::IGraphicsCaptureSession> sessao; P<WD3D::IDirect3DDevice> wdev; ABI::Windows::Graphics::SizeInt32 tamPiscina{};
    P<ID3D11VideoProcessorEnumerator> venum; P<ID3D11VideoProcessor> vproc; UINT inW = 0, inH = 0, outW = 0, outH = 0; P<ID3D11Texture2D> copia; std::vector<std::pair<ID3D11Texture2D*, P<ID3D11VideoProcessorInputView>>> vistas;
    struct Vaga { P<ID3D11Texture2D> t; P<ID3D11VideoProcessorOutputView> v; P<IMFSample> s; }; std::vector<Vaga> vagas;
    P<IMFTransform> mft; P<IMFMediaEventGenerator> ev; P<IMFDXGIDeviceManager> ger; int pedidos = 0; std::string nomeCod;
    // ponteiro do mouse: a duplicacao de tela entrega a parte
    P<ID3D11Texture2D> pont; P<ID3D11VideoProcessorInputView> vpont; UINT pW = 0, pH = 0; POINT pPos{}; bool pVe = false, pNovo = false, pMistura = false; std::vector<BYTE> pForma; DXGI_OUTDUPL_POINTER_SHAPE_INFO pInfo{};

    bool tela = false; HWND fonte = nullptr; HMONITOR mon = nullptr; LONGLONG ultChave = -1; std::atomic<bool> semEspaco{ false };
    // tela toda: com um jogo na frente grava so a janela dele, que custa bem menos FPS; fora do jogo, o monitor
    HWND escolher() {
        if (!tela) return alvo; static HWND ult = nullptr, res = nullptr; static ULONGLONG quando = 0; HWND f = frente(); if (f == ult && GetTickCount64() - quando < 2000) return res; ult = f; quando = GetTickCount64();
        DWORD id = 0; std::wstring e; return res = SEM_MOLDURA() && f && e_jogo(f, id, e) && MonitorFromWindow(f, MONITOR_DEFAULTTONEAREST) == mon ? f : nullptr;
    }
    LONGLONG tempo(LONGLONG q) const { return q - zero; }
    bool falha(const char* o, HRESULT hr) { char b[160]; snprintf(b, sizeof b, "%s (0x%08lX)", o, (unsigned long)hr); erro = b; logf("%s", b); return false; }

    // ---- aparelho
    bool aparelho(HMONITOR mon) {
        API(L"dxgi.dll", CreateDXGIFactory1); API(L"d3d11.dll", D3D11CreateDevice); if (!pCreateDXGIFactory1 || !pD3D11CreateDevice) return falha("sem Direct3D 11", E_FAIL);
        P<IDXGIFactory1> f; HRESULT hr = pCreateDXGIFactory1(__uuidof(IDXGIFactory1), f.outv()); if (FAILED(hr)) return falha("DXGI", hr);
        P<IDXGIAdapter1> a; P<IDXGIAdapter> dono; P<IDXGIOutput> s;
        for (UINT i = 0; !dono && f->EnumAdapters1(i, a.out()) == S_OK; i++) for (UINT k = 0; !dono && a->EnumOutputs(k, s.out()) == S_OK; k++) { DXGI_OUTPUT_DESC d; if (s->GetDesc(&d) == S_OK && d.Monitor == mon) { a.como(dono); giro = d.Rotation; saida = s; } }
        D3D_FEATURE_LEVEL n[] = { D3D_FEATURE_LEVEL_11_1, D3D_FEATURE_LEVEL_11_0, D3D_FEATURE_LEVEL_10_1 };
        hr = pD3D11CreateDevice(dono, dono ? D3D_DRIVER_TYPE_UNKNOWN : D3D_DRIVER_TYPE_HARDWARE, nullptr, D3D11_CREATE_DEVICE_BGRA_SUPPORT | D3D11_CREATE_DEVICE_VIDEO_SUPPORT, n, 3, D3D11_SDK_VERSION, dev.out(), nullptr, ctx.out()); if (FAILED(hr)) return falha("Direct3D", hr);
        if (FAILED(hr = dev.como(vdev)) || FAILED(hr = ctx.como(vctx))) return falha("placa sem video por Direct3D", hr);
        P<ID3D10Multithread> mt; if (SUCCEEDED(ctx.como(mt)) || SUCCEEDED(dev.como(mt))) mt->SetMultithreadProtected(TRUE); // o codificador usa o mesmo aparelho em outra linha de execucao
        return true;
    }
    P<IDXGIOutput> saida;

    // ---- codificador de video da placa
    static void poe(ICodecAPI* c, const GUID& g, ULONG v, bool logico = false) { VARIANT x{}; if (logico) { x.vt = VT_BOOL; x.boolVal = v ? VARIANT_TRUE : VARIANT_FALSE; } else { x.vt = VT_UI4; x.ulVal = v; } c->SetValue(&g, &x); } // o que o codificador nao conhece ele recusa, e segue sem
    bool codificador(UINT w, UINT h, UINT taxa) {
        API(L"mfplat.dll", MFCreateDXGIDeviceManager); API(L"mfplat.dll", MFTEnumEx); API(L"mfplat.dll", MFCreateMediaType); if (!pMFCreateDXGIDeviceManager || !pMFTEnumEx || !pMFCreateMediaType) return falha("sem Media Foundation", E_NOTIMPL);
        UINT tk = 0; HRESULT hr; if (FAILED(hr = pMFCreateDXGIDeviceManager(&tk, ger.out())) || FAILED(hr = ger->ResetDevice(dev, tk))) return falha("gerenciador de video", hr);
        MFT_REGISTER_TYPE_INFO in{ MFMediaType_Video, MFVideoFormat_NV12 }, out{ MFMediaType_Video, MFVideoFormat_H264 }; IMFActivate** l = nullptr; UINT32 n = 0;
        hr = pMFTEnumEx(MFT_CATEGORY_VIDEO_ENCODER, MFT_ENUM_FLAG_HARDWARE | MFT_ENUM_FLAG_SORTANDFILTER, &in, &out, &l, &n); if (FAILED(hr) || !n) { CoTaskMemFree(l); return falha("sem codificador", FAILED(hr) ? hr : MF_E_TOPO_CODEC_NOT_FOUND); }
        // notebook tem dois (Intel e NVIDIA): serve o que aceitar a placa onde a imagem esta
        for (UINT32 i = 0; i < n; i++) { if (!mft) { hr = tentar(l[i], w, h, taxa, pMFCreateMediaType); if (FAILED(hr)) { ev.solta(); mft.solta(); l[i]->ShutdownObject(); } } l[i]->Release(); }
        CoTaskMemFree(l); return mft ? true : falha("sem codificador nesta placa", hr);
    }
    template<class F> HRESULT tentar(IMFActivate* a, UINT w, UINT h, UINT taxa, F criaTipo) {
        HRESULT hr = a->ActivateObject(__uuidof(IMFTransform), mft.outv()); if (FAILED(hr)) return hr; P<IMFAttributes> at; if (SUCCEEDED(mft->GetAttributes(at.out()))) { at->SetUINT32(MF_TRANSFORM_ASYNC_UNLOCK, TRUE); }
        if (FAILED(hr = mft.como(ev))) return hr; if (FAILED(hr = mft->ProcessMessage(MFT_MESSAGE_SET_D3D_MANAGER, (ULONG_PTR)(IMFDXGIDeviceManager*)ger))) return hr;
        P<ICodecAPI> c; if (SUCCEEDED(mft.como(c))) { poe(c, CODECAPI_AVEncCommonRateControlMode, eAVEncCommonRateControlMode_CBR); poe(c, CODECAPI_AVEncCommonMeanBitRate, taxa); poe(c, CODECAPI_AVEncMPVGOPSize, FPS); poe(c, CODECAPI_AVEncMPVDefaultBPictureCount, 0); poe(c, CODECAPI_AVEncCommonQualityVsSpeed, 33); poe(c, CODECAPI_AVLowLatencyMode, 1, true); }
        P<IMFMediaType> o, e; if (FAILED(hr = criaTipo(o.out())) || FAILED(hr = criaTipo(e.out()))) return hr;
        for (IMFMediaType* t : { o.p, e.p }) { t->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video); t->SetUINT64(MF_MT_FRAME_SIZE, (UINT64)w << 32 | h); t->SetUINT64(MF_MT_FRAME_RATE, (UINT64)FPS << 32 | 1); t->SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, 1ull << 32 | 1); t->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive);
            t->SetUINT32(MF_MT_YUV_MATRIX, MFVideoTransferMatrix_BT709); t->SetUINT32(MF_MT_VIDEO_PRIMARIES, MFVideoPrimaries_BT709); t->SetUINT32(MF_MT_TRANSFER_FUNCTION, MFVideoTransFunc_709); t->SetUINT32(MF_MT_VIDEO_NOMINAL_RANGE, MFNominalRange_16_235); }
        o->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_H264); o->SetUINT32(MF_MT_AVG_BITRATE, taxa); o->SetUINT32(MF_MT_MPEG2_PROFILE, eAVEncH264VProfile_High); e->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_NV12);
        if (FAILED(hr = mft->SetOutputType(0, o, 0))) return hr; if (FAILED(hr = mft->SetInputType(0, e, 0))) return hr;
        if (FAILED(hr = mft->ProcessMessage(MFT_MESSAGE_NOTIFY_BEGIN_STREAMING, 0)) || FAILED(hr = mft->ProcessMessage(MFT_MESSAGE_NOTIFY_START_OF_STREAM, 0))) return hr;
        WCHAR* nm = nullptr; UINT32 k; if (SUCCEEDED(a->GetAllocatedString(MFT_FRIENDLY_NAME_Attribute, &nm, &k))) { nomeCod = estreita(nm); CoTaskMemFree(nm); } return S_OK;
    }
    // o codificador pede quadro e entrega quadro por avisos: aqui le todos os que ja chegaram, sem esperar
    bool avisos() {
        for (;;) {
            P<IMFMediaEvent> e; HRESULT hr = ev->GetEvent(MF_EVENT_FLAG_NO_WAIT, e.out()); if (hr == MF_E_NO_EVENTS_AVAILABLE) return true; if (FAILED(hr)) return falha("codificador parou", hr);
            MediaEventType t = MEUnknown; e->GetType(&t); if (t == METransformNeedInput) pedidos++; else if (t == METransformHaveOutput) { if (!recolhe()) return false; } else if (t == MEError) { HRESULT s = E_FAIL; e->GetStatus(&s); return falha("codificador deu erro", s); }
        }
    }
    bool recolhe() {
        API(L"mfplat.dll", MFCreateSample); API(L"mfplat.dll", MFCreateMemoryBuffer); MFT_OUTPUT_STREAM_INFO si{}; mft->GetOutputStreamInfo(0, &si); MFT_OUTPUT_DATA_BUFFER o{}; P<IMFSample> meu;
        if (!(si.dwFlags & (MFT_OUTPUT_STREAM_PROVIDES_SAMPLES | MFT_OUTPUT_STREAM_CAN_PROVIDE_SAMPLES))) { P<IMFMediaBuffer> b; pMFCreateSample(meu.out()); pMFCreateMemoryBuffer(si.cbSize ? si.cbSize : outW * outH * 2, b.out()); meu->AddBuffer(b); o.pSample = meu; }
        DWORD st = 0; HRESULT hr = mft->ProcessOutput(0, 1, &o, &st); if (o.pEvents) o.pEvents->Release();
        if (hr == MF_E_TRANSFORM_STREAM_CHANGE) { P<IMFMediaType> t; if (SUCCEEDED(mft->GetOutputAvailableType(0, 0, t.out()))) mft->SetOutputType(0, t, 0); return true; } if (FAILED(hr)) return falha("codificador nao entregou", hr);
        IMFSample* s = o.pSample; if (!s) return true; auto q = std::make_shared<Quadro>(); UINT32 k = 0; s->GetSampleTime(&q->t); s->GetUINT32(MFSampleExtension_CleanPoint, &k); q->chave = k != 0;
        P<IMFMediaBuffer> b; BYTE* p; DWORD n; if (SUCCEEDED(s->ConvertToContiguousBuffer(b.out())) && SUCCEEDED(b->Lock(&p, nullptr, &n))) { q->b.assign(p, p + n); b->Unlock(); } if (s != meu.p) s->Release();
        if (q->chave && fita.cabeca.empty()) cabecalho(q->b); if (!q->b.empty()) { fita.por(q); feitos++; } return true;
    }
    // SPS e PPS: o MP4 precisa deles no comeco do arquivo
    void cabecalho(const std::vector<BYTE>& b) {
        std::vector<BYTE> c; size_t n = b.size(); auto marca = [&](size_t i) { return i + 3 < n && !b[i] && !b[i + 1] && b[i + 2] == 1; };
        for (size_t i = 0; i + 3 < n;) { if (!marca(i)) { i++; continue; } size_t a = i + 3, f = a; while (f < n && !marca(f)) f++; BYTE t = b[a] & 31; size_t e = f; if (f < n) while (e > a && !b[e - 1]) e--; if (t == 7 || t == 8) { c.insert(c.end(), { 0, 0, 0, 1 }); c.insert(c.end(), b.begin() + a, b.begin() + e); } if (t == 5 || t == 1) break; i = f; }
        P<IMFMediaType> o; UINT8* p = nullptr; UINT32 k = 0; if (c.empty() && SUCCEEDED(mft->GetOutputCurrentType(0, o.out())) && SUCCEEDED(o->GetAllocatedBlob(MF_MT_MPEG_SEQUENCE_HEADER, &p, &k))) { c.assign(p, p + k); CoTaskMemFree(p); }
        std::lock_guard<std::mutex> l(fita.m); fita.cabeca = c;
    }

    // ---- redutor: a placa corta o tamanho e troca as cores para o formato do video
    bool redutor(UINT w, UINT h) {
        vistas.clear(); copia.solta(); vproc.solta(); venum.solta(); vpont.solta(); inW = w; inH = h; D3D11_VIDEO_PROCESSOR_CONTENT_DESC d{}; d.InputFrameFormat = D3D11_VIDEO_FRAME_FORMAT_PROGRESSIVE; d.InputFrameRate = d.OutputFrameRate = { (UINT)FPS, 1 }; d.InputWidth = w; d.InputHeight = h; d.OutputWidth = outW; d.OutputHeight = outH; d.Usage = D3D11_VIDEO_USAGE_OPTIMAL_SPEED;
        HRESULT hr; if (FAILED(hr = vdev->CreateVideoProcessorEnumerator(&d, venum.out())) || FAILED(hr = vdev->CreateVideoProcessor(venum, 0, vproc.out()))) return falha("redutor de video", hr);
        D3D11_VIDEO_PROCESSOR_CAPS cp{}; venum->GetVideoProcessorCaps(&cp); pMistura = cp.MaxInputStreams >= 2;
        for (UINT i = 0; i < (pMistura ? 2u : 1u); i++) { vctx->VideoProcessorSetStreamFrameFormat(vproc, i, D3D11_VIDEO_FRAME_FORMAT_PROGRESSIVE); vctx->VideoProcessorSetStreamAutoProcessingMode(vproc, i, FALSE); D3D11_VIDEO_PROCESSOR_COLOR_SPACE c{}; c.RGB_Range = 0; vctx->VideoProcessorSetStreamColorSpace(vproc, i, &c); }
        D3D11_VIDEO_PROCESSOR_COLOR_SPACE c{}; c.YCbCr_Matrix = 1; c.Nominal_Range = D3D11_VIDEO_PROCESSOR_NOMINAL_RANGE_16_235; vctx->VideoProcessorSetOutputColorSpace(vproc, &c);
        bool deitado = giro == DXGI_MODE_ROTATION_ROTATE90 || giro == DXGI_MODE_ROTATION_ROTATE270; UINT rw = deitado ? h : w, rh = deitado ? w : h; // monitor em pe
        if (dup && giro > DXGI_MODE_ROTATION_IDENTITY) vctx->VideoProcessorSetStreamRotation(vproc, 0, TRUE, giro == DXGI_MODE_ROTATION_ROTATE90 ? D3D11_VIDEO_PROCESSOR_ROTATION_90 : giro == DXGI_MODE_ROTATION_ROTATE180 ? D3D11_VIDEO_PROCESSOR_ROTATION_180 : D3D11_VIDEO_PROCESSOR_ROTATION_270);
        double e = std::min((double)outW / rw, (double)outH / rh); LONG dw = (LONG)(rw * e + .5), dh = (LONG)(rh * e + .5); area = { ((LONG)outW - dw) / 2, ((LONG)outH - dh) / 2, 0, 0 }; area.right = area.left + dw; area.bottom = area.top + dh; // o tamanho mudou no meio: a imagem cabe inteira, com faixas
        RECT todo{ 0, 0, (LONG)w, (LONG)h }, fora{ 0, 0, (LONG)outW, (LONG)outH }; vctx->VideoProcessorSetStreamSourceRect(vproc, 0, TRUE, &todo); vctx->VideoProcessorSetStreamDestRect(vproc, 0, TRUE, &area); vctx->VideoProcessorSetOutputTargetRect(vproc, TRUE, &fora);
        for (auto& v : vagas) { v.v.solta(); D3D11_VIDEO_PROCESSOR_OUTPUT_VIEW_DESC o{}; o.ViewDimension = D3D11_VPOV_DIMENSION_TEXTURE2D; if (FAILED(hr = vdev->CreateVideoProcessorOutputView(v.t, venum, &o, v.v.out()))) return falha("saida do redutor", hr); }
        return true;
    }
    RECT area{};
    // ate um minuto cabe na memoria; mais que isso vai para o disco. Com pouca memoria no PC, metade disso
    bool guardar(UINT taxa) {
        MEMORYSTATUSEX me{ sizeof me }; GlobalMemoryStatusEx(&me); ULONGLONG video = (ULONGLONG)taxa / 8 * g_cfg.seg, som = g_cfg.som ? 192000ull * g_cfg.seg : 0; if (video < (me.ullTotalPhys > (12ull << 30) ? 130000000ull : 64000000ull)) return true;
        SHCreateDirectoryExW(nullptr, g_cfg.pasta.c_str(), nullptr); std::wstring b = g_cfg.pasta + L"\\~replay" + std::to_wstring(GetCurrentProcessId()); ULARGE_INTEGER livre{}; GetDiskFreeSpaceExW(g_cfg.pasta.c_str(), &livre, nullptr, nullptr); ULONGLONG fv = video + video / 5 + (48ull << 20), fs = som ? som + som / 10 + (8ull << 20) : 0;
        if (livre.QuadPart < fv + fs + video + (500ull << 20)) { semEspaco = true; logf("sem espaco: a fita pede %llu MB e o disco tem %llu MB", (fv + fs + video) >> 20, livre.QuadPart >> 20); return falha("falta espaco no disco", E_FAIL); } // a fita, o video salvo e uma folga
        auto d = std::make_shared<Disco>(), ds = std::make_shared<Disco>(); if (!d->abrir(b + L"v.tmp", fv) || (fs && !ds->abrir(b + L"s.tmp", fs))) { HRESULT hr = HRESULT_FROM_WIN32(GetLastError()); d->fechar(); ds->fechar(); return falha("nao criou a fita no disco", hr); }
        std::lock_guard<std::mutex> l(fita.m); fita.disco = d; if (fs) fita.somDisco = ds; std::vector<short>().swap(fita.som); logf("fita de %d s no disco: %llu MB", g_cfg.seg, (fv + fs) >> 20); return true;
    }
    bool preparar(UINT w, UINT h) { // na primeira imagem: so ai se sabe o tamanho de verdade
        bool deitado = dup && (giro == DXGI_MODE_ROTATION_ROTATE90 || giro == DXGI_MODE_ROTATION_ROTATE270); UINT rw = deitado ? h : w, rh = deitado ? w : h; static const UINT ALT[] = { 720, 1080, 1440 }, TX[] = { 8, 16, 28 }; int n = g_cfg.nivel < 0 ? 0 : g_cfg.nivel > 2 ? 2 : g_cfg.nivel;
        outH = std::min(rh, ALT[n]); outW = (UINT)((ULONGLONG)rw * outH / rh); if (outW > 4096) { outH = (UINT)((ULONGLONG)outH * 4096 / outW); outW = 4096; } outW &= ~1u; outH &= ~1u;
        double cheio = ALT[n] * (ALT[n] * 16.0 / 9), parte = outW * outH / cheio; UINT taxa = (UINT)(TX[n] * 1000000 * (parte < .35 ? .35 : parte > 1.4 ? 1.4 : parte)); if (!codificador(outW, outH, taxa) || !guardar(taxa)) return false;
        API(L"mfplat.dll", MFCreateDXGISurfaceBuffer); API(L"mfplat.dll", MFCreateSample); vagas.resize(8); HRESULT hr;
        for (auto& v : vagas) {
            D3D11_TEXTURE2D_DESC d{}; d.Width = outW; d.Height = outH; d.MipLevels = d.ArraySize = d.SampleDesc.Count = 1; d.Format = DXGI_FORMAT_NV12; d.BindFlags = D3D11_BIND_RENDER_TARGET | D3D11_BIND_VIDEO_ENCODER; if (FAILED(dev->CreateTexture2D(&d, nullptr, v.t.out()))) { d.BindFlags = D3D11_BIND_RENDER_TARGET; if (FAILED(hr = dev->CreateTexture2D(&d, nullptr, v.t.out()))) return falha("textura do video", hr); }
            P<IMFMediaBuffer> b; P<IMF2DBuffer> b2; DWORD k = 0; if (FAILED(hr = pMFCreateDXGISurfaceBuffer(__uuidof(ID3D11Texture2D), v.t, 0, FALSE, b.out()))) return falha("quadro do video", hr); if (SUCCEEDED(b.como(b2))) b2->GetContiguousLength(&k); b->SetCurrentLength(k); if (FAILED(hr = pMFCreateSample(v.s.out())) || FAILED(hr = v.s->AddBuffer(b))) return falha("amostra", hr);
        }
        if (!redutor(w, h)) return false; logf("gravando %s: %ux%u -> %ux%u, %u Mbps, ultimos %d s, %s, %s", estreita(exe).c_str(), w, h, outW, outH, taxa / 1000000, g_cfg.seg, dup ? "tela" : "janela", nomeCod.c_str()); return true;
    }
    Vaga* livre() { for (auto& v : vagas) { v.s->AddRef(); if (v.s->Release() == 1) return &v; } return nullptr; } // o codificador segura a amostra enquanto usa a textura
    ID3D11VideoProcessorInputView* vista(ID3D11Texture2D* t) {
        for (auto& x : vistas) if (x.first == t) return x.second; D3D11_VIDEO_PROCESSOR_INPUT_VIEW_DESC d{}; d.ViewDimension = D3D11_VPIV_DIMENSION_TEXTURE2D; P<ID3D11VideoProcessorInputView> v; if (vistas.size() > 8) vistas.clear();
        if (SUCCEEDED(vdev->CreateVideoProcessorInputView(t, venum, &d, v.out()))) { vistas.push_back({ t, v }); return vistas.back().second; }
        if (!copia) { D3D11_TEXTURE2D_DESC k; t->GetDesc(&k); k.BindFlags = D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE; k.MiscFlags = 0; k.CPUAccessFlags = 0; k.Usage = D3D11_USAGE_DEFAULT; if (FAILED(dev->CreateTexture2D(&k, nullptr, copia.out()))) return nullptr; }
        ctx->CopyResource(copia, t); for (auto& x : vistas) if (x.first == copia.p) return x.second; if (FAILED(vdev->CreateVideoProcessorInputView(copia, venum, &d, v.out()))) return nullptr; vistas.push_back({ copia.p, v }); return vistas.back().second;
    }

    // ---- de onde vem a imagem
    bool abrirTela() {
#if defined(REI_TESTE_ALVO) && !defined(REI_TESTE_MONITOR)
        if (!fonte) return falha("teste: o monitor nao e gravado", E_FAIL);
#endif
        P<IDXGIOutput1> o; if (!saida || FAILED(saida.como(o))) return false; HRESULT hr = o->DuplicateOutput(dev, dup.out()); segura = false; if (FAILED(hr)) { dup.solta(); logf("duplicacao de tela recusada (0x%08lX)", (unsigned long)hr); return false; } return true;
    }
    bool abrirJanela() {
        API(L"combase.dll", RoGetActivationFactory); API(L"combase.dll", WindowsCreateStringReference); auto cria = api<HRESULT(WINAPI*)(IDXGIDevice*, IInspectable**)>(L"d3d11.dll", "CreateDirect3D11DeviceFromDXGIDevice"); if (!pRoGetActivationFactory || !pWindowsCreateStringReference || !cria) return falha("Windows sem captura de janela", E_NOTIMPL);
        auto fabrica = [&](const wchar_t* c, REFIID iid, void** p) { HSTRING_HEADER hh; HSTRING h; HRESULT hr = pWindowsCreateStringReference(c, (UINT32)wcslen(c), &hh, &h); return FAILED(hr) ? hr : pRoGetActivationFactory(h, iid, p); };
#if defined(REI_TESTE_ALVO) && !defined(REI_TESTE_MONITOR)
        if (!fonte) return falha("teste: o monitor nao e gravado", E_FAIL);
#endif
        P<IGraphicsCaptureItemInterop> io; P<WGC::IGraphicsCaptureItem> item; P<WGC::IDirect3D11CaptureFramePoolStatics2> fp; P<IDXGIDevice> dx; P<IInspectable> insp; HRESULT hr;
        if (FAILED(hr = fabrica(RuntimeClass_Windows_Graphics_Capture_GraphicsCaptureItem, __uuidof(IGraphicsCaptureItemInterop), io.outv())) || FAILED(hr = (fonte ? io->CreateForWindow(fonte, __uuidof(WGC::IGraphicsCaptureItem), item.outv()) : io->CreateForMonitor(mon, __uuidof(WGC::IGraphicsCaptureItem), item.outv())))) return falha("captura da janela", hr);
        if (FAILED(hr = fabrica(RuntimeClass_Windows_Graphics_Capture_Direct3D11CaptureFramePool, __uuidof(WGC::IDirect3D11CaptureFramePoolStatics2), fp.outv()))) return falha("captura de janela pede Windows 10 1903", hr);
        if (!wdev && (FAILED(hr = dev.como(dx)) || FAILED(hr = cria(dx, insp.out())) || FAILED(hr = insp.como(wdev)))) return falha("captura: aparelho", hr);
        if (FAILED(hr = item->get_Size(&tamPiscina)) || FAILED(hr = fp->CreateFreeThreaded(wdev, ABI::Windows::Graphics::DirectX::DirectXPixelFormat_B8G8R8A8UIntNormalized, 2, tamPiscina, piscina.out())) || FAILED(hr = piscina->CreateCaptureSession(item, sessao.out()))) return falha("captura: sessao", hr);
        P<WGC::IGraphicsCaptureSession3> s3; if (SUCCEEDED(sessao.como(s3))) s3->put_IsBorderRequired(FALSE); // sem a moldura amarela, onde o Windows deixa
        Sessao5* s5 = nullptr; if (SUCCEEDED(sessao->QueryInterface(IID_Sessao5, (void**)&s5))) { s5->put_MinUpdateInterval(PASSO - 20000); s5->Release(); } // nao copia mais quadros do que o video usa
        return SUCCEEDED(hr = sessao->StartCapture()) ? true : falha("captura: inicio", hr);
    }
    template<class T> static void fechar(P<T>& x) { P<ABI::Windows::Foundation::IClosable> c; if (x && SUCCEEDED(x.como(c))) c->Close(); x.solta(); }
    void fecharFonte() { if (dup && segura) dup->ReleaseFrame(); segura = false; dup.solta(); fechar(sessao); fechar(piscina); vistas.clear(); copia.solta(); }

    // o ponteiro do mouse em RGBA; o tipo "inverte a tela" vira branco com o que der
    void formaPonteiro() {
        pNovo = false; vpont.solta(); pont.solta(); UINT w = pInfo.Width, h = pInfo.Height, k = pInfo.Pitch; bool mono = pInfo.Type == DXGI_OUTDUPL_POINTER_SHAPE_TYPE_MONOCHROME; if (mono) h /= 2; if (!w || !h || w > 512 || h > 512) return; std::vector<UINT32> c(w * h);
        for (UINT y = 0; y < h; y++) for (UINT x = 0; x < w; x++) {
            if (mono) { BYTE b = (BYTE)(0x80 >> (x & 7)); bool a = pForma[y * k + x / 8] & b, o = pForma[(y + h) * k + x / 8] & b; c[y * w + x] = !a ? (o ? 0xFFFFFFFF : 0xFF000000) : o ? 0xFFFFFFFF : 0; }
            else { UINT32 v; memcpy(&v, &pForma[y * k + x * 4], 4); if (pInfo.Type == DXGI_OUTDUPL_POINTER_SHAPE_TYPE_MASKED_COLOR) v = (v >> 24) ? ((v & 0xFFFFFF) ? 0xFFFFFFFF : 0) : v | 0xFF000000; c[y * w + x] = v; }
        }
        D3D11_TEXTURE2D_DESC d{}; d.Width = w; d.Height = h; d.MipLevels = d.ArraySize = d.SampleDesc.Count = 1; d.Format = DXGI_FORMAT_B8G8R8A8_UNORM; d.BindFlags = D3D11_BIND_RENDER_TARGET | D3D11_BIND_SHADER_RESOURCE; D3D11_SUBRESOURCE_DATA s{ c.data(), w * 4, 0 }; if (FAILED(dev->CreateTexture2D(&d, &s, pont.out()))) return; pW = w; pH = h;
    }
    // 1 = imagem nova, 0 = nada novo ainda, -1 = a fonte caiu (troca de resolucao, tela cheia, jogo fechando)
    int pegar(P<ID3D11Texture2D>& t, UINT& w, UINT& h) {
        if (dup) {
            // segurar o quadro ate a hora do proximo poupa a placa: enquanto ele esta na mao, o Windows nao faz copias que ninguem vai usar
            if (segura) { dup->ReleaseFrame(); segura = false; } DXGI_OUTDUPL_FRAME_INFO fi{}; P<IDXGIResource> r; HRESULT hr = dup->AcquireNextFrame(0, &fi, r.out()); if (hr == DXGI_ERROR_WAIT_TIMEOUT) return 0; if (FAILED(hr)) return -1; segura = true;
            if (fi.LastMouseUpdateTime.QuadPart) { pVe = fi.PointerPosition.Visible; pPos = fi.PointerPosition.Position; } if (fi.PointerShapeBufferSize) { pForma.resize(fi.PointerShapeBufferSize); UINT k; if (SUCCEEDED(dup->GetFramePointerShape((UINT)pForma.size(), pForma.data(), &k, &pInfo))) pNovo = true; }
            if (!fi.LastPresentTime.QuadPart) return 0; /* o primeiro quadro vem sem imagem nova: e o que estava na tela antes */ if (FAILED(r.como(t))) return -1; D3D11_TEXTURE2D_DESC d; t->GetDesc(&d); w = d.Width; h = d.Height; return 1;
        }
        if (!piscina) return -1; P<WGC::IDirect3D11CaptureFrame> f, u; while (SUCCEEDED(piscina->TryGetNextFrame(u.out())) && u) { fechar(f); f = std::move(u); } if (!f) return 0;
        ABI::Windows::Graphics::SizeInt32 s{}; f->get_ContentSize(&s); P<WD3D::IDirect3DSurface> sup; P<AcessoDxgi> ac; if (FAILED(f->get_Surface(sup.out())) || FAILED(sup->QueryInterface(IID_AcessoDxgi, ac.outv())) || FAILED(ac->GetInterface(__uuidof(ID3D11Texture2D), t.outv()))) return -1;
        quadroJanela = std::move(f); if (s.Width != tamPiscina.Width || s.Height != tamPiscina.Height) { tamPiscina = s; if (s.Width > 0 && s.Height > 0) piscina->Recreate(wdev, ABI::Windows::Graphics::DirectX::DirectXPixelFormat_B8G8R8A8UIntNormalized, 2, s); fechar(quadroJanela); return 0; }
        D3D11_TEXTURE2D_DESC d; t->GetDesc(&d); w = d.Width; h = d.Height; return 1;
    }
    P<WGC::IDirect3D11CaptureFrame> quadroJanela;

    bool entregar(ID3D11Texture2D* t, UINT w, UINT h, LONGLONG quando) {
        if (!mft && !preparar(w, h)) return false; if ((w != inW || h != inH) && !redutor(w, h)) return false; if (!avisos()) return false;
        Vaga* v = pedidos > 0 ? livre() : nullptr; if (!v) { perdidos++; return true; } // a placa nao deu conta deste quadro: pula, sem atrasar o jogo
        ID3D11VideoProcessorInputView* i = vista(t); if (!i) return falha("imagem que a placa nao le", E_FAIL); D3D11_VIDEO_PROCESSOR_STREAM s[2]{}; s[0].Enable = TRUE; s[0].pInputSurface = i; UINT n = 1;
        if (dup && pMistura && pVe && giro <= DXGI_MODE_ROTATION_IDENTITY) {
            if (pNovo) formaPonteiro(); if (pont && !vpont) { D3D11_VIDEO_PROCESSOR_INPUT_VIEW_DESC d{}; d.ViewDimension = D3D11_VPIV_DIMENSION_TEXTURE2D; vdev->CreateVideoProcessorInputView(pont, venum, &d, vpont.out()); }
            LONG x0 = std::max(0L, pPos.x), y0 = std::max(0L, pPos.y), x1 = std::min((LONG)w, pPos.x + (LONG)pW), y1 = std::min((LONG)h, pPos.y + (LONG)pH);
            if (vpont && x1 > x0 && y1 > y0) { double e = (double)(area.right - area.left) / w; RECT o{ x0 - pPos.x, y0 - pPos.y, x1 - pPos.x, y1 - pPos.y }, d{ area.left + (LONG)(x0 * e), area.top + (LONG)(y0 * e), area.left + (LONG)std::ceil(x1 * e), area.top + (LONG)std::ceil(y1 * e) };
                vctx->VideoProcessorSetStreamSourceRect(vproc, 1, TRUE, &o); vctx->VideoProcessorSetStreamDestRect(vproc, 1, TRUE, &d); vctx->VideoProcessorSetStreamAlpha(vproc, 1, TRUE, 1.f); s[1].Enable = TRUE; s[1].pInputSurface = vpont; n = 2; }
        }
        HRESULT hr = vctx->VideoProcessorBlt(vproc, v->v, 0, n, s); if (FAILED(hr)) return falha("reducao da imagem", hr); v->s->SetSampleTime(quando); v->s->SetSampleDuration(PASSO); if (ultChave < 0 || quando - ultChave >= 20000000) { P<ICodecAPI> c; if (ultChave >= 0 && SUCCEEDED(mft.como(c))) poe(c, CODECAPI_AVEncVideoForceKeyFrame, 1); ultChave = quando; } pedidos--; hr = mft->ProcessInput(0, v->s, 0); if (FAILED(hr)) return falha("codificador recusou o quadro", hr); return true;
    }

    // ---- som
    struct Pronto : IActivateAudioInterfaceCompletionHandler, IAgileObject { // o Windows so entrega o som de um programa por aviso
        LONG n = 1; HANDLE e = CreateEventW(nullptr, TRUE, FALSE, nullptr); ~Pronto() { CloseHandle(e); }
        HRESULT STDMETHODCALLTYPE QueryInterface(REFIID i, void** p) override { if (i == __uuidof(IUnknown) || i == __uuidof(IActivateAudioInterfaceCompletionHandler)) *p = static_cast<IActivateAudioInterfaceCompletionHandler*>(this); else if (i == __uuidof(IAgileObject)) *p = static_cast<IAgileObject*>(this); else { *p = nullptr; return E_NOINTERFACE; } AddRef(); return S_OK; }
        ULONG STDMETHODCALLTYPE AddRef() override { return InterlockedIncrement(&n); } ULONG STDMETHODCALLTYPE Release() override { ULONG k = InterlockedDecrement(&n); if (!k) delete this; return k; }
        HRESULT STDMETHODCALLTYPE ActivateCompleted(IActivateAudioInterfaceAsyncOperation*) override { SetEvent(e); return S_OK; }
    };
    HRESULT somDoJogo(P<IAudioClient>& c) {
        struct { int tipo; DWORD pid; int modo; } a{ 1, pid, 0 }; PROPVARIANT v{}; v.vt = VT_BLOB; v.blob.cbSize = sizeof a; v.blob.pBlobData = (BYTE*)&a; // AUDIOCLIENT_ACTIVATION_PARAMS: so este programa e os filhos dele
        auto ativa = api<HRESULT(WINAPI*)(LPCWSTR, REFIID, PROPVARIANT*, IActivateAudioInterfaceCompletionHandler*, IActivateAudioInterfaceAsyncOperation**)>(L"mmdevapi.dll", "ActivateAudioInterfaceAsync"); if (!ativa) return E_NOTIMPL;
        P<Pronto> p; p.p = new Pronto; P<IActivateAudioInterfaceAsyncOperation> op; HRESULT hr = ativa(L"VAD\\Process_Loopback", __uuidof(IAudioClient), &v, p, op.out()); if (FAILED(hr)) return hr; if (WaitForSingleObject(p->e, 5000) != WAIT_OBJECT_0) return E_FAIL;
        P<IUnknown> u; HRESULT r = E_FAIL; if (FAILED(hr = op->GetActivateResult(&r, u.out())) || FAILED(hr = r)) return hr; return u.como(c);
    }
    static HRESULT somDoPc(P<IAudioClient>& c) { P<IMMDeviceEnumerator> e; P<IMMDevice> d; HRESULT hr = CoCreateInstance(__uuidof(MMDeviceEnumerator), nullptr, CLSCTX_ALL, __uuidof(IMMDeviceEnumerator), e.outv()); if (FAILED(hr) || FAILED(hr = e->GetDefaultAudioEndpoint(eRender, eConsole, d.out()))) return hr; return d->Activate(__uuidof(IAudioClient), CLSCTX_ALL, nullptr, c.outv()); }
    void linhaSom() {
        CoInitializeEx(nullptr, COINIT_MULTITHREADED); WAVEFORMATEX w{ WAVE_FORMAT_PCM, 2, 48000, 192000, 4, 16, 0 }; bool soJogo = g_cfg.som == 1; const DWORD F = AUDCLNT_STREAMFLAGS_LOOPBACK | AUDCLNT_STREAMFLAGS_AUTOCONVERTPCM | AUDCLNT_STREAMFLAGS_SRC_DEFAULT_QUALITY; HRESULT ant = S_OK;
        while (!fim) {
            P<IAudioClient> c; P<IAudioCaptureClient> k; HRESULT hr = soJogo ? somDoJogo(c) : somDoPc(c); if (SUCCEEDED(hr)) hr = c->Initialize(AUDCLNT_SHAREMODE_SHARED, F, 2000000, 0, &w, nullptr); if (SUCCEEDED(hr)) hr = c->GetService(__uuidof(IAudioCaptureClient), k.outv()); if (SUCCEEDED(hr)) hr = c->Start();
            if (FAILED(hr)) { if (hr != ant) logf("som %s nao abriu (0x%08lX)", soJogo ? "do jogo" : "do PC", (unsigned long)hr); ant = hr; if (soJogo) { soJogo = false; continue; } for (int i = 0; i < 20 && !fim; i++) Sleep(100); continue; } // Windows 10 nao separa o som por programa: grava o que toca no PC
            logf("som: %s", soJogo ? "so o do jogo" : "tudo o que toca no PC"); ant = S_OK;
            while (!fim) {
                Sleep(40); UINT32 n = 0; while (SUCCEEDED(hr = k->GetNextPacketSize(&n)) && n) { BYTE* b; DWORD f = 0; UINT64 q = 0; UINT32 m = 0; if (FAILED(hr = k->GetBuffer(&b, &m, &f, nullptr, &q))) break; if (!parado && zero) fita.porSom(f & AUDCLNT_BUFFERFLAGS_SILENT ? nullptr : (short*)b, m, tempo(q && !(f & AUDCLNT_BUFFERFLAGS_TIMESTAMP_ERROR) ? (LONGLONG)q : agora())); k->ReleaseBuffer(m); }
                if (FAILED(hr)) break; // trocou o fone ou a saida de som: abre de novo
            }
            c->Stop();
        }
        CoUninitialize();
    }

    // ---- video: uma volta por quadro, 60 por segundo
    void linhaVideo() {
        CoInitializeEx(nullptr, COINIT_MULTITHREADED); API(L"mfplat.dll", MFStartup); API(L"mfplat.dll", MFShutdown); bool mf = pMFStartup && SUCCEEDED(pMFStartup(MF_VERSION, MFSTARTUP_LITE)); if (!mf) falha("Windows sem os recursos de midia (edicao N)", E_NOTIMPL);
        SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_ABOVE_NORMAL); HANDLE rel = CreateWaitableTimerExW(nullptr, nullptr, 2 /* alta resolucao */, TIMER_ALL_ACCESS); if (!rel) rel = CreateWaitableTimerExW(nullptr, nullptr, 0, TIMER_ALL_ACCESS);
        auto dorme = [&](LONGLONG t) { LARGE_INTEGER q; q.QuadPart = -t; if (t > 0 && SetWaitableTimer(rel, &q, 0, nullptr, nullptr, FALSE)) WaitForSingleObject(rel, 200); };
        POINT z{}; mon = tela ? MonitorFromPoint(z, MONITOR_DEFAULTTOPRIMARY) : MonitorFromWindow(alvo, MONITOR_DEFAULTTONEAREST); fonte = escolher(); auto cheia = [&] { return !fonte || cobre_tela(fonte); };
        if (mf && aparelho(mon)) {
            LONGLONG prox = agora(), ultimo = -1, caiu = 0; bool inteira = cheia(), abriu = false, trocou = !SEM_MOLDURA(); int quedas = 0, vieram = 0; LONGLONG aberto = 0;
            while (!fim) {
                if (!tela && frente() != alvo) { pausa(true); if (abriu) { fecharFonte(); abriu = false; } dorme(300000); prox = agora(); continue; } pausa(false); // fora do jogo nada e gravado, nem por um quadro
                if (HWND q = escolher(); q != fonte) { fecharFonte(); abriu = false; fonte = q; }
                if (!abriu) { bool t = cheia(); if (t != inteira) { quedas = 0; trocou = !SEM_MOLDURA(); } inteira = t; if (inteira && quedas >= 4) { trocou = !trocou; quedas = 0; }
                    abriu = (inteira && trocou && abrirTela()) || abrirJanela() || (inteira && !trocou && abrirTela()); aberto = agora(); vieram = 0; if (!abriu) { if (!caiu) caiu = agora(); if (!tela && agora() - caiu > 100000000) break; dorme(5000000); continue; } }
                LONGLONG t = agora(); if (t < prox) { dorme(prox - t); t = agora(); } prox += PASSO; if (t - prox > 1000000) prox = t + PASSO;
                P<ID3D11Texture2D> im; UINT w = 0, h = 0; int r = 0; for (int i = 0; i < 6 && !(r = pegar(im, w, h)); i++) dorme(15000); // jogo a 60 FPS: espera o quadro dele ate 9 ms
                if (r < 0) { fecharFonte(); abriu = false; quedas++; if (!caiu) caiu = t; if (!tela && t - caiu > 100000000) { falha("a imagem do jogo parou de chegar", E_FAIL); break; } dorme(2000000); continue; }
                if (r > 0) vieram++; else if (fonte && inteira && !trocou && !dup && vieram < 10 && t - aberto > 30000000) { trocou = true; fecharFonte(); abriu = false; continue; } // tela cheia exclusiva de verdade: a captura da janela nao recebe nada
                if (r > 0 && (tela || frente() == alvo)) {
                    caiu = 0; if (feitos > 600) quedas = 0; if (!zero) zero = t; LONGLONG q = (tempo(t) + PASSO / 2) / PASSO; if (q <= ultimo) q = ultimo + 1; if (q * PASSO - tempo(t) < 2 * PASSO) { ultimo = q; if (!entregar(im, w, h, q * PASSO)) break; if (!pronto) { pronto = true; erro.clear(); } }
                }
                fechar(quadroJanela); if (mft && !avisos()) break;
            }
        }
        fecharFonte(); if (mft) { mft->ProcessMessage(MFT_MESSAGE_NOTIFY_END_OF_STREAM, 0); mft->ProcessMessage(MFT_MESSAGE_COMMAND_FLUSH, 0); P<IMFShutdown> s; if (SUCCEEDED(mft.como(s))) s->Shutdown(); } CloseHandle(rel); acabou = true; if (janela) PostMessageW(janela, WM_APP, 0, 0);
    }
    std::atomic<bool> acabou{ false }; HWND janela = nullptr;
    void pausa(bool sim) { if (sim == parado) return; // so a linha do video chama: quem para de gravar e quem marca a hora
        if (sim) { pausouEm = agora(); parado = true; } else { if (zero) zero = zero + (agora() - pausouEm); parado = false; } }
};

// ---------------------------------------------------------------- salvar: monta o MP4 sem recomprimir o video
static std::wstring nome_limpo(std::wstring s) { std::wstring r; for (wchar_t c : s) if (c >= 32 && !wcschr(L"\\/:*?\"<>|", c) && c != 0xAE && c != 0x2122) r += c; r = apara(r.substr(0, 40)); while (!r.empty() && r.back() == L'.') r.pop_back(); return r.empty() ? L"Clipe" : r; }
// o Windows escreve o indice do video no fim do arquivo. Com ele na frente, o Discord e o navegador comecam a tocar sem baixar tudo.
// So muda a ordem: o indice vai para antes dos dados e as posicoes que ele guarda andam o tamanho dele
static bool indice_na_frente(const std::wstring& de, const std::wstring& para) {
    FILE* f = _wfopen(de.c_str(), L"rb"); if (!f) return false; auto n32 = [](const BYTE* p) { return (UINT32)p[0] << 24 | p[1] << 16 | p[2] << 8 | p[3]; }; LONGLONG pos = 0, dados = 0, fimDados = 0, ind = 0, indTam = 0; BYTE c[16]; _fseeki64(f, 0, SEEK_END); LONGLONG tudo = _ftelli64(f);
    while (pos + 8 <= tudo) { _fseeki64(f, pos, SEEK_SET); if (fread(c, 1, 16, f) < 8) break; LONGLONG t = n32(c); if (t == 1) t = (LONGLONG)n32(c + 8) << 32 | n32(c + 12); if (t == 0) t = tudo - pos; if (t < 8) break; if (!memcmp(c + 4, "mdat", 4)) { dados = pos; fimDados = pos + t; } if (!memcmp(c + 4, "moov", 4)) { ind = pos; indTam = t; } pos += t; }
    if (!dados || ind < fimDados || indTam > 50000000 || pos != tudo) { fclose(f); return false; } // formato inesperado: fica como o Windows escreveu
    std::vector<BYTE> m((size_t)indTam); _fseeki64(f, ind, SEEK_SET); bool ok = fread(m.data(), 1, m.size(), f) == m.size() && tudo + indTam < 0xFFFFFFFFll;
    auto anda = [&](auto&& eu, size_t a, size_t b) -> void { while (a + 8 <= b) { size_t t = n32(&m[a]); if (t < 8 || a + t > b) { ok = false; return; } if (!memcmp(&m[a + 4], "trak", 4) || !memcmp(&m[a + 4], "mdia", 4) || !memcmp(&m[a + 4], "minf", 4) || !memcmp(&m[a + 4], "stbl", 4)) eu(eu, a + 8, a + t);
        if (!memcmp(&m[a + 4], "stco", 4)) { UINT32 k = n32(&m[a + 12]); if (16 + (size_t)k * 4 > t) ok = false; else for (UINT32 i = 0; i < k; i++) { BYTE* p = &m[a + 16 + i * 4]; UINT32 v = n32(p) + (UINT32)indTam; p[0] = v >> 24; p[1] = v >> 16; p[2] = v >> 8; p[3] = v; } } else if (!memcmp(&m[a + 4], "co64", 4)) ok = false; a += t; } };
    anda(anda, 8, m.size()); FILE* o = ok ? _wfopen(para.c_str(), L"wb") : nullptr; std::vector<BYTE> b(1 << 20); auto passa = [&](LONGLONG a, LONGLONG z) { _fseeki64(f, a, SEEK_SET); while (ok && a < z) { size_t n = (size_t)std::min<LONGLONG>(b.size(), z - a); ok = fread(b.data(), 1, n, f) == n && fwrite(b.data(), 1, n, o) == n; a += n; } };
    if (o) { passa(0, dados); ok = ok && fwrite(m.data(), 1, m.size(), o) == m.size(); passa(dados, ind); passa(ind + indTam, tudo); ok = fclose(o) == 0 && ok; } else ok = false; fclose(f); if (ok) DeleteFileW(de.c_str()); else if (o) DeleteFileW(para.c_str()); return ok;
}
// na tela toda, o video leva o nome do jogo se ele esta na frente na hora de salvar
static std::wstring titulo_agora(Gravador& g) { if (!g.tela) return g.titulo; HWND f = frente(); DWORD p; std::wstring e; wchar_t t[256] = L""; if (f && e_jogo(f, p, e)) InternalGetWindowText(f, t, 256); return *t ? t : L"Tela"; }
static bool salvar(Gravador& g, std::wstring& saiu) {
    ULONGLONG comeco = GetTickCount64(); std::vector<std::shared_ptr<Quadro>> v; std::vector<short> som; std::vector<BYTE> cab; UINT w = g.outW, h = g.outH; std::shared_ptr<Disco> dv, ds; std::vector<Trecho> tr; LONGLONG t0, dur, a0; bool temSom;
    { std::lock_guard<std::mutex> l(g.fita.m); auto& f = g.fita.v; size_t i = 0; while (i < f.size() && !f[i]->chave) i++; v.assign(f.begin() + i, f.end()); cab = g.fita.cabeca; if (v.size() < 30) return false; temSom = g.fita.temSom; dv = g.fita.disco; ds = g.fita.somDisco;
      t0 = v.front()->t; LONGLONG ate = v.back()->t + Gravador::PASSO; if (g.tela && !g.parado) ate = std::max(ate, std::min(g.tempo(agora()), ate + g.fita.limite)); /* tela parada nao gera quadro: o ultimo vale ate agora */ dur = ate - t0;
      LONGLONG a = a0 = t0 * 48 / 10000, b = ate * 48 / 10000, cap = (LONGLONG)g.fita.som.size() / 2; if (ds) tr.assign(g.fita.trechos.begin(), g.fita.trechos.end()); else if (temSom && cap) { som.resize((size_t)(b - a) * 2); for (LONGLONG k = a; k < b; k++) if (k < g.fita.somFim && k >= g.fita.somFim - cap && k >= 0) { som[(k - a) * 2] = g.fita.som[(k % cap) * 2]; som[(k - a) * 2 + 1] = g.fita.som[(k % cap) * 2 + 1]; } } }
    const bool longo = dv != nullptr; const size_t nSom = temSom && (ds || !som.empty()) ? (size_t)(dur * 48 / 10000) : 0; Disco::Leitor lv, ls; std::vector<BYTE> bq; std::vector<short> bs; size_t it = 0;
    auto quadro = [&](Quadro& q) -> const BYTE* { if (q.pos < 0) return q.b.data(); bq.resize(q.n); return dv->ler(lv, (ULONGLONG)q.pos, bq.data(), q.n) ? bq.data() : nullptr; };
    auto pedaco = [&](size_t de, size_t n) -> const short* { // som: o que nao foi guardado e silencio
        if (!ds) { if ((de + n) * 2 <= som.size()) return &som[de * 2]; bs.assign(n * 2, 0); if (de * 2 < som.size()) memcpy(bs.data(), &som[de * 2], (som.size() - de * 2) * 2); return bs.data(); }
        bs.assign(n * 2, 0); LONGLONG a = a0 + (LONGLONG)de, b = a + (LONGLONG)n; while (it < tr.size() && tr[it].de + tr[it].n <= a) it++; for (size_t i = it; i < tr.size() && tr[i].de < b; i++) { LONGLONG x = std::max(a, tr[i].de), y = std::min(b, tr[i].de + tr[i].n); if (y > x) ds->ler(ls, (ULONGLONG)(tr[i].pos + (x - tr[i].de) * 4), &bs[(size_t)(x - a) * 2], (size_t)(y - x) * 4); } return bs.data(); };
    API(L"mfplat.dll", MFCreateAttributes); API(L"mfplat.dll", MFCreateMediaType); API(L"mfplat.dll", MFCreateSample); API(L"mfplat.dll", MFCreateMemoryBuffer); API(L"mfreadwrite.dll", MFCreateSinkWriterFromURL); if (!pMFCreateSinkWriterFromURL) { logf("sem gravador de MP4"); return false; }
    SHCreateDirectoryExW(nullptr, g_cfg.pasta.c_str(), nullptr); SYSTEMTIME t; GetLocalTime(&t); wchar_t hora[64]; swprintf(hora, 64, L" %04d-%02d-%02d %02dh%02dm%02d", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond); std::wstring arq = g_cfg.pasta + L"\\" + nome_limpo(titulo_agora(g)) + hora + L".mp4", tmp = arq + L".parcial";
    P<IMFAttributes> a; pMFCreateAttributes(a.out(), 4); a->SetUINT32(MF_SINK_WRITER_DISABLE_THROTTLING, longo ? FALSE : TRUE); /* video longo: a escrita espera o disco, senao ele inteiro ficaria na memoria */ a->SetGUID(MF_TRANSCODE_CONTAINERTYPE, MFTranscodeContainerType_MPEG4);
    P<IMFSinkWriter> sw; HRESULT hr = pMFCreateSinkWriterFromURL(tmp.c_str(), nullptr, a, sw.out()); if (FAILED(hr)) { logf("nao criou o arquivo em %s (0x%08lX)", estreita(g_cfg.pasta).c_str(), (unsigned long)hr); return false; }
    unsigned long long bytes = 0; for (auto& q : v) bytes += q->n; DWORD iv = 0, is = 0; P<IMFMediaType> tv; pMFCreateMediaType(tv.out()); tv->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Video); tv->SetGUID(MF_MT_SUBTYPE, MFVideoFormat_H264); tv->SetUINT32(MF_MT_AVG_BITRATE, (UINT32)(bytes * 80000000.0 / dur));
    tv->SetUINT64(MF_MT_FRAME_SIZE, (UINT64)w << 32 | h); tv->SetUINT64(MF_MT_FRAME_RATE, (UINT64)Gravador::FPS << 32 | 1); tv->SetUINT64(MF_MT_PIXEL_ASPECT_RATIO, 1ull << 32 | 1); tv->SetUINT32(MF_MT_INTERLACE_MODE, MFVideoInterlace_Progressive); if (!cab.empty()) tv->SetBlob(MF_MT_MPEG_SEQUENCE_HEADER, cab.data(), (UINT32)cab.size());
    hr = sw->AddStream(tv, &iv); if (SUCCEEDED(hr)) hr = sw->SetInputMediaType(iv, tv, nullptr); bool comSom = false;
    if (SUCCEEDED(hr) && nSom) {
        P<IMFMediaType> ta, tp; pMFCreateMediaType(ta.out()); pMFCreateMediaType(tp.out()); for (IMFMediaType* x : { ta.p, tp.p }) { x->SetGUID(MF_MT_MAJOR_TYPE, MFMediaType_Audio); x->SetUINT32(MF_MT_AUDIO_SAMPLES_PER_SECOND, 48000); x->SetUINT32(MF_MT_AUDIO_NUM_CHANNELS, 2); x->SetUINT32(MF_MT_AUDIO_BITS_PER_SAMPLE, 16); }
        ta->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_AAC); ta->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, 20000); tp->SetGUID(MF_MT_SUBTYPE, MFAudioFormat_PCM); tp->SetUINT32(MF_MT_AUDIO_BLOCK_ALIGNMENT, 4); tp->SetUINT32(MF_MT_AUDIO_AVG_BYTES_PER_SECOND, 192000); tp->SetUINT32(MF_MT_ALL_SAMPLES_INDEPENDENT, TRUE);
        HRESULT h2 = sw->AddStream(ta, &is); if (SUCCEEDED(h2)) h2 = sw->SetInputMediaType(is, tp, nullptr); comSom = SUCCEEDED(h2); if (!comSom) logf("som ficou de fora (0x%08lX)", (unsigned long)h2);
    }
    auto poe = [&](DWORD i, const void* p, size_t n, LONGLONG em, LONGLONG d, bool chave) { P<IMFSample> s; P<IMFMediaBuffer> b; BYTE* q; HRESULT r; if (FAILED(r = pMFCreateSample(s.out())) || FAILED(r = pMFCreateMemoryBuffer((DWORD)n, b.out())) || FAILED(r = b->Lock(&q, nullptr, nullptr))) return r; memcpy(q, p, n); b->Unlock(); b->SetCurrentLength((DWORD)n); s->AddBuffer(b); s->SetSampleTime(em); s->SetSampleDuration(d); if (chave) s->SetUINT32(MFSampleExtension_CleanPoint, 1); return sw->WriteSample(i, s); };
    if (SUCCEEDED(hr)) hr = sw->BeginWriting(); size_t ps = 0; const size_t BL = 4800; // som em pedacos de 100 ms, intercalado com o video
    auto somAte = [&](LONGLONG em) { while (comSom && SUCCEEDED(hr) && ps < nSom && (LONGLONG)ps * 10000 / 48 <= em) { size_t n = std::min(BL, nSom - ps); hr = poe(is, pedaco(ps, n), n * 4, (LONGLONG)ps * 10000 / 48, (LONGLONG)n * 10000 / 48, false); ps += n; } };
    for (size_t i = 0; SUCCEEDED(hr) && i < v.size(); i++) { LONGLONG em = v[i]->t - t0, d = (i + 1 < v.size() ? v[i + 1]->t - t0 : dur) - em; somAte(em); if (FAILED(hr)) break; const BYTE* q = quadro(*v[i]); if (!q) { hr = HRESULT_FROM_WIN32(ERROR_READ_FAULT); break; } hr = poe(iv, q, v[i]->n, em, d, v[i]->chave); v[i].reset(); } if (SUCCEEDED(hr)) somAte(dur);
    size_t quadros = v.size(); if (SUCCEEDED(hr)) hr = sw->Finalize(); sw.solta(); // video grande: o indice fica no fim, para nao escrever tudo duas vezes
    if (FAILED(hr) || ((bytes > 300000000 || !indice_na_frente(tmp, arq)) && !MoveFileExW(tmp.c_str(), arq.c_str(), MOVEFILE_REPLACE_EXISTING))) { logf("nao salvou o clipe (0x%08lX)", (unsigned long)hr); DeleteFileW(tmp.c_str()); return false; }
    logf("clipe salvo em %.1f s: %.1f s, %.1f MB, %zu quadros, som %s, faltaram %u de %u", (GetTickCount64() - comeco) / 1000.0, dur / 1e7, bytes / 1048576.0, quadros, comSom ? "sim" : "nao", (unsigned)g.perdidos, (unsigned)(g.feitos + g.perdidos)); saiu = arq; return true;
}
// aviso curto no fone: duas notas subindo = salvo, uma grave = nao deu. Nada aparece por cima do jogo
static void toque(bool ok, bool recebi = false) {
    static std::vector<BYTE> s, n, r1; auto faz = [](std::vector<BYTE>& o, std::vector<std::pair<double, double>> notas) { std::vector<short> a; for (auto& x : notas) { int k = (int)(x.second * 44100); for (int i = 0; i < k; i++) { double t = i / 44100.0, e = std::min(1.0, i / 300.0) * std::exp(-t * 14); a.push_back((short)(std::sin(6.283185 * x.first * t) * e * 5200)); } }
        DWORD d = (DWORD)a.size() * 2; WAVEFORMATEX w{ WAVE_FORMAT_PCM, 1, 44100, 88200, 2, 16, 0 }; auto p = [&](const void* q, size_t z) { o.insert(o.end(), (const BYTE*)q, (const BYTE*)q + z); }; DWORD r = d + 36, f = 16; p("RIFF", 4); p(&r, 4); p("WAVEfmt ", 8); p(&f, 4); p(&w, 16); p("data", 4); p(&d, 4); p(a.data(), d); };
    if (s.empty()) { faz(s, { { 880, .09 }, { 1318.5, .22 } }); faz(n, { { 220, .25 } }); faz(r1, { { 880, .12 } }); } API(L"winmm.dll", PlaySoundW); if (pPlaySoundW) pPlaySoundW((LPCWSTR)(recebi ? r1 : ok ? s : n).data(), nullptr, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
}

// ---------------------------------------------------------------- processo que grava
static Gravador* g_g; static std::atomic<bool> g_salvando{ false }; static ULONGLONG g_fora = 0; static HANDLE g_sai, g_muda, g_salva;
static void pedir_clipe() {
    if (g_salvando.exchange(true)) return; std::thread([] { SetThreadPriority(GetCurrentThread(), THREAD_PRIORITY_BELOW_NORMAL); CoInitializeEx(nullptr, COINIT_MULTITHREADED); if (g_g->fita.disco) toque(true, true); /* o video longo leva alguns segundos: avisa que a tecla valeu */ std::wstring a; bool ok = salvar(*g_g, a); toque(ok); CoUninitialize(); g_salvando = false; }).detach();
}
static void olhar_frente(HWND j) { if (g_g->tela) return; static bool era = true; bool nele = frente() == g_g->alvo; if (nele == era) return; era = nele; if (nele) { g_fora = 0; RegisterHotKey(j, 1, g_cfg.mod | MOD_NOREPEAT, g_cfg.tecla); } else { g_fora = GetTickCount64(); UnregisterHotKey(j, 1); } }
static HWND g_jan; static void CALLBACK mudou_frente(HWINEVENTHOOK, DWORD, HWND, LONG, LONG, DWORD, DWORD) { olhar_frente(g_jan); }
static int gravar(HWND alvo) {
    Gravador g; g_g = &g; g.alvo = alvo; g.tela = !alvo; if (!alvo) { g.exe = L"tela.exe"; g.titulo = L"Tela"; } else { if (!e_jogo(alvo, g.pid, g.exe)) return 1; wchar_t t[256] = L""; InternalGetWindowText(alvo, t, 256); g.titulo = *t ? t : g.exe.substr(0, g.exe.rfind(L'.')); }
    HANDLE proc = alvo ? OpenProcess(SYNCHRONIZE, FALSE, g.pid) : nullptr; g_jan = CreateWindowExW(0, L"STATIC", L"", 0, 0, 0, 0, 0, HWND_MESSAGE, nullptr, nullptr, nullptr); g.janela = g_jan; g.fita.limite = (LONGLONG)g_cfg.seg * 10000000; if (g_cfg.som && g_cfg.seg <= 120) g.fita.som.assign((size_t)(g_cfg.seg + 4) * 48000 * 2, 0);
    bool tecla = RegisterHotKey(g_jan, 1, g_cfg.mod | MOD_NOREPEAT, g_cfg.tecla); if (!tecla) logf("a tecla do clipe esta em uso por outro programa"); estado(tecla ? L"gravando|" + g.titulo : L"erro|tecla");
    std::thread video([&] { g.linhaVideo(); }), som; if (g_cfg.som) som = std::thread([&] { g.linhaSom(); }); HWINEVENTHOOK gancho = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, nullptr, mudou_frente, 0, 0, WINEVENT_OUTOFCONTEXT); SetTimer(g_jan, 1, 2000, nullptr);
    HANDLE h[4] = { g_sai, g_muda, g_salva, proc }; DWORD n = proc ? 4 : 3; bool roda = true;
    while (roda && !g.acabou) {
        DWORD r = MsgWaitForMultipleObjects(n, h, FALSE, INFINITE, QS_ALLINPUT); if (r == WAIT_OBJECT_0 || r == WAIT_OBJECT_0 + 1 || (proc && r == WAIT_OBJECT_0 + 3)) break; if (r == WAIT_OBJECT_0 + 2) pedir_clipe();
        MSG m; while (PeekMessageW(&m, nullptr, 0, 0, PM_REMOVE)) { if (m.message == WM_HOTKEY) pedir_clipe(); else if (m.message == WM_TIMER) { olhar_frente(g_jan); if (alvo && (!IsWindow(alvo) || (g_fora && GetTickCount64() - g_fora > 60000))) roda = false; } DispatchMessageW(&m); } // um minuto fora do jogo: solta a memoria
    }
    for (int i = 0; i < 6000 && g_salvando; i++) Sleep(50); g.fim = true; if (gancho) UnhookWinEvent(gancho); video.join(); if (som.joinable()) som.join();
    logf("parou: %u quadros, %u perdidos, %.0f MB na memoria%s%s", (unsigned)g.feitos, (unsigned)g.perdidos, g.fita.bytes / 1048576.0, g.erro.empty() ? "" : ", ", g.erro.c_str()); int cod = g.semEspaco ? 4 : !g.erro.empty() && !g.pronto ? 2 : 0; if (g.fita.disco) g.fita.disco->fechar(); if (g.fita.somDisco) g.fita.somDisco->fechar(); ExitProcess(cod); // sai de uma vez: o driver de video demora para se desmontar, e o Windows recolhe tudo
}

static int testar() {
    API(L"mfplat.dll", MFStartup); if (versao() < 17763) return 3; if (!pMFStartup || FAILED(pMFStartup(MF_VERSION, MFSTARTUP_LITE))) return 2;
    Gravador g; POINT z{}; return g.aparelho(MonitorFromPoint(z, MONITOR_DEFAULTTOPRIMARY)) && g.codificador(1280, 720, 8000000) ? 0 : 2;
}

int WINAPI wWinMain(HINSTANCE, HINSTANCE, LPWSTR linha, int) {
    if (auto dpi = api<BOOL(WINAPI*)(HANDLE)>(L"user32.dll", "SetProcessDpiAwarenessContext")) dpi((HANDLE)-4); std::wstring l = linha ? linha : L"";
    if (l == L"--testar") { CoInitializeEx(nullptr, COINIT_MULTITHREADED); ExitProcess(testar()); }
    g_sai = CreateEventW(nullptr, TRUE, FALSE, L"Local\\REI_Clipes_Sair" SUF); g_muda = CreateEventW(nullptr, TRUE, FALSE, L"Local\\REI_Clipes_Mudou" SUF); g_salva = CreateEventW(nullptr, FALSE, FALSE, L"Local\\REI_Clipes_Salvar" SUF); g_cfg.ler();
    if (l.rfind(L"--gravar ", 0) == 0) { CoInitializeEx(nullptr, COINIT_MULTITHREADED); return gravar((HWND)(ULONG_PTR)wcstoull(l.c_str() + 9, nullptr, 10)); }
    HANDLE um = CreateMutexW(nullptr, TRUE, L"Local\\REI_Clipes_Unico" SUF); if (!um || GetLastError() == ERROR_ALREADY_EXISTS) return 0; ResetEvent(g_sai); ResetEvent(g_muda); if (!g_cfg.ligado) return 0; estado(L"parado"); logf("replay ligado: ultimos %d s, %s", g_cfg.seg, g_cfg.tela ? "tela toda" : "so jogos");
    wchar_t eu[MAX_PATH]; GetModuleFileNameW(nullptr, eu, MAX_PATH); HWND visto = nullptr, ruim = nullptr; int falhas = 0; HANDLE h[2] = { g_sai, g_muda };
    SetPriorityClass(GetCurrentProcess(), BELOW_NORMAL_PRIORITY_CLASS); SetProcessWorkingSetSize(GetCurrentProcess(), (SIZE_T)-1, (SIZE_T)-1);
    for (;;) {
        DWORD r = WaitForMultipleObjects(2, h, FALSE, visto ? 2000 : 4000); if (r == WAIT_OBJECT_0) break; if (r == WAIT_OBJECT_0 + 1) { ResetEvent(g_muda); g_cfg.ler(); ruim = nullptr; falhas = 0; if (!g_cfg.ligado) break; }
        DWORD pid = 0; std::wstring exe; HWND w = nullptr; if (g_cfg.tela) { if (falhas > 2 || g_cfg.pausado()) continue; } else { w = frente(); if (!w || w == ruim || !e_jogo(w, pid, exe) || g_cfg.pausado()) { visto = nullptr; continue; } if (w != visto) { visto = w; continue; } visto = nullptr; } // duas olhadas seguidas na mesma janela: o jogo abriu mesmo
        std::wstring c = L"\"" + std::wstring(eu) + L"\" --gravar " + std::to_wstring((ULONG_PTR)w); STARTUPINFOW si{}; si.cb = sizeof si; PROCESS_INFORMATION pi{}; if (!CreateProcessW(eu, &c[0], nullptr, nullptr, FALSE, NORMAL_PRIORITY_CLASS, nullptr, nullptr, &si, &pi)) { ruim = w; continue; }
        CloseHandle(pi.hThread); WaitForSingleObject(pi.hProcess, INFINITE); DWORD cod = 0; GetExitCodeProcess(pi.hProcess, &cod); CloseHandle(pi.hProcess); if (cod) { ruim = w; falhas++; estado(cod == 4 ? L"erro|espaco" : L"erro|codificador"); } else { falhas = 0; estado(L"parado"); } // nao insiste na mesma janela que falhou
    }
    estado(L"desligado"); return 0;
}
