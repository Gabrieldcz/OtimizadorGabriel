// Opções do Radeon Software pela API oficial da AMD (ADLX, licença MIT, cabeçalhos em tools/adlx).
//   REI_Radeon ler                          -> uma linha por opção: placa|nome|chave|valor
//   REI_Radeon por "<placa>" <chave> <valor> -> muda, relê e devolve 0 só se a placa ficou com o valor pedido
// Saída: 0 ok, 2 sem driver AMD com ADLX, 3 placa ou opção não existe aqui, 4 o driver não aceitou.
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "ISystem.h"
#include "I3DSettings.h"
#include "ADLX.h"

static IADLX3DSettingsServices* S;
#define OK(x) ((x) == ADLX_OK || (x) == ADLX_ALREADY_ENABLED)

// opções de ligar/desligar: todas têm a mesma forma
#define LIGA(nome, Tipo, Pega) \
static int nome(IADLXGPU* g, int grava, int* v) { \
    Tipo* p = NULL; adlx_bool s = 0, l = 0; int r = 3; \
    if (!OK(S->pVtbl->Pega(S, g, &p)) || !p) return 3; \
    if (OK(p->pVtbl->IsSupported(p, &s)) && s) { \
        r = 0; \
        if (grava && !OK(p->pVtbl->SetEnabled(p, (adlx_bool)(*v != 0)))) r = 4; \
        if (OK(p->pVtbl->IsEnabled(p, &l))) { if (grava && (l != 0) != (*v != 0)) r = 4; *v = l != 0; } else r = 4; \
    } \
    p->pVtbl->Release(p); return r; }
LIGA(chill, IADLX3DChill, GetChill)
LIGA(teto, IADLX3DFrameRateTargetControl, GetFrameRateTargetControl)
LIGA(mlaa, IADLX3DMorphologicalAntiAliasing, GetMorphologicalAntiAliasing)
LIGA(esync, IADLX3DEnhancedSync, GetEnhancedSync)
LIGA(antilag, IADLX3DAntiLag, GetAntiLag)

static int vsync(IADLXGPU* g, int grava, int* v)
{
    IADLX3DWaitForVerticalRefresh* p = NULL; adlx_bool s = 0; ADLX_WAIT_FOR_VERTICAL_REFRESH_MODE m; int r = 3;
    if (!OK(S->pVtbl->GetWaitForVerticalRefresh(S, g, &p)) || !p) return 3;
    if (OK(p->pVtbl->IsSupported(p, &s)) && s)
    {
        r = 0; if (grava && !OK(p->pVtbl->SetMode(p, (ADLX_WAIT_FOR_VERTICAL_REFRESH_MODE)*v))) r = 4;
        if (OK(p->pVtbl->GetMode(p, &m))) { if (grava && (int)m != *v) r = 4; *v = (int)m; } else r = 4;
    }
    p->pVtbl->Release(p); return r;
}
// ligado * 100 + nível
static int aniso(IADLXGPU* g, int grava, int* v)
{
    IADLX3DAnisotropicFiltering* p = NULL; adlx_bool s = 0, l = 0; ADLX_ANISOTROPIC_FILTERING_LEVEL n; int r = 3;
    if (!OK(S->pVtbl->GetAnisotropicFiltering(S, g, &p)) || !p) return 3;
    if (OK(p->pVtbl->IsSupported(p, &s)) && s)
    {
        int quer = *v; r = 0;
        if (grava)
        {
            if (!OK(p->pVtbl->SetEnabled(p, (adlx_bool)(quer / 100)))) r = 4;
            else if (quer / 100 && quer % 100) p->pVtbl->SetLevel(p, (ADLX_ANISOTROPIC_FILTERING_LEVEL)(quer % 100));
        }
        if (!OK(p->pVtbl->IsEnabled(p, &l))) r = 4;
        else { *v = l ? 100 : 0; if (OK(p->pVtbl->GetLevel(p, &n))) *v += (int)n; if (grava && (l ? *v != quer : quer / 100 != 0)) r = 4; }
    }
    p->pVtbl->Release(p); return r;
}
// modo * 100 + nível * 10 + método; nível e método só contam quando o driver força a suavização
static int aa(IADLXGPU* g, int grava, int* v)
{
    IADLX3DAntiAliasing* p = NULL; adlx_bool s = 0; ADLX_ANTI_ALIASING_MODE m; ADLX_ANTI_ALIASING_LEVEL n; ADLX_ANTI_ALIASING_METHOD t; int r = 3;
    if (!OK(S->pVtbl->GetAntiAliasing(S, g, &p)) || !p) return 3;
    if (OK(p->pVtbl->IsSupported(p, &s)) && s)
    {
        int quer = *v; r = 0;
        if (grava)
        {
            if (!OK(p->pVtbl->SetMode(p, (ADLX_ANTI_ALIASING_MODE)(quer / 100)))) r = 4;
            else if (quer / 100)
            {
                if (quer / 10 % 10) p->pVtbl->SetLevel(p, (ADLX_ANTI_ALIASING_LEVEL)(quer / 10 % 10));
                p->pVtbl->SetMethod(p, (ADLX_ANTI_ALIASING_METHOD)(quer % 10));
            }
        }
        if (!OK(p->pVtbl->GetMode(p, &m))) r = 4;
        else
        {
            *v = (int)m * 100; if (OK(p->pVtbl->GetLevel(p, &n))) *v += (int)n * 10; if (OK(p->pVtbl->GetMethod(p, &t))) *v += (int)t;
            if (grava && (m ? *v != quer : quer / 100 != 0)) r = 4;
        }
    }
    p->pVtbl->Release(p); return r;
}
// modo * 100 + nível; o nível só vale no modo "substituir" (2)
static int tess(IADLXGPU* g, int grava, int* v)
{
    IADLX3DTessellation* p = NULL; adlx_bool s = 0; ADLX_TESSELLATION_MODE m; ADLX_TESSELLATION_LEVEL n; int r = 3;
    if (!OK(S->pVtbl->GetTessellation(S, g, &p)) || !p) return 3;
    if (OK(p->pVtbl->IsSupported(p, &s)) && s)
    {
        int quer = *v; r = 0;
        if (grava)
        {
            // saindo do "substituir", devolve antes o nível guardado: ele fica lá para quando a pessoa voltar a usar
            if (quer / 100 != 2 && quer % 100) p->pVtbl->SetLevel(p, (ADLX_TESSELLATION_LEVEL)(quer % 100));
            if (!OK(p->pVtbl->SetMode(p, (ADLX_TESSELLATION_MODE)(quer / 100)))) r = 4;
            else if (quer / 100 == 2 && !OK(p->pVtbl->SetLevel(p, (ADLX_TESSELLATION_LEVEL)(quer % 100)))) r = 4;
        }
        if (!OK(p->pVtbl->GetMode(p, &m))) r = 4;
        else
        {
            *v = (int)m * 100; if (OK(p->pVtbl->GetLevel(p, &n))) *v += (int)n; else if ((int)m == 2) r = 4;
            if (grava && (*v / 100 != quer / 100 || ((int)m == 2 && *v != quer))) r = 4;
        }
    }
    p->pVtbl->Release(p); return r;
}

