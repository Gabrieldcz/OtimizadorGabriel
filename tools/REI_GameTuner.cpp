// REI_GameTuner — residente leve (sem janela, ~0% CPU). Quando um jogo configurado abre:
//   * aplica prioridade e afinidade provadas em A/B (CS2: High + sem CPU 4 = nucleo das interrupcoes da GPU)
//   * fecha programas que comprovadamente pioram 1%/0,1% low (HWiNFO64) e os reabre quando o jogo fecha.
// Config: REI_GameTuner.ini (mesma pasta). Linha: exe;priority=high;affinity=0xFFEF;pause=HWiNFO64.exe;resume_task=REI_HWiNFO64_Monitor
// Log: C:\PC_Opt_Run\LOGS\REI_GameTuner.log
#include <windows.h>
#include <tlhelp32.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <string>
#include <vector>
#include <set>
#include <map>

struct Rule { std::wstring exe; DWORD prio = 0; DWORD_PTR aff = 0; std::vector<std::wstring> pause; std::wstring resumeTask; bool active = false; bool paused = false; };
static std::vector<Rule> g_rules;
static std::wstring g_log = L"C:\\PC_Opt_Run\\LOGS\\REI_GameTuner.log";

static void logf(const char* fmt, ...) {
    CreateDirectoryW(L"C:\\PC_Opt_Run\\LOGS", nullptr);
    WIN32_FILE_ATTRIBUTE_DATA fa; if (GetFileAttributesExW(g_log.c_str(), GetFileExInfoStandard, &fa) && fa.nFileSizeLow > 1024 * 1024) DeleteFileW(g_log.c_str());
    FILE* f = _wfopen(g_log.c_str(), L"a"); if (!f) return;
    SYSTEMTIME t; GetLocalTime(&t);
    fprintf(f, "%04d-%02d-%02d %02d:%02d:%02d ", t.wYear, t.wMonth, t.wDay, t.wHour, t.wMinute, t.wSecond);
    va_list ap; va_start(ap, fmt); vfprintf(f, fmt, ap); va_end(ap); fputc('\n', f); fclose(f);
}

static std::wstring trim(const std::wstring& s) { size_t a = s.find_first_not_of(L" \t\r\n"), b = s.find_last_not_of(L" \t\r\n"); return a == std::wstring::npos ? L"" : s.substr(a, b - a + 1); }
static std::string narrow(const std::wstring& w) { std::string s; for (wchar_t c : w) s += (c < 128 ? (char)c : '?'); return s; }

static void load_config() {
    wchar_t path[MAX_PATH]; GetModuleFileNameW(nullptr, path, MAX_PATH);
    std::wstring ini = path; ini = ini.substr(0, ini.find_last_of(L'\\') + 1) + L"REI_GameTuner.ini";
    FILE* f = _wfopen(ini.c_str(), L"r, ccs=UTF-8"); if (!f) { logf("ERRO: nao achei REI_GameTuner.ini"); return; }
    wchar_t line[1024];
    while (fgetws(line, 1024, f)) {
        std::wstring l = trim(line); if (l.empty() || l[0] == L'#') continue;
        Rule r; size_t p = 0; bool first = true;
        while (p <= l.size()) {
            size_t q = l.find(L';', p); std::wstring tok = trim(l.substr(p, q == std::wstring::npos ? std::wstring::npos : q - p));
            if (first) { r.exe = tok; first = false; }
            else if (tok.rfind(L"priority=", 0) == 0) { std::wstring v = tok.substr(9); r.prio = v == L"high" ? HIGH_PRIORITY_CLASS : v == L"abovenormal" ? ABOVE_NORMAL_PRIORITY_CLASS : v == L"normal" ? NORMAL_PRIORITY_CLASS : v == L"belownormal" ? BELOW_NORMAL_PRIORITY_CLASS : v == L"idle" ? IDLE_PRIORITY_CLASS : 0; }
            else if (tok.rfind(L"affinity=", 0) == 0) r.aff = (DWORD_PTR)wcstoull(tok.substr(9).c_str(), nullptr, 0);
            else if (tok.rfind(L"pause=", 0) == 0) { std::wstring v = tok.substr(6); size_t a = 0; while (a <= v.size()) { size_t b = v.find(L',', a); std::wstring x = trim(v.substr(a, b == std::wstring::npos ? std::wstring::npos : b - a)); if (!x.empty()) r.pause.push_back(x); if (b == std::wstring::npos) break; a = b + 1; } }
            else if (tok.rfind(L"resume_task=", 0) == 0) r.resumeTask = tok.substr(12);
            if (q == std::wstring::npos) break; p = q + 1;
        }
        if (!r.exe.empty()) { g_rules.push_back(r); logf("regra: %s prio=%lu aff=0x%llX pause=%zu", narrow(r.exe).c_str(), r.prio, (unsigned long long)r.aff, r.pause.size()); }
    }
    fclose(f);
}

