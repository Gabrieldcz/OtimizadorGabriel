#include <windows.h>
#include <d3d11.h>
#include <dxgi1_2.h>
#include <d3dcompiler.h>
#include <cstdio>
#include <cstdint>
#include <cstring>
#include <vector>
#include <algorithm>
#include <numeric>
#include <thread>
#include <cmath>

using NtQueryTimerRes_t = LONG (NTAPI*)(PULONG, PULONG, PULONG);
using NtSetTimerRes_t   = LONG (NTAPI*)(ULONG, BOOLEAN, PULONG);

static double qpc_freq() { LARGE_INTEGER f; QueryPerformanceFrequency(&f); return (double)f.QuadPart; }
static int64_t qpc_now() { LARGE_INTEGER t; QueryPerformanceCounter(&t); return t.QuadPart; }

__attribute__((noinline))
static void* chase(void* p, int iters) {
    for (int i = 0; i < iters; ++i) {
        asm volatile("" : "+r"(p) :: "memory");
        p = *reinterpret_cast<void**>(p);
    }
    return p;
}

static double bench_mem_latency_ns(size_t mb, int iters) {
    size_t bytes = mb * 1024ull * 1024ull;
    constexpr size_t STRIDE = 64;
    size_t N = bytes / STRIDE;
    auto* base = static_cast<uint8_t*>(VirtualAlloc(nullptr, bytes, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE));
    if (!base) return -1.0;

    std::vector<uint32_t> order(N);
    std::iota(order.begin(), order.end(), 0);
    uint64_t rng = 0xD1B54A32D192ED03ULL ^ (uint64_t)mb;
    for (size_t i = N - 1; i > 0; --i) {
        rng ^= rng >> 12; rng ^= rng << 25; rng ^= rng >> 27;
        size_t j = (rng * 0x2545F4914F6CDD1DULL) % (i + 1);
        std::swap(order[i], order[j]);
    }
    for (size_t i = 0; i < N; ++i) {
        uint32_t cur = order[i];
        uint32_t nxt = order[(i + 1) % N];
        *reinterpret_cast<void**>(base + (size_t)cur * STRIDE) = base + (size_t)nxt * STRIDE;
    }

    SetThreadAffinityMask(GetCurrentThread(), 1ULL << 2);
    void* p = chase(base, 100000);
    int64_t t0 = qpc_now();
    p = chase(p, iters);
    int64_t t1 = qpc_now();
    volatile void* sink = p; (void)sink;
    VirtualFree(base, 0, MEM_RELEASE);
    return (((double)(t1 - t0) / qpc_freq()) * 1e9) / (double)iters;
}

static double bench_dram_bw_gbs() {
    constexpr size_t BYTES = 256ull * 1024 * 1024;
    constexpr size_t N = BYTES / sizeof(uint64_t);
    auto* buf = static_cast<uint64_t*>(VirtualAlloc(nullptr, BYTES, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE));
    if (!buf) return -1.0;
    for (size_t i = 0; i < N; i += 512) buf[i] = i;

    const int threads = 8;
    const size_t chunk = N / threads;
    constexpr int PASSES = 12;
    std::vector<uint64_t> sums(threads, 0);

    int64_t t0 = qpc_now();
    std::vector<std::thread> tv;
    for (int t = 0; t < threads; ++t) {
        tv.emplace_back([&, t]() {
            SetThreadAffinityMask(GetCurrentThread(), 1ULL << (t * 2));
            size_t s = t * chunk, e = s + chunk;
            uint64_t acc0 = 0, acc1 = 0, acc2 = 0, acc3 = 0;
            for (int pass = 0; pass < PASSES; ++pass) {
                for (size_t i = s; i < e; i += 8) {
                    acc0 += buf[i]; acc1 += buf[i+2]; acc2 += buf[i+4]; acc3 += buf[i+6];
                }
            }
            sums[t] = acc0 + acc1 + acc2 + acc3;
        });
    }
    for (auto& th : tv) th.join();
    int64_t t1 = qpc_now();
    volatile uint64_t sink = 0; for (auto v : sums) sink += v;
    VirtualFree(buf, 0, MEM_RELEASE);
    double secs = (double)(t1 - t0) / qpc_freq();
    return ((double)BYTES * PASSES) / (secs * 1e9);
}

