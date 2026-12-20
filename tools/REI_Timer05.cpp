#include <windows.h>
#include <cstdint>

using NtSetTimerRes_t = LONG (NTAPI*)(ULONG, BOOLEAN, PULONG);

static NtSetTimerRes_t g_NtSetTimerRes = nullptr;
static bool g_TimerSet = false;

static void ReleaseTimer() {
    if (g_TimerSet && g_NtSetTimerRes) {
        ULONG act = 0;
        g_NtSetTimerRes(5000, FALSE, &act);
        g_TimerSet = false;
    }
}

static LRESULT CALLBACK WndProc(HWND hwnd, UINT msg, WPARAM wParam, LPARAM lParam) {
    switch (msg) {
        case WM_QUERYENDSESSION:
            return TRUE;
        case WM_ENDSESSION:
            if (wParam) ReleaseTimer();
            return 0;
        case WM_CLOSE:
            DestroyWindow(hwnd);
            return 0;
        case WM_DESTROY:
            ReleaseTimer();
            PostQuitMessage(0);
            return 0;
        default:
            return DefWindowProcW(hwnd, msg, wParam, lParam);
    }
}

int WINAPI WinMain(HINSTANCE hInst, HINSTANCE, LPSTR, int) {
    HANDLE hMutex = CreateMutexW(nullptr, TRUE, L"Local\\REI_Timer05_Singleton");
    if (!hMutex || GetLastError() == ERROR_ALREADY_EXISTS) {
        if (hMutex) CloseHandle(hMutex);
        return 0;
    }

    HMODULE ntdll = GetModuleHandleW(L"ntdll.dll");
    if (!ntdll) { CloseHandle(hMutex); return 1; }
    g_NtSetTimerRes = reinterpret_cast<NtSetTimerRes_t>(GetProcAddress(ntdll, "NtSetTimerResolution"));
    if (!g_NtSetTimerRes) { CloseHandle(hMutex); return 2; }

    // o Windows 11 pode ignorar o pedido de um programa sem janela visivel: avisa que este e para valer (ProcessPowerThrottling, IGNORE_TIMER_RESOLUTION desligado)
    struct { ULONG versao, controle, estado; } timer_vale = { 1, 4, 0 };
    typedef BOOL(WINAPI * SetInfo_t)(HANDLE, int, LPVOID, DWORD);
    if (SetInfo_t si = reinterpret_cast<SetInfo_t>(GetProcAddress(GetModuleHandleW(L"kernel32.dll"), "SetProcessInformation"))) si(GetCurrentProcess(), 4, &timer_vale, sizeof timer_vale);

    ULONG actual = 0;
    LONG status = g_NtSetTimerRes(5000, TRUE, &actual);
    if (status < 0) { CloseHandle(hMutex); return 3; }
    g_TimerSet = true;

    WNDCLASSW wc{};
    wc.lpfnWndProc = WndProc;
    wc.hInstance = hInst;
    wc.lpszClassName = L"REI_Timer05_MsgClass";
    if (!RegisterClassW(&wc)) { ReleaseTimer(); CloseHandle(hMutex); return 4; }

    HWND hwnd = CreateWindowExW(0, wc.lpszClassName, L"REI_Timer05", 0, 0, 0, 0, 0, HWND_MESSAGE, nullptr, hInst, nullptr);
    if (!hwnd) { ReleaseTimer(); CloseHandle(hMutex); return 5; }

    MSG msg;
    while (GetMessageW(&msg, nullptr, 0, 0) > 0) {
        TranslateMessage(&msg);
        DispatchMessageW(&msg);
    }

    ReleaseTimer();
    CloseHandle(hMutex);
    return 0;
}