static void run_task(const std::wstring& task) {
    std::wstring cmd = L"schtasks.exe /Run /TN \"" + task + L"\"";
    STARTUPINFOW si{}; si.cb = sizeof(si); si.dwFlags = STARTF_USESHOWWINDOW; si.wShowWindow = SW_HIDE; PROCESS_INFORMATION pi{};
    if (CreateProcessW(nullptr, &cmd[0], nullptr, nullptr, FALSE, CREATE_NO_WINDOW, nullptr, nullptr, &si, &pi)) { WaitForSingleObject(pi.hProcess, 10000); CloseHandle(pi.hThread); CloseHandle(pi.hProcess); }
}

int WINAPI WinMain(HINSTANCE, HINSTANCE, LPSTR, int) {
    HANDLE mtx = CreateMutexW(nullptr, TRUE, L"Global\\REI_GameTuner_Singleton");
    if (!mtx || GetLastError() == ERROR_ALREADY_EXISTS) return 0;
    SetPriorityClass(GetCurrentProcess(), BELOW_NORMAL_PRIORITY_CLASS);
    load_config(); if (g_rules.empty()) return 1;
    logf("REI_GameTuner iniciado (%zu regra(s))", g_rules.size());
    std::set<DWORD> tuned;
    for (;;) {
        std::multimap<std::wstring, DWORD> procs;
        HANDLE snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
        if (snap != INVALID_HANDLE_VALUE) {
            PROCESSENTRY32W pe{}; pe.dwSize = sizeof(pe);
            if (Process32FirstW(snap, &pe)) do { std::wstring n = pe.szExeFile; for (auto& c : n) c = towlower(c); procs.insert({n, pe.th32ProcessID}); } while (Process32NextW(snap, &pe));
            CloseHandle(snap);
        }
        std::set<DWORD> alive;
        for (auto& r : g_rules) {
            std::wstring key = r.exe; for (auto& c : key) c = towlower(c);
            auto range = procs.equal_range(key); bool running = range.first != range.second;
            for (auto it = range.first; it != range.second; ++it) {
                DWORD pid = it->second; alive.insert(pid);
                HANDLE hp = OpenProcess(PROCESS_SET_INFORMATION | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid);
                if (!hp) continue;
                bool first = tuned.insert(pid).second;
                if (r.prio && GetPriorityClass(hp) != r.prio) { BOOL ok = SetPriorityClass(hp, r.prio); if (first || !ok) logf("%s pid=%lu prioridade -> %s", narrow(r.exe).c_str(), pid, ok ? "OK" : "FALHOU"); }
                if (r.aff) { DWORD_PTR pm = 0, sm = 0; if (GetProcessAffinityMask(hp, &pm, &sm) && pm != (r.aff & sm)) { BOOL ok = SetProcessAffinityMask(hp, r.aff & sm); logf("%s pid=%lu afinidade 0x%llX -> 0x%llX %s", narrow(r.exe).c_str(), pid, (unsigned long long)pm, (unsigned long long)(r.aff & sm), ok ? "OK" : "FALHOU"); } }
                CloseHandle(hp);
            }
            if (running && !r.active) {
                r.active = true; if (!r.pause.empty()) logf("%s aberto -> pausando %zu programa(s)", narrow(r.exe).c_str(), r.pause.size());
                for (auto& pn : r.pause) {
                    std::wstring k = pn; for (auto& c : k) c = towlower(c);
                    auto pr = procs.equal_range(k);
                    for (auto it = pr.first; it != pr.second; ++it) {
                        HANDLE hk = OpenProcess(PROCESS_TERMINATE, FALSE, it->second);
                        if (hk) { if (TerminateProcess(hk, 0)) { r.paused = true; logf("  fechado %s pid=%lu", narrow(pn).c_str(), it->second); } CloseHandle(hk); }
                    }
                }
            } else if (!running && r.active) {
                r.active = false; if (!r.pause.empty()) logf("%s fechado", narrow(r.exe).c_str());
                // Reabre o que estiver pausado, mesmo que nao tenha sido este processo que fechou (ex.: tuner reiniciado no meio do jogo)
                bool missing = false;
                for (auto& pn : r.pause) { std::wstring k = pn; for (auto& c : k) c = towlower(c); if (procs.find(k) == procs.end()) missing = true; }
                if (missing && !r.resumeTask.empty()) { Sleep(3000); run_task(r.resumeTask); logf("  reaberto via tarefa %s", narrow(r.resumeTask).c_str()); }
                r.paused = false;
            }
        }
        for (auto it = tuned.begin(); it != tuned.end();) { if (!alive.count(*it)) it = tuned.erase(it); else ++it; }
        Sleep(2000);
    }
}
