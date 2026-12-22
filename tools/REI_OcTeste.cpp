// REI_OcTeste — o overclock da placa aguenta? Roda contas de resultado conhecido (calculado no processador) e grava/copia/confere a memoria.
// Uso: REI_OcTeste [segundos] [--falha]   (--falha estraga um resultado de proposito, para testar o proprio teste)
// Saida: ok=1 calc=0 mem=0 perdida=0 banda=512.3 gcalc=810.1 seg=25 placa=...
// Codigo: 0 = tudo certo | 1 = a placa errou | 2 = o driver caiu | 3 = nao deu para testar
#include <windows.h>
#include <d3d11.h>
#include <dxgi.h>
#include <d3dcompiler.h>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <vector>
#include <algorithm>
typedef unsigned int u32;

// so inteiros e float com valor inteiro menor que 2^23: o resultado e exato e igual em qualquer placa
static const char* SH_CALC = R"(
StructuredBuffer<uint2> certo : register(t0); RWByteAddressBuffer erros : register(u0);
cbuffer C : register(b0) { uint voltas; uint pad0, pad1, pad2; };
[numthreads(64,1,1)] void main(uint3 id : SV_DispatchThreadID) {
  uint s = id.x & 255, x = s * 2654435761u + 1; float4 f = float4(s, s + 256, s + 512, s + 768);
  [loop] for (uint i = 0; i < voltas; i++) {
    x ^= x << 13; x ^= x >> 17; x ^= x << 5; x = x * 1664525u + 1013904223u;
    f = f * 1021.0 + 7.0; f = f - 4096.0 * floor(f / 4096.0);
    f = f * 509.0 + 11.0; f = f - 4096.0 * floor(f / 4096.0);
  }
  uint g = (uint)f.x + (uint)f.y * 3u + (uint)f.z * 5u + (uint)f.w * 7u;
  if (x != certo[s].x || g != certo[s].y) { uint l; erros.InterlockedAdd(0, 1, l); }
})";
static const char* SH_MEM = R"(
RWByteAddressBuffer m : register(u0); RWByteAddressBuffer erros : register(u1);
cbuffer C : register(b0) { uint semente; uint modo; uint base; uint pad; };
uint P(uint a) { uint x = a * 2654435761u ^ semente; x ^= x >> 15; x *= 2246822519u; return x ^ (x >> 13); }
[numthreads(256,1,1)] void main(uint3 id : SV_DispatchThreadID) {
  uint b = (id.x + base) * 16; uint4 p = uint4(P(b), P(b + 4), P(b + 8), P(b + 12));
  if (modo == 0) m.Store4(b, p);
  else if (any(m.Load4(b) != p)) { uint l; erros.InterlockedAdd(0, 1, l); }
})";

static ID3D11Device* dev; static ID3D11DeviceContext* ctx;
static ID3D11ComputeShader* cs(const char* c) {
    ID3DBlob *b = nullptr, *e = nullptr;
    if (FAILED(D3DCompile(c, strlen(c), nullptr, nullptr, nullptr, "main", "cs_5_0", D3DCOMPILE_OPTIMIZATION_LEVEL1, 0, &b, &e))) { if (e) fprintf(stderr, "%s", (char*)e->GetBufferPointer()); return nullptr; }
    ID3D11ComputeShader* s = nullptr; dev->CreateComputeShader(b->GetBufferPointer(), b->GetBufferSize(), nullptr, &s); return s;
}
static ID3D11Buffer* crua(UINT bytes, ID3D11UnorderedAccessView** u) {
    D3D11_BUFFER_DESC d{}; d.ByteWidth = bytes; d.BindFlags = D3D11_BIND_UNORDERED_ACCESS; d.MiscFlags = D3D11_RESOURCE_MISC_BUFFER_ALLOW_RAW_VIEWS;
    ID3D11Buffer* b = nullptr; if (FAILED(dev->CreateBuffer(&d, nullptr, &b))) return nullptr;
    D3D11_UNORDERED_ACCESS_VIEW_DESC v{}; v.ViewDimension = D3D11_UAV_DIMENSION_BUFFER; v.Format = DXGI_FORMAT_R32_TYPELESS; v.Buffer.NumElements = bytes / 4; v.Buffer.Flags = D3D11_BUFFER_UAV_FLAG_RAW;
    if (FAILED(dev->CreateUnorderedAccessView(b, &v, u))) { b->Release(); return nullptr; } return b;
}
static double agora() { LARGE_INTEGER f, a; QueryPerformanceFrequency(&f); QueryPerformanceCounter(&a); return (double)a.QuadPart / f.QuadPart; }
static bool caiu() { return dev->GetDeviceRemovedReason() != S_OK; }
static ID3D11Query* q;
static bool espera() { ctx->End(q); ctx->Flush(); BOOL ok = FALSE; double t = agora(); for (;;) { HRESULT h = ctx->GetData(q, &ok, sizeof ok, 0); if (h == S_OK) return true; if (FAILED(h) || caiu() || agora() - t > 15) return false; Sleep(0); } }
static void cb(ID3D11Buffer* b, u32 a, u32 c, u32 d) { u32 v[4] = { a, c, d, 0 }; ctx->UpdateSubresource(b, 0, nullptr, v, 0, 0); }

