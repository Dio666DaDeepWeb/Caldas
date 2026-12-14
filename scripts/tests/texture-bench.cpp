// Caldas experimental fork, 2026-12-14. GPL-3.0-or-later.
// Standalone test of the actual shim. No game, window or swap chain.
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <thread>
#include <wrl/client.h>
#include "../../crates/larp-gpu/d3d12ma/shim.cpp"
using Microsoft::WRL::ComPtr;
using Clock = std::chrono::steady_clock;
constexpr UINT64 MiB = 1ull << 20;
static void check(bool valid, const char* message) {
    if (!valid) { std::fprintf(stderr, "FAIL: %s\n", message); std::exit(1); }
}
static D3D12_RESOURCE_DESC image(UINT w, UINT h) {
    D3D12_RESOURCE_DESC d = {};
    d.Dimension = D3D12_RESOURCE_DIMENSION_TEXTURE2D;
    d.Width = w; d.Height = h;
    d.MipLevels = d.DepthOrArraySize = d.SampleDesc.Count = 1;
    d.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    return d;
}
struct Trial {
    Heaps* heaps = nullptr;
    ID3D12Device* device;
    Trial(ID3D12Device* d, IDXGIAdapter* a, UINT flags) : device(d) {
        check(SUCCEEDED(larp_d3d12ma_create(d, a, 32 * MiB, flags, &heaps)), "allocator");
    }
    Trial(const Trial&) = delete;
    ~Trial() {
        for (auto pool : heaps->pools) pool->Release();
        heaps->allocator->Release();
        delete heaps;
    }
    ComPtr<ID3D12Resource> place(D3D12_RESOURCE_DESC d, bool grow, UINT expected) {
        UINT64 bytes = 0, saved = 0;
        UINT how = 0;
        ComPtr<ID3D12Resource> resource;
        auto hr = larp_d3d12ma_texture(heaps, device, &d, D3D12_RESOURCE_STATE_COMMON,
            grow, &resource, &bytes, &how, &saved);
        check(SUCCEEDED(hr) && resource && (expected == UINT_MAX || how == expected), "allocation route");
        check(bytes == d.Width * d.Height * 4 && saved == 0, "allocation size");
        const auto actual = resource->GetDesc();
        if (actual.Alignment == 65536) d.Alignment = 65536;
        check(key_of(&actual) == key_of(&d), "descriptor");
        return resource;
    }
    UINT64 blocks(UINT64 expected) {
        UINT64 all, taken;
        larp_d3d12ma_bytes(heaps, &all, &taken);
        check(taken == expected, "live bytes");
        return all;
    }
    void layout(bool patched, bool grow) {
        {
            std::vector<ComPtr<ID3D12Resource>> live;
            // 4 medium blocks, each with a 2 MiB hole left by streaming.
            for (int i = 0; i < 64; ++i) live.push_back(place(image(512,512), true, 0));
            for (int i = 0; i < 64; i += 16) { live[i].Reset(); live[i+1].Reset(); }
            for (int i = 0; i < 4; ++i)
                live.push_back(place(image(1024,512), grow, patched ? 8 : (!grow && !i ? 1 : 0)));
            auto total = blocks(64*MiB);
            std::printf("gaps=%d grow=%d live_MiB=64 blocks_MiB=%llu\n", patched, grow, total / MiB);
            check(total == (patched ? 64 : 80)*MiB, "fragmented block footprint");
            // Once space runs out, the original class must still grow.
            if (patched) live.push_back(place(image(1024,512), grow, grow ? 0 : 1));
            auto big = place(image(2048,1024), grow, patched ? 8 : (grow ? 0 : 1));
            UINT64 heap, taken, size;
            larp_d3d12ma_where(heaps, big.Get(), &heap, &taken, &size);
            check(heap && size == (patched ? 16 : 32)*MiB, "actual owner pool");
            auto rt = image(1024,512);
            rt.Flags = D3D12_RESOURCE_FLAG_ALLOW_RENDER_TARGET;
            auto separate = place(rt, true, 0);
            larp_d3d12ma_where(heaps, separate.Get(), &heap, &taken, &size);
            check(heap && size == 32*MiB && taken == 2*MiB, "RT isolated");
        }
        blocks(0);
        check(heaps->taken.empty(), "empty occupancy records");
    }
    void churn(unsigned seed, const char* mode) {
        std::vector<ComPtr<ID3D12Resource>> live(192);
        std::vector<UINT64> sizes(live.size());
        UINT64 peak = 0, used = 0, sum = 0, samples = 0;
        unsigned state = seed;
        auto roll = [&]() {
            state ^= state << 13; state ^= state >> 17; state ^= state << 5;
            return state;
        };
        auto start = Clock::now();
        for (int i = 0; i < 8192; ++i) {
            auto slot = roll() % live.size();
            unsigned x = roll() % 100;
            // 256 KiB through 8 MiB, skewed toward smaller resources.
            unsigned power = x<45 ? 0 : x<70 ? 1 : x<85 ? 2 : x<94 ? 3 : x<99 ? 4 : 5;
            auto desc = image(256u << ((power+1)/2), 256u << (power/2));
            live[slot].Reset();
            used -= sizes[slot];
            sizes[slot] = desc.Width * desc.Height * 4;
            used += sizes[slot];
            live[slot] = place(desc, true, UINT_MAX);
            if (i%32 == 31) {
                auto reserved = blocks(used);
                peak = (std::max)(peak, reserved);
                sum += reserved;
                ++samples;
            }
        }
        auto ms = std::chrono::duration<double, std::milli>(Clock::now()-start).count();
        live.clear();
        blocks(0);
        check(heaps->taken.empty(), "churn cleanup");
        std::printf("seed=%u mode=%s peak_MiB=%llu mean_MiB=%.2f elapsed_ms=%.3f\n",
            seed, mode, peak/MiB, double(sum)/samples/MiB, ms);
    }
    double lookups(size_t count) {
        D3D12_RESOURCE_DESC desc[16];
        for (unsigned i = 0; i < 16; ++i) desc[i] = image(64u << (i%4), 64u << (i/4));
        UINT64 sum = 0;
        auto begin = Clock::now();
        for (size_t i = 0; i < count; ++i) {
            const auto& d = desc[i%16];
            sum += allocation_info(heaps, device, &d).SizeInBytes;
        }
        double ns = std::chrono::duration<double, std::nano>(Clock::now()-begin).count();
        UINT64 expected = 0;
        for (auto& d : desc) expected += ask_device(device, &d).SizeInBytes;
        check(count % 16 == 0 && sum == expected * (count / 16), "lookup checksum");
        return ns / count;
    }
};
int main() {
    ComPtr<IDXGIFactory4> factory;
    ComPtr<IDXGIAdapter1> adapter;
    ComPtr<ID3D12Device> device;
    check(SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&factory))), "factory");
    check(SUCCEEDED(factory->EnumAdapters1(0, &adapter)), "adapter");
    DXGI_ADAPTER_DESC1 card = {};
    check(SUCCEEDED(adapter->GetDesc1(&card)), "adapter description");
    std::printf("adapter=%ls\n", card.Description);
    check(SUCCEEDED(D3D12CreateDevice(adapter.Get(), D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(&device))), "device");
    Trial base(device.Get(), adapter.Get(), 3), fork(device.Get(), adapter.Get(), 15);
    {
        // Deliberately exceed the 64 slots and compare each result
        // with the driver, including alignment.
        std::vector<std::thread> readers;
        for (unsigned t = 0; t < 4; ++t) {
            readers.emplace_back([&, t] {
                for (unsigned k = 0; k < 4096; ++k) {
                    unsigned x = (k + t) % 257;
                    auto desc = image(64 + x * 4, 64 + (x % 16) * 32);
                    desc.MipLevels = 1 + x%4;
                    auto want = ask_device(device.Get(), &desc);
                    auto got = allocation_info(fork.heaps, device.Get(), &desc);
                    check(want.SizeInBytes != UINT64_MAX && want.SizeInBytes == got.SizeInBytes &&
                          want.Alignment == got.Alignment, "concurrent lookup");
                }
            });
        }
        for (auto& worker : readers) worker.join();
        std::puts("parallel_queries=16384 matched_device=1");
    }
    base.layout(false, true);
    fork.layout(true, true);
    Trial basePressure(device.Get(), adapter.Get(), 3), forkPressure(device.Get(), adapter.Get(), 15);
    basePressure.layout(false, false);
    forkPressure.layout(true, false);
    base.lookups(16000); fork.lookups(16000);
    for (int i = 0; i < 12; ++i) {
        double a, b;
        if (i%2) { b = fork.lookups(1000000); a = base.lookups(1000000); }
        else { a = base.lookups(1000000); b = fork.lookups(1000000); }
        std::printf("round=%d base_ns=%.3f fork_ns=%.3f\n", i+1, a, b);
    }
    for (unsigned seed = 1; seed <= 8; ++seed) {
        if (seed%2) { base.churn(seed, "base"); fork.churn(seed, "fork"); }
        else { fork.churn(seed, "fork"); base.churn(seed, "base"); }
    }
    check(SUCCEEDED(device->GetDeviceRemovedReason()), "device removed");
    std::puts("PASS");
}
