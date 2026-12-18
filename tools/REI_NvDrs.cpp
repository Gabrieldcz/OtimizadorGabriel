// REI_NvDrs — le/garante valores do perfil GLOBAL do driver NVIDIA (DRS) via nvapi64.dll (sem SDK).
// Uso: REI_NvDrs.exe get 0x007BA09E 0x00AC8497 ...
//      REI_NvDrs.exe ensure 0x007BA09E=1 0x00AC8497=0xFFFFFFFF ...   (so grava o que estiver diferente)
//      REI_NvDrs.exe app GTA5.exe get|ensure|reset ...               (no perfil que o driver tem para esse jogo, e nao no global)
//      REI_NvDrs.exe seapagou ID=valor ...   (como o ensure, mas so se TODOS sumiram: perfil apagado por programa ou driver. Mudou um no painel, nao mexe)
// Saida por linha: ID=valor_atual [OK|CORRIGIDO|PADRAO_DO_DRIVER|ERRO]. Exit 0 = tudo ok/corrigido.
#include <windows.h>
#include <cstdio>
#include <cstdint>
#include <cstring>
#include <cstdlib>
#include <string>
#include <vector>

typedef void* (__cdecl* QI_t)(uint32_t);
typedef int (__cdecl* Init_t)();
typedef int (__cdecl* Sess_t)(void**);
typedef int (__cdecl* SessH_t)(void*);
typedef int (__cdecl* Base_t)(void*, void**);
typedef int (__cdecl* Get_t)(void*, void*, uint32_t, void*);
typedef int (__cdecl* Set_t)(void*, void*, void*);
typedef int (__cdecl* Del_t)(void*, void*, uint32_t);
typedef int (__cdecl* App_t)(void*, const uint16_t*, void**, void*);
// NVDRS_APPLICATION_V1 (nvapi.h)
struct NvApp { uint32_t version, isPredefined; uint16_t appName[2048], userFriendlyName[2048], launcher[2048]; };

#pragma pack(push, 8)
struct NvSetting {
    uint32_t version;
    uint16_t settingName[2048];
    uint32_t settingId;
    uint32_t settingType;        // 0 = DWORD
    uint32_t settingLocation;
    uint32_t isCurrentPredefined;
    uint32_t isPredefinedValid;
    union { uint32_t u32; uint8_t bin[4100]; } predefined;
    union { uint32_t u32; uint8_t bin[4100]; } current;
};
#pragma pack(pop)
static_assert(sizeof(NvSetting) == 12320, "layout NVDRS_SETTING_V1");
static const uint32_t SETTING_VER = (uint32_t)sizeof(NvSetting) | (1u << 16);
static const int NVAPI_SETTING_NOT_FOUND = -160;

// NV_GET_VRR_INFO_V1 (nvapi.h): version + bits (0 VRREnabled, 1 VRRPossible, 2 VRRRequested, 3 IndicatorEnabled, 4 DisplayInVRRMode) + reservedEx[4]
struct NvVrrInfo { uint32_t version; uint32_t bits; uint32_t reservedEx[4]; };
typedef int (__cdecl* PrimId_t)(uint32_t*);
typedef int (__cdecl* Vrr_t)(uint32_t, NvVrrInfo*);

// "vrr": diz se o G-SYNC/VRR está ligado no monitor principal (IDs de nvapi_interface.h, repositório NVIDIA/nvapi)
static int Vrr(QI_t qi) {
    auto Init = (Init_t)qi(0x0150E828); auto Prim = (PrimId_t)qi(0x1E9D8A31); auto Get = (Vrr_t)qi(0xDF8FDA57);
    if (!Init || !Prim || !Get) { printf("VRR ERRO funcoes NVAPI\n"); return 3; }
    int r = Init(); if (r) { printf("VRR ERRO NvAPI_Initialize=%d\n", r); return 4; }
    uint32_t disp = 0; if ((r = Prim(&disp))) { printf("VRR ERRO GetGDIPrimaryDisplayId=%d\n", r); return 4; }
    NvVrrInfo v; memset(&v, 0, sizeof(v)); v.version = (uint32_t)sizeof(v) | (1u << 16);
    if ((r = Get(disp, &v))) { printf("VRR ERRO GetVRRInfo=%d\n", r); return 4; }
    printf("VRR enabled=%u possible=%u requested=%u inmode=%u\n", v.bits & 1, (v.bits >> 1) & 1, (v.bits >> 2) & 1, (v.bits >> 4) & 1);
    return 0;
}