// mlaa antes de aa: com a morfológica ligada o driver não aceita "usar o do jogo" (e o desfazer anda de trás para frente).
// antilag por último: ele não liga com o Chill ligado, então o Chill sai antes (e no desfazer o Anti-Lag sai antes de o Chill voltar).
static struct { const char* chave; int (*f)(IADLXGPU*, int, int*); } OPC[] = {
    { "chill", chill }, { "teto", teto }, { "esync", esync }, { "vsync", vsync }, { "mlaa", mlaa }, { "aa", aa }, { "aniso", aniso }, { "tess", tess }, { "antilag", antilag } };

int main(int c, char** a)
{
    int por = c == 5 && !strcmp(a[1], "por"), r = por ? 3 : 0; unsigned i; size_t k;
    if (!por && !(c == 2 && !strcmp(a[1], "ler"))) { puts("uso: ler | por <placa> <chave> <valor>"); return 1; }
#ifdef TESTE
    HMODULE d = LoadLibraryA(getenv("ADLX_TESTE"));
#else
    HMODULE d = LoadLibraryExW(ADLX_DLL_NAMEW, NULL, LOAD_LIBRARY_SEARCH_SYSTEM32); // só a do driver, nunca uma solta numa pasta
#endif
    if (!d) { puts("SEM_ADLX"); return 2; }
    ADLXQueryFullVersion_Fn ver = (ADLXQueryFullVersion_Fn)(void*)GetProcAddress(d, ADLX_QUERY_FULL_VERSION_FUNCTION_NAME);
    ADLXInitialize_Fn ini = (ADLXInitialize_Fn)(void*)GetProcAddress(d, ADLX_INIT_FUNCTION_NAME);
    ADLXTerminate_Fn fim = (ADLXTerminate_Fn)(void*)GetProcAddress(d, ADLX_TERMINATE_FUNCTION_NAME);
    adlx_uint64 v = 0; IADLXSystem* sis = NULL; IADLXGPUList* l = NULL;
    // pede a versão que o driver tem: o ramo das RX 400/500 é mais antigo que este programa
    if (!ver || !ini || !fim || !OK(ver(&v)) || !OK(ini(v, &sis)) || !sis) { puts("SEM_ADLX"); return 2; }
    if (OK(sis->pVtbl->Get3DSettingsServices(sis, &S)) && S && OK(sis->pVtbl->GetGPUs(sis, &l)) && l)
    {
        for (i = 0; i < l->pVtbl->Size(l); i++)
        {
            IADLXGPU* g = NULL; const char *pnp = NULL, *nome = NULL;
            if (!OK(l->pVtbl->At_GPUList(l, i, &g)) || !g) continue;
            g->pVtbl->PNPString(g, &pnp); g->pVtbl->Name(g, &nome);
            if (pnp) for (k = 0; k < sizeof OPC / sizeof *OPC; k++)
            {
                int x = por ? atoi(a[4]) : 0, e;
                if (por && (_stricmp(a[2], pnp) || strcmp(a[3], OPC[k].chave))) continue;
                e = OPC[k].f(g, por, &x);
                if (e != 3) printf("%s|%s|%s|%d\n", pnp, nome ? nome : "Radeon", OPC[k].chave, x);
                if (por) r = e;
            }
            g->pVtbl->Release(g);
        }
    }
    else r = 2;
    if (l) l->pVtbl->Release(l);
    if (S) S->pVtbl->Release(S);
    fim(); return r;
}
