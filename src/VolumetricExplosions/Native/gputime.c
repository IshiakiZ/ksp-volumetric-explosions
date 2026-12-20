// (p243, 2026-12-19) The smoke's picture pass timed on the graphics card's own clock, for the frame-rate guard
// (Flight.Draw, Fluid/CardClock.cs), with Direct3D 11 on Windows: two timestamps round the pass inside a disjoint query,
// asked for on Unity's render thread (GL.IssuePluginEvent with gt_event's function: 1 before the pass, 2 after it) and
// read back frames later without waiting (GetData with D3D11_ASYNC_GETDATA_DONOTFLUSH, at every event until they are
// ready). Until then the guard made the processor wait for the card before the pass and after it (Atlas.Sync), and the
// frame it timed and the next were two to four frames long: 55 to 130 ms every two to sixteen seconds wherever frames
// were over 13 ms (METHOD.md p165, p168, p243).
// The device is the one a texture of the game's was made on: gt_setup takes its native pointer (an ID3D11Resource) on the
// game's main thread, and the render thread takes the device from it at its first event. The main thread only hands that
// pointer over and reads the times; all that is asked of the device's context is asked on the render thread, Unity's own.
// A file of its own (vfxgrid.c takes none of Windows' headers), built with vfxgrid.c into the one library (native.sh).
#define COBJMACROS
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <d3d11.h>
#include <string.h>

#define GT_SETS 8

static void *volatile gtGiven;                         // the texture gt_setup handed over, not yet taken
static ID3D11DeviceContext *gtContext;                 // the device's own (immediate) context, once taken
static ID3D11Query *gtSpan[GT_SETS], *gtFrom[GT_SETS], *gtTo[GT_SETS];
static int gtState[GT_SETS];                            // 0 free, 1 begun, 2 ended (its data awaited), 3 ended, to be dropped
static int gtOrder[GT_SETS], gtNext, gtNewest;          // the order each was begun in, and the newest whose time was given
static int gtBegun = -1;                                // the set begun and not yet ended
static volatile LONG gtCount;                           // times given so far
static volatile LONG gtBits;                            // the newest, ms, a float's bits
static volatile LONG gtBroken;                          // 1: the queries could not be made; nothing more is asked

static void gt_free(void)
{
    for (int i = 0; i < GT_SETS; i++)
    {
        if (gtSpan[i]) { ID3D11Query_Release(gtSpan[i]); gtSpan[i] = NULL; }
        if (gtFrom[i]) { ID3D11Query_Release(gtFrom[i]); gtFrom[i] = NULL; }
        if (gtTo[i]) { ID3D11Query_Release(gtTo[i]); gtTo[i] = NULL; }
    }
}

// Whether the queries are made (made now, at the render thread's first event after gt_setup).
static int gt_ready(void)
{
    if (gtContext) return 1;
    if (gtBroken) return 0;
    ID3D11Resource *given = (ID3D11Resource *)InterlockedExchangePointer((PVOID volatile *)&gtGiven, NULL);
    if (!given) return 0;
    ID3D11Device *dev = NULL;
    ID3D11Resource_GetDevice(given, &dev);
    if (!dev) { InterlockedExchange(&gtBroken, 1); return 0; }
    D3D11_QUERY_DESC d;
    memset(&d, 0, sizeof d);
    int made = 1;
    for (int i = 0; i < GT_SETS && made; i++)
    {
        d.Query = D3D11_QUERY_TIMESTAMP_DISJOINT;
        if (FAILED(ID3D11Device_CreateQuery(dev, &d, &gtSpan[i]))) made = 0;
        d.Query = D3D11_QUERY_TIMESTAMP;
        if (made && FAILED(ID3D11Device_CreateQuery(dev, &d, &gtFrom[i]))) made = 0;
        if (made && FAILED(ID3D11Device_CreateQuery(dev, &d, &gtTo[i]))) made = 0;
    }
    ID3D11DeviceContext *context = NULL;
    if (made) ID3D11Device_GetImmediateContext(dev, &context);
    ID3D11Device_Release(dev);                          // (the context holds the device)
    if (!context) { gt_free(); InterlockedExchange(&gtBroken, 1); return 0; }
    gtContext = context;
    return 1;
}