static double bench_vprotect_ns() {
    SetThreadAffinityMask(GetCurrentThread(), 1ULL << 2);
    void* page = VirtualAlloc(nullptr, 4096, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    DWORD oldp = 0;
    for (int i = 0; i < 2000; ++i) VirtualProtect(page, 4096, (i & 1) ? PAGE_READONLY : PAGE_READWRITE, &oldp);
    constexpr int ITERS = 60000;
    int64_t t0 = qpc_now();
    for (int i = 0; i < ITERS; ++i) {
        VirtualProtect(page, 4096, (i & 1) ? PAGE_READONLY : PAGE_READWRITE, &oldp);
    }
    int64_t t1 = qpc_now();
    VirtualFree(page, 0, MEM_RELEASE);
    return ((double)(t1 - t0) / qpc_freq()) * 1e9 / ITERS;
}

struct TimerStats { double actual_ms, avg_ms, p50_ms, p99_ms, max_ms, sd_ms; };
static TimerStats bench_timer(ULONG req100ns) {
    HMODULE ntdll = GetModuleHandleA("ntdll.dll");
    auto NtQuery = (NtQueryTimerRes_t)GetProcAddress(ntdll, "NtQueryTimerResolution");
    auto NtSet   = (NtSetTimerRes_t)GetProcAddress(ntdll, "NtSetTimerResolution");
    ULONG mn=0, mx=0, cur=0, act=0;
    if (req100ns > 0) NtSet(req100ns, TRUE, &act);
    NtQuery(&mn, &mx, &cur);
    double f = qpc_freq();
    std::vector<double> dts; dts.reserve(300);
    for (int i = 0; i < 300; ++i) {
        int64_t a = qpc_now();
        Sleep(1);
        int64_t b = qpc_now();
        dts.push_back(((double)(b - a) / f) * 1000.0);
    }
    if (req100ns > 0) NtSet(req100ns, FALSE, &act);
    std::sort(dts.begin(), dts.end());
    double avg = std::accumulate(dts.begin(), dts.end(), 0.0) / dts.size();
    double sq = 0; for (double v : dts) sq += (v - avg) * (v - avg);
    return { cur / 10000.0, avg, dts[dts.size()/2], dts[(size_t)(dts.size()*0.99)], dts.back(), std::sqrt(sq / dts.size()) };
}

static const char* kBwShader = R"(
RWByteAddressBuffer dstBuf : register(u0);
ByteAddressBuffer   srcBuf : register(t0);
[numthreads(256, 1, 1)]
void main(uint3 tid : SV_DispatchThreadID) {
    uint base = tid.x * 64;
    uint4 a = srcBuf.Load4(base);
    uint4 b = srcBuf.Load4(base + 16);
    uint4 c = srcBuf.Load4(base + 32);
    uint4 d = srcBuf.Load4(base + 48);
    dstBuf.Store4(base,      a ^ uint4(1,2,3,4));
    dstBuf.Store4(base + 16, b ^ uint4(5,6,7,8));
    dstBuf.Store4(base + 32, c ^ uint4(9,10,11,12));
    dstBuf.Store4(base + 48, d ^ uint4(13,14,15,16));
}
)";

static const char* kAluShader = R"(
RWStructuredBuffer<float4> outBuf : register(u0);
[numthreads(256, 1, 1)]
void main(uint3 tid : SV_DispatchThreadID) {
    float4 a = float4(1.0001f, 1.0002f, 1.0003f, 1.0004f) + (float)tid.x * 1e-7f;
    float4 b = float4(0.9999f, 0.9998f, 0.9997f, 0.9996f);
    float4 c = float4(0.0001f, 0.0002f, 0.0003f, 0.0004f);
    [loop]
    for (int i = 0; i < 4096; ++i) {
        a = mad(a, b, c); b = mad(b, a, c);
        a = mad(a, b, c); b = mad(b, a, c);
    }
    outBuf[tid.x] = a + b;
}
)";