int main(int argc, char** argv) {
    if (argc == 2 && strcmp(argv[1], "vrr") == 0) {
        HMODULE hv = LoadLibraryW(L"nvapi64.dll");
        auto q = hv ? (QI_t)GetProcAddress(hv, "nvapi_QueryInterface") : nullptr;
        if (!q) { printf("VRR ERRO nvapi64.dll\n"); return 3; }
        return Vrr(q);
    }
    std::string app; if (argc > 4 && !strcmp(argv[1], "app")) { app = argv[2]; argv += 2; argc -= 2; }
    if (argc < 3) { fprintf(stderr, "uso: REI_NvDrs.exe [app jogo.exe] get|ensure|reset ID[=valor] ... | vrr\n"); return 2; }
    bool ensure = strcmp(argv[1], "ensure") == 0, reset = strcmp(argv[1], "reset") == 0, apagou = strcmp(argv[1], "seapagou") == 0;
    HMODULE h = LoadLibraryW(L"nvapi64.dll");
    if (!h) { printf("ERRO nvapi64.dll ausente\n"); return 3; }
    auto qi = (QI_t)GetProcAddress(h, "nvapi_QueryInterface");
    if (!qi) { printf("ERRO nvapi_QueryInterface\n"); return 3; }
    auto Init = (Init_t)qi(0x0150E828); auto Create = (Sess_t)qi(0x0694D52E); auto Destroy = (SessH_t)qi(0xDAD9CFF8);
    auto Load = (SessH_t)qi(0x375DBD6B); auto Save = (SessH_t)qi(0xFCBC7E14); auto GetBase = (Base_t)qi(0xDA8466A0);
    auto Get = (Get_t)qi(0x73BF8338); auto Set = (Set_t)qi(0x577DD202); auto Del = (Del_t)qi(0xE4A26362);
    if (!Init || !Create || !Destroy || !Load || !Save || !GetBase || !Get || !Set) { printf("ERRO funcoes NVAPI\n"); return 3; }
    int r = Init(); if (r) { printf("ERRO NvAPI_Initialize=%d\n", r); return 4; }
    void* s = nullptr; if ((r = Create(&s))) { printf("ERRO CreateSession=%d\n", r); return 4; }
    if ((r = Load(s))) { printf("ERRO LoadSettings=%d\n", r); Destroy(s); return 4; }
    void* prof = nullptr;
    if (!app.empty()) {
        auto Acha = (App_t)qi(0xEEE566B2); if (!Acha) { printf("ERRO sem FindApplicationByName\n"); Destroy(s); return 3; }
        uint16_t n[2048] = {0}; for (size_t i = 0; i < app.size() && i < 2047; i++) n[i] = (unsigned char)tolower(app[i]);
        static NvApp a; a.version = (uint32_t)sizeof(NvApp) | (1u << 16);
        if ((r = Acha(s, n, &prof, &a))) { printf("ERRO o driver nao tem perfil para %s (%d)\n", app.c_str(), r); Destroy(s); return 5; }
    }
    else if ((r = GetBase(s, &prof))) { printf("ERRO GetBaseProfile=%d\n", r); Destroy(s); return 4; }
    int bad = 0; bool changed = false;
    if (apagou) {
        for (int i = 2; i < argc; ++i) {
            NvSetting st; memset(&st, 0, sizeof(st)); st.version = SETTING_VER;
            r = Get(s, prof, (uint32_t)strtoul(argv[i], nullptr, 0), &st);
            if (r != NVAPI_SETTING_NOT_FOUND && (r != 0 || !st.isCurrentPredefined)) { printf("perfil no lugar\n"); Destroy(s); return 0; }
        }
        ensure = true;
    }
    for (int i = 2; i < argc; ++i) {
        std::string a = argv[i]; size_t eq = a.find('=');
        uint32_t id = (uint32_t)strtoul(a.substr(0, eq).c_str(), nullptr, 0);
        bool hasWant = eq != std::string::npos; uint32_t want = hasWant ? (uint32_t)strtoul(a.substr(eq + 1).c_str(), nullptr, 0) : 0;
        NvSetting st; memset(&st, 0, sizeof(st)); st.version = SETTING_VER;
        r = Get(s, prof, id, &st);
        bool found = (r == 0);
        if (r != 0 && r != NVAPI_SETTING_NOT_FOUND) { printf("0x%08X=? ERRO_GET(%d)\n", id, r); bad++; continue; }
        uint32_t cur = found ? st.current.u32 : 0;
        if (reset) {
            // apaga o valor gravado no perfil global: o driver volta a usar o padrao dele
            if (!found) { printf("0x%08X=PADRAO_DO_DRIVER OK\n", id); continue; }
            if (!Del) { printf("0x%08X ERRO_RESET(sem DeleteProfileSetting)\n", id); bad++; continue; }
            r = Del(s, prof, id);
            if (r && r != NVAPI_SETTING_NOT_FOUND) { printf("0x%08X ERRO_RESET(%d)\n", id, r); bad++; continue; }
            printf("0x%08X=PADRAO_DO_DRIVER RESTAURADO\n", id); changed = true; continue;
        }
        if (!ensure || !hasWant) { if (found) printf("0x%08X=0x%X (%u)%s\n", id, cur, cur, st.isCurrentPredefined ? " [predefinido]" : ""); else printf("0x%08X=PADRAO_DO_DRIVER\n", id); continue; }
        if (found && cur == want) { printf("0x%08X=0x%X OK\n", id, cur); continue; }
        NvSetting w; memset(&w, 0, sizeof(w)); w.version = SETTING_VER; w.settingId = id; w.settingType = 0; w.current.u32 = want;
        r = Set(s, prof, &w);
        if (r) { printf("0x%08X ERRO_SET(%d) (estava %s)\n", id, r, found ? "definido" : "padrao"); bad++; continue; }
        printf("0x%08X=0x%X CORRIGIDO (estava %s0x%X)\n", id, want, found ? "" : "padrao/", cur); changed = true;
    }
    if (changed && (r = Save(s))) { printf("ERRO SaveSettings=%d\n", r); bad++; }
    Destroy(s);
    return bad ? 5 : 0;
}