// The times of the ended sets whose data have come, given (the newest kept); none waited for.
static void gt_collect(void)
{
    for (int i = 0; i < GT_SETS; i++)
    {
        if (gtState[i] < 2) continue;
        D3D11_QUERY_DATA_TIMESTAMP_DISJOINT span;
        UINT64 from = 0, to = 0;
        if (ID3D11DeviceContext_GetData(gtContext, (ID3D11Asynchronous *)gtSpan[i], &span, sizeof span, D3D11_ASYNC_GETDATA_DONOTFLUSH) != S_OK) continue;
        if (ID3D11DeviceContext_GetData(gtContext, (ID3D11Asynchronous *)gtFrom[i], &from, sizeof from, D3D11_ASYNC_GETDATA_DONOTFLUSH) != S_OK) continue;
        if (ID3D11DeviceContext_GetData(gtContext, (ID3D11Asynchronous *)gtTo[i], &to, sizeof to, D3D11_ASYNC_GETDATA_DONOTFLUSH) != S_OK) continue;
        int drop = gtState[i] == 3;
        gtState[i] = 0;
        // (a span the card's clock changed its rate in is no measure; nor one older than the newest given)
        if (drop || span.Disjoint || span.Frequency == 0 || to < from || gtOrder[i] < gtNewest) continue;
        float ms = (float)((double)(to - from) * 1000.0 / (double)span.Frequency);
        LONG bits;
        memcpy(&bits, &ms, sizeof bits);
        gtNewest = gtOrder[i];
        InterlockedExchange(&gtBits, bits);
        InterlockedIncrement(&gtCount);
    }
}

// Unity's render thread's event (GL.IssuePluginEvent): 1 the pass begins, 2 it has ended, anything else only collects.
static void __stdcall gt_on_event(int id)
{
    if (!gt_ready()) return;
    gt_collect();
    if (id == 1)
    {
        if (gtBegun >= 0)
        {
            // (begun and never ended, the pass's drawing having stopped: ended now, its time to be dropped)
            ID3D11DeviceContext_End(gtContext, (ID3D11Asynchronous *)gtTo[gtBegun]);
            ID3D11DeviceContext_End(gtContext, (ID3D11Asynchronous *)gtSpan[gtBegun]);
            gtState[gtBegun] = 3;
            gtBegun = -1;
        }
        int i = -1;
        for (int k = 0; k < GT_SETS; k++)
            if (gtState[k] == 0) { i = k; break; }
        if (i < 0) return;                              // (all still awaited: this pass is not timed)
        ID3D11DeviceContext_Begin(gtContext, (ID3D11Asynchronous *)gtSpan[i]);
        ID3D11DeviceContext_End(gtContext, (ID3D11Asynchronous *)gtFrom[i]);
        gtState[i] = 1;
        gtOrder[i] = ++gtNext;
        gtBegun = i;
    }
    else if (id == 2 && gtBegun >= 0)
    {
        ID3D11DeviceContext_End(gtContext, (ID3D11Asynchronous *)gtTo[gtBegun]);
        ID3D11DeviceContext_End(gtContext, (ID3D11Asynchronous *)gtSpan[gtBegun]);
        gtState[gtBegun] = 2;
        gtBegun = -1;
    }
}

// A texture of the game's (its native pointer: an ID3D11Resource): the device the times are taken on is its own.
__declspec(dllexport) void gt_setup(void *texture)
{
    if (texture) InterlockedExchangePointer((PVOID volatile *)&gtGiven, texture);
}

// The function GL.IssuePluginEvent is to call.
__declspec(dllexport) void *gt_event(void)
{
    return (void *)gt_on_event;
}

// The newest time measured, ms, into *ms, and how many have been measured so far (one more is a new one); -1 if the
// queries could not be made.
__declspec(dllexport) int gt_take(float *ms)
{
    if (gtBroken) return -1;
    LONG count = gtCount, bits = gtBits;
    memcpy(ms, &bits, sizeof bits);
    return (int)count;
}