static bool bench_gpu(double& out_bw_gbs, double& out_tflops) {
    out_bw_gbs = -1.0; out_tflops = -1.0;
    D3D_FEATURE_LEVEL fl;
    ID3D11Device* dev = nullptr; ID3D11DeviceContext* ctx = nullptr;
    // com duas placas, o adaptador padrao costuma ser o video integrado: mede a placa com mais memoria propria, a dos jogos
    IDXGIFactory1* fac = nullptr; IDXGIAdapter1 *ad = nullptr, *melhor = nullptr; SIZE_T mem = 0;
    if (SUCCEEDED(CreateDXGIFactory1(__uuidof(IDXGIFactory1), (void**)&fac)))
        for (UINT i = 0; fac->EnumAdapters1(i, &ad) == S_OK; i++) {
            DXGI_ADAPTER_DESC1 d{}; ad->GetDesc1(&d);
            if (!(d.Flags & DXGI_ADAPTER_FLAG_SOFTWARE) && (!melhor || d.DedicatedVideoMemory > mem)) { if (melhor) melhor->Release(); melhor = ad; mem = d.DedicatedVideoMemory; }
            else ad->Release();
        }
    if (FAILED(D3D11CreateDevice(melhor, melhor ? D3D_DRIVER_TYPE_UNKNOWN : D3D_DRIVER_TYPE_HARDWARE, nullptr, 0, nullptr, 0, D3D11_SDK_VERSION, &dev, &fl, &ctx)))
        return false;

    auto compileCS = [&](const char* code) -> ID3D11ComputeShader* {
        ID3DBlob *blob = nullptr, *err = nullptr;
        if (FAILED(D3DCompile(code, strlen(code), nullptr, nullptr, nullptr, "main", "cs_5_0", D3DCOMPILE_OPTIMIZATION_LEVEL3, 0, &blob, &err))) {
            if (err) err->Release();
            return nullptr;
        }
        ID3D11ComputeShader* cs = nullptr;
        dev->CreateComputeShader(blob->GetBufferPointer(), blob->GetBufferSize(), nullptr, &cs);
        blob->Release();
        return cs;
    };
    ID3D11ComputeShader* csBw = compileCS(kBwShader);
    ID3D11ComputeShader* csAlu = compileCS(kAluShader);
    if (!csBw || !csAlu) { ctx->Release(); dev->Release(); return false; }

    D3D11_QUERY_DESC qd{}; qd.Query = D3D11_QUERY_EVENT;
    ID3D11Query* q = nullptr; dev->CreateQuery(&qd, &q);
    if (!q) return false;
    bool ok = true; // driver reiniciou ou demorou demais: para em vez de esperar para sempre
    auto gpuSync = [&]() {
        if (!ok) return;
        ctx->End(q); ctx->Flush();
        BOOL done = FALSE; int64_t ini = qpc_now();
        for (;;) {
            HRESULT h = ctx->GetData(q, &done, sizeof(done), 0);
            if (h == S_OK && done) return;
            if (FAILED(h) || dev->GetDeviceRemovedReason() != S_OK || (double)(qpc_now() - ini) / qpc_freq() > 15.0) { ok = false; return; }
            Sleep(0);
        }
    };
    // video fraco: um bloco grande de trabalho passa dos 2 s que o Windows tolera e o driver reinicia; vai de um em um
    bool lento = false;
    auto manda = [&](int n, UINT g) { for (int i = 0; i < n && ok; ++i) { ctx->Dispatch(g, 1, 1); if (lento) gpuSync(); } gpuSync(); };
    auto aquece = [&](int n, UINT g) { // o primeiro inclui a preparacao do driver e a placa saindo do descanso: so o segundo diz se ela e lenta
        lento = true; manda(1, g); int64_t a = qpc_now(); manda(1, g); lento = (double)(qpc_now() - a) / qpc_freq() > 0.04; manda(n - 2, g); };

    const UINT BUF_BYTES = 256u * 1024u * 1024u;
    D3D11_BUFFER_DESC bd{};
    bd.ByteWidth = BUF_BYTES; bd.Usage = D3D11_USAGE_DEFAULT;
    bd.BindFlags = D3D11_BIND_SHADER_RESOURCE | D3D11_BIND_UNORDERED_ACCESS;
    bd.MiscFlags = D3D11_RESOURCE_MISC_BUFFER_ALLOW_RAW_VIEWS;
    ID3D11Buffer *srcB = nullptr, *dstB = nullptr;
    dev->CreateBuffer(&bd, nullptr, &srcB);
    dev->CreateBuffer(&bd, nullptr, &dstB);
    if (!srcB || !dstB) return false; // sem memoria de video livre

    D3D11_SHADER_RESOURCE_VIEW_DESC srvd{};
    srvd.ViewDimension = D3D11_SRV_DIMENSION_BUFFEREX; srvd.Format = DXGI_FORMAT_R32_TYPELESS;
    srvd.BufferEx.NumElements = BUF_BYTES / 4; srvd.BufferEx.Flags = D3D11_BUFFEREX_SRV_FLAG_RAW;
    ID3D11ShaderResourceView* srv = nullptr; dev->CreateShaderResourceView(srcB, &srvd, &srv);

    D3D11_UNORDERED_ACCESS_VIEW_DESC uavd{};
    uavd.ViewDimension = D3D11_UAV_DIMENSION_BUFFER; uavd.Format = DXGI_FORMAT_R32_TYPELESS;
    uavd.Buffer.NumElements = BUF_BYTES / 4; uavd.Buffer.Flags = D3D11_BUFFER_UAV_FLAG_RAW;
    ID3D11UnorderedAccessView* uav = nullptr; dev->CreateUnorderedAccessView(dstB, &uavd, &uav);

    UINT groups = (BUF_BYTES / 64) / 256;
    ctx->CSSetShader(csBw, nullptr, 0);
    ctx->CSSetShaderResources(0, 1, &srv);
    ctx->CSSetUnorderedAccessViews(0, 1, &uav, nullptr);
    aquece(15, groups);

    const int PASSES = lento ? 12 : 60;
    int64_t t0 = qpc_now();
    manda(PASSES, groups);
    int64_t t1 = qpc_now();
    if (!ok) return false;
    out_bw_gbs = ((double)BUF_BYTES * 2.0 * PASSES) / (((double)(t1 - t0) / qpc_freq()) * 1e9);

    const UINT N_THREADS = 256 * 1024;
    D3D11_BUFFER_DESC abd{};
    abd.ByteWidth = N_THREADS * 16; abd.Usage = D3D11_USAGE_DEFAULT;
    abd.BindFlags = D3D11_BIND_UNORDERED_ACCESS; abd.MiscFlags = D3D11_RESOURCE_MISC_BUFFER_STRUCTURED;
    abd.StructureByteStride = 16;
    ID3D11Buffer* aluB = nullptr; dev->CreateBuffer(&abd, nullptr, &aluB); if (!aluB) return false;
    D3D11_UNORDERED_ACCESS_VIEW_DESC auavd{};
    auavd.ViewDimension = D3D11_UAV_DIMENSION_BUFFER; auavd.Format = DXGI_FORMAT_UNKNOWN;
    auavd.Buffer.NumElements = N_THREADS;
    ID3D11UnorderedAccessView* auav = nullptr; dev->CreateUnorderedAccessView(aluB, &auavd, &auav);

    ID3D11ShaderResourceView* nullSrv = nullptr;
    ctx->CSSetShaderResources(0, 1, &nullSrv);
    ctx->CSSetShader(csAlu, nullptr, 0);
    ctx->CSSetUnorderedAccessViews(0, 1, &auav, nullptr);
    aquece(4, N_THREADS / 256);

    const int APASS = lento ? 4 : 20;
    t0 = qpc_now();
    manda(APASS, N_THREADS / 256);
    t1 = qpc_now();
    if (!ok) return false;
    out_tflops = ((double)N_THREADS * 131072.0 * APASS) / (((double)(t1 - t0) / qpc_freq()) * 1e12);

    q->Release(); auav->Release(); aluB->Release(); uav->Release(); srv->Release();
    dstB->Release(); srcB->Release(); csAlu->Release(); csBw->Release(); ctx->Release(); dev->Release();
    return true;
}

