// shown: when each frame the game hands over is really shown on the screen (Windows, Direct3D 11). A development tool for Smooth
// Running's clock (2026-11-30): movement looks even when the game's clock goes on, from one frame to the next, by just the time
// between the two frames' being shown, and neither Unity 2019.4 nor anything a mod can ask it says when a frame is shown.
//
// How: the place in DXGI's own table where every swap chain's Present is found is pointed here (and put back at the end), so each
// frame's handing over is noted on the thread that does it, with the time before and after and what DXGI says then of the frames
// already shown (GetFrameStatistics: which hand-over was the last shown, at which of the screen's refreshes, and when that was;
// it has them for a window drawn by flipping, and for a full screen). The game gives its frame's number through a plugin event
// (sh_event) queued with the frame's drawing, so a hand-over can be matched to the game's frame. sh_take writes it all out.
//
// Built for the development build only (tools/dev/windows/shown.sh), into ~/.ksp-ai-bridge/, and never into any mod's download.
#define COBJMACROS
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <dxgi.h>
#include <stdio.h>

#define EXPORT __declspec(dllexport)
#define MOST 40000

typedef HRESULT (STDMETHODCALLTYPE *PresentFn)(IDXGISwapChain *, UINT, UINT);

typedef struct
{
    int frame;                                  // the game's own number of it
    LONGLONG before, after;                     // when it was handed over, and when that was done
    UINT count;                                 // which hand-over of the swap chain's this was
    UINT shownCount, shownRefresh, syncRefresh; // the last one shown, the refresh it was shown at, and the last refresh timed
    LONGLONG syncAt;                            // when that was
    UINT interval, flags;
    HRESULT said, stats;
} Noted;

static Noted *noted;
static volatile LONG count;
static volatile int on, frame = -1;
static PresentFn was;
static void **slot;

static HRESULT STDMETHODCALLTYPE Presents(IDXGISwapChain *chain, UINT interval, UINT flags)
{
    LARGE_INTEGER a, b;
    QueryPerformanceCounter(&a);
    HRESULT hr = was(chain, interval, flags);
    QueryPerformanceCounter(&b);
    if (on && !(flags & DXGI_PRESENT_TEST))
    {
        LONG n = InterlockedIncrement(&count) - 1;
        if (n < MOST)
        {
            Noted *x = &noted[n];
            x->frame = frame;
            x->before = a.QuadPart;
            x->after = b.QuadPart;
            x->interval = interval;
            x->flags = flags;
            x->said = hr;
            IDXGISwapChain_GetLastPresentCount(chain, &x->count);
            DXGI_FRAME_STATISTICS s;
            ZeroMemory(&s, sizeof s);
            x->stats = IDXGISwapChain_GetFrameStatistics(chain, &s);
            x->shownCount = s.PresentCount;
            x->shownRefresh = s.PresentRefreshCount;
            x->syncRefresh = s.SyncRefreshCount;
            x->syncAt = s.SyncQPCTime.QuadPart;
        }
    }
    return hr;
}

static void __stdcall Event(int id) { frame = id; }
/// The plugin event that says which frame is being drawn (its id is the frame's number).
EXPORT void *sh_event(void) { return (void *)Event; }

/// Where Present stands in DXGI's table, from a swap chain made for a moment for a window nobody sees.
static void **Slot(void)
{
    void **found = NULL;
    HWND window = CreateWindowExA(0, "STATIC", "", WS_OVERLAPPED, 0, 0, 16, 16, NULL, NULL, GetModuleHandleA(NULL), NULL);
    if (window == NULL) return NULL;
    DXGI_SWAP_CHAIN_DESC d;
    ZeroMemory(&d, sizeof d);
    d.BufferCount = 2;
    d.BufferDesc.Width = d.BufferDesc.Height = 16;
    d.BufferDesc.Format = DXGI_FORMAT_R8G8B8A8_UNORM;
    d.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    d.OutputWindow = window;
    d.SampleDesc.Count = 1;
    d.Windowed = TRUE;
    d.SwapEffect = (DXGI_SWAP_EFFECT)4;     // (DXGI_SWAP_EFFECT_FLIP_DISCARD)
    IDXGISwapChain *chain = NULL;
    ID3D11Device *device = NULL;
    HRESULT hr = D3D11CreateDeviceAndSwapChain(NULL, D3D_DRIVER_TYPE_HARDWARE, NULL, 0, NULL, 0, D3D11_SDK_VERSION, &d, &chain, &device, NULL, NULL);
    if (SUCCEEDED(hr) && chain != NULL) found = &((void **)chain->lpVtbl)[8];
    if (chain != NULL) IDXGISwapChain_Release(chain);
    if (device != NULL) ID3D11Device_Release(device);
    DestroyWindow(window);
    return found;
}

static int Put(void *what)
{
    DWORD old;
    if (!VirtualProtect(slot, sizeof(void *), PAGE_READWRITE, &old)) return 0;
    InterlockedExchangePointer((PVOID volatile *)slot, what);
    VirtualProtect(slot, sizeof(void *), old, &old);
    return 1;
}

/// Begin noting, afresh. Gives 1, or 0 if Present was not found or could not be reached.
EXPORT int sh_start(void)
{
    if (noted == NULL) noted = (Noted *)VirtualAlloc(NULL, sizeof(Noted) * MOST, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    if (noted == NULL) return 0;
    on = 0;
    count = 0;
    if (slot == NULL) slot = Slot();
    if (slot == NULL) return 0;
    if (*slot != (void *)Presents)
    {
        was = (PresentFn)*slot;
        if (!Put((void *)Presents)) return 0;
    }
    on = 1;
    return 1;
}

/// Stop noting, and give Present back if nobody else has taken its place since (else it is left going through here, unnoted).
EXPORT int sh_stop(void)
{
    on = 0;
    if (slot == NULL || *slot != (void *)Presents) return 0;
    return Put((void *)was);
}

/// Write all that was noted: a line a hand-over, times as the performance counter has them. Gives how many, or -1.
EXPORT int sh_take(const char *path)
{
    FILE *f = fopen(path, "w");
    if (f == NULL) return -1;
    LARGE_INTEGER frequency;
    QueryPerformanceFrequency(&frequency);
    LONG n = count < MOST ? count : MOST;
    fprintf(f, "# frame before after count shownCount shownRefresh syncRefresh syncAt interval flags said stats; %lld counts a second\n", (long long)frequency.QuadPart);
    for (LONG k = 0; k < n; k++)
    {
        Noted *x = &noted[k];
        fprintf(f, "%d %lld %lld %u %u %u %u %lld %u %u %08lx %08lx\n", x->frame, (long long)x->before, (long long)x->after, x->count, x->shownCount, x->shownRefresh, x->syncRefresh,
                (long long)x->syncAt, x->interval, x->flags, (unsigned long)x->said, (unsigned long)x->stats);
    }
    fclose(f);
    return (int)n;
}