int main(int argc, char** argv) {
    int seg = 25; bool falha = false; for (int i = 1; i < argc; i++) if (!strcmp(argv[i], "--falha")) falha = true; else seg = std::max(3, std::min(300, atoi(argv[i])));
    IDXGIFactory1* fac = nullptr; IDXGIAdapter1 *a = nullptr, *melhor = nullptr; DXGI_ADAPTER_DESC1 dm{};
    if (FAILED(CreateDXGIFactory1(__uuidof(IDXGIFactory1), (void**)&fac))) { puts("ok=0 erro=dxgi"); return 3; }
    for (UINT i = 0; fac->EnumAdapters1(i, &a) == S_OK; i++) { DXGI_ADAPTER_DESC1 d; a->GetDesc1(&d); if (!(d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) && d.DedicatedVideoMemory > dm.DedicatedVideoMemory) { melhor = a; dm = d; } }
    D3D_FEATURE_LEVEL fl, quer = D3D_FEATURE_LEVEL_11_0;
    if (!melhor || FAILED(D3D11CreateDevice(melhor, D3D_DRIVER_TYPE_UNKNOWN, nullptr, 0, &quer, 1, D3D11_SDK_VERSION, &dev, &fl, &ctx))) { puts("ok=0 erro=sem_placa"); return 3; }
    ID3D11ComputeShader *sc = cs(SH_CALC), *sm = cs(SH_MEM); if (!sc || !sm) { puts("ok=0 erro=shader"); return 3; }
    D3D11_QUERY_DESC qd{ D3D11_QUERY_EVENT, 0 }; dev->CreateQuery(&qd, &q);
    // memoria: ate 1 GB em pares de 128 MB, sem passar de 40% da placa
    const UINT BLOCO = 128u << 20; size_t pares = std::max<size_t>(1, std::min<size_t>(4, (size_t)(dm.DedicatedVideoMemory * 0.4) / (2ull * BLOCO)));
    std::vector<ID3D11Buffer*> A, B; std::vector<ID3D11UnorderedAccessView*> UA, UB;
    for (size_t i = 0; i < pares; i++) { ID3D11UnorderedAccessView *x = nullptr, *y = nullptr; ID3D11Buffer *p = crua(BLOCO, &x), *r = p ? crua(BLOCO, &y) : nullptr; if (!p || !r) break; A.push_back(p); B.push_back(r); UA.push_back(x); UB.push_back(y); }
    if (A.empty()) { puts("ok=0 erro=sem_memoria"); return 3; }
    ID3D11UnorderedAccessView *ue[2]; ID3D11Buffer* er[2] = { crua(16, &ue[0]), crua(16, &ue[1]) };
    D3D11_BUFFER_DESC sd{}; sd.ByteWidth = 16; sd.Usage = D3D11_USAGE_STAGING; sd.CPUAccessFlags = D3D11_CPU_ACCESS_READ; ID3D11Buffer* st = nullptr; dev->CreateBuffer(&sd, nullptr, &st);
    D3D11_BUFFER_DESC cd{}; cd.ByteWidth = 16; cd.BindFlags = D3D11_BIND_CONSTANT_BUFFER; ID3D11Buffer* c = nullptr; dev->CreateBuffer(&cd, nullptr, &c);
    const UINT z[4] = { 0, 0, 0, 0 }; ctx->ClearUnorderedAccessViewUint(ue[0], z); ctx->ClearUnorderedAccessViewUint(ue[1], z);
    auto leia = [&](int i) -> long long { ctx->CopyResource(st, er[i]); D3D11_MAPPED_SUBRESOURCE m; if (FAILED(ctx->Map(st, 0, D3D11_MAP_READ, 0, &m))) return -1; long long v = *(u32*)m.pData; ctx->Unmap(st, 0); return v; };
    // resultado certo, feito no processador
    const u32 VOLTAS = 2000; std::vector<u32> certo(512);
    for (u32 s = 0; s < 256; s++) { u32 x = s * 2654435761u + 1; u32 f[4] = { s, s + 256, s + 512, s + 768 };
        for (u32 i = 0; i < VOLTAS; i++) { x ^= x << 13; x ^= x >> 17; x ^= x << 5; x = x * 1664525u + 1013904223u; for (u32& v : f) { v = (v * 1021 + 7) % 4096; v = (v * 509 + 11) % 4096; } }
        certo[s * 2] = x; certo[s * 2 + 1] = f[0] + f[1] * 3 + f[2] * 5 + f[3] * 7; }
    if (falha) certo[77] ^= 1;
    D3D11_BUFFER_DESC td{}; td.ByteWidth = 2048; td.BindFlags = D3D11_BIND_SHADER_RESOURCE; td.MiscFlags = D3D11_RESOURCE_MISC_BUFFER_STRUCTURED; td.StructureByteStride = 8; D3D11_SUBRESOURCE_DATA ini{ certo.data(), 0, 0 };
    ID3D11Buffer* tb = nullptr; dev->CreateBuffer(&td, &ini, &tb); ID3D11ShaderResourceView* ts = nullptr; if (!tb || FAILED(dev->CreateShaderResourceView(tb, nullptr, &ts))) { puts("ok=0 erro=tabela"); return 3; }

    UINT grupos = 64; double gc = 0, gv = 0; std::vector<double> voltas; // gc = melhor de todas; voltas = melhor de cada volta, para ver se a placa perde ritmo ao esquentar
    std::vector<double> bandas; bool perdida = false; long long ec = 0, em = 0; double t0 = agora(); u32 semente = 1;
    ID3D11UnorderedAccessView* nu[2] = { nullptr, nullptr };
    auto mem = [&](ID3D11UnorderedAccessView* u, u32 modo) { ID3D11UnorderedAccessView* v[2] = { u, ue[1] }; ctx->CSSetShader(sm, nullptr, 0); ctx->CSSetConstantBuffers(0, 1, &c); ctx->CSSetUnorderedAccessViews(0, 2, v, nullptr); cb(c, semente, modo, 0); ctx->Dispatch(BLOCO / 16 / 256 / 8, 1, 1);
        for (u32 k = 1; k < 8; k++) { cb(c, semente, modo, k * (BLOCO / 16 / 8)); ctx->Dispatch(BLOCO / 16 / 256 / 8, 1, 1); } ctx->CSSetUnorderedAccessViews(0, 2, nu, nullptr); };
    while (agora() - t0 < seg && !perdida) {
        // contas: ~1,2 s por rodada, cada pacote com uns 30 ms para nao travar a area de trabalho
        double t1 = agora(); gv = 0;
        while (agora() - t1 < 1.2 && !perdida) {
            ctx->CSSetShader(sc, nullptr, 0); cb(c, VOLTAS, 0, 0); ctx->CSSetConstantBuffers(0, 1, &c); ctx->CSSetShaderResources(0, 1, &ts); ctx->CSSetUnorderedAccessViews(0, 1, &ue[0], nullptr);
            double a0 = agora(); ctx->Dispatch(grupos, 1, 1); if (!espera()) { perdida = true; break; } double dt = agora() - a0;
            gv = std::max(gv, grupos * 64.0 * VOLTAS * 29 / dt / 1e9); gc = std::max(gc, gv);
            if (dt < 0.02 && grupos < 60000) grupos = std::min(60000u, grupos * 2); else if (dt > 0.06 && grupos > 64) grupos /= 2;
            ctx->CSSetUnorderedAccessViews(0, 2, nu, nullptr);
        }
        if (perdida) break;
        voltas.push_back(gv);
        for (size_t i = 0; i < A.size() && !perdida; i++) {
            semente = semente * 1103515245u + 12345u; mem(UA[i], 0); if (!espera()) { perdida = true; break; }
            double a0 = agora(); for (int k = 0; k < 6; k++) { ctx->CopyResource(B[i], A[i]); if (k < 5) ctx->CopyResource(A[i], B[i]); } if (!espera()) { perdida = true; break; }
            bandas.push_back(11.0 * 2 * BLOCO / (agora() - a0) / 1e9);
            mem(UB[i], 1); if (!espera()) perdida = true;
        }
    }
    perdida = perdida || caiu(); if (!perdida) { ec = leia(0); em = leia(1); if (ec < 0 || em < 0) perdida = true; }
    std::sort(bandas.begin(), bandas.end()); double bw = bandas.empty() ? 0 : bandas[bandas.size() / 2]; bool ok = !perdida && ec == 0 && em == 0;
    size_t nf = std::max<size_t>(1, voltas.size() / 3); std::vector<double> fim(voltas.end() - std::min(nf, voltas.size()), voltas.end()); std::sort(fim.begin(), fim.end()); double gf = fim.empty() ? 0 : fim[fim.size() / 2];
    char nome[256]; WideCharToMultiByte(CP_UTF8, 0, dm.Description, -1, nome, 256, nullptr, nullptr);
    printf("ok=%d calc=%lld mem=%lld perdida=%d banda=%.1f gcalc=%.1f gfim=%.1f seg=%.0f placa=%s\n", ok, ec, em, perdida, bw, gc, gf, agora() - t0, nome);
    return perdida ? 2 : ok ? 0 : 1;
}