int main() {
    SetPriorityClass(GetCurrentProcess(), HIGH_PRIORITY_CLASS);
    double l3   = bench_mem_latency_ns(16, 10000000);
    double dram = bench_mem_latency_ns(128, 10000000);
    double bw   = bench_dram_bw_gbs();
    double vpr  = bench_vprotect_ns();
    TimerStats t1 = bench_timer(10000);
    TimerStats t5 = bench_timer(5000);
    double gbw = -1.0, gtfl = -1.0;
    bench_gpu(gbw, gtfl);

    printf("{\n");
    printf("  \"l3_latency_ns\": %.2f,\n", l3);
    printf("  \"dram_latency_ns\": %.2f,\n", dram);
    printf("  \"dram_read_bw_gbs\": %.2f,\n", bw);
    printf("  \"kernel_vprotect_ns\": %.1f,\n", vpr);
    printf("  \"timer_1ms_avg_ms\": %.3f,\n", t1.avg_ms);
    printf("  \"timer_1ms_max_ms\": %.3f,\n", t1.max_ms);
    printf("  \"timer_1ms_sd_ms\": %.3f,\n", t1.sd_ms);
    printf("  \"timer_05ms_avg_ms\": %.3f,\n", t5.avg_ms);
    printf("  \"timer_05ms_max_ms\": %.3f,\n", t5.max_ms);
    printf("  \"timer_05ms_sd_ms\": %.3f,\n", t5.sd_ms);
    printf("  \"gddr7_stream_bw_gbs\": %.1f,\n", gbw);
    printf("  \"gpu_fp32_tflops\": %.2f\n", gtfl);
    printf("}\n");
    return 0;
}
