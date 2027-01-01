# Building Slate

The target is a Windows desktop with .NET Framework 4.8. Open PowerShell in the directory containing this file.

```powershell
.\build.ps1
.\Tests\Run.ps1
.\Tests\Bench.ps1
```

The build uses the Windows C# compiler. It embeds the icon, sample data and DPI manifest in one x86 executable under `bin`. There are no NuGet packages, web runtimes, external services needed to compile, or locally stored secrets. The optional Python test uses only the standard library. The source package includes a Git bundle. To recover its history in a fresh checkout, run `git clone Slate.bundle Slate-checkout` from the extracted directory.

## Data flow

- Desktop owns the active instrument, selection version and single history request worker. A later selection supersedes pending history. UI changes run on the form thread.
- Feed parses public Kraken and Yahoo responses. Biquote parses broker quotes and history. KrakenLive, Biquote and YahooLive own their WebSocket transports and retry logic. The Yahoo interface is unofficial and can change.
- Streaming queues bursts, merges updates and refreshes the chart. Its 16 ms UI timer runs when messages are pending. Timing depends on Windows scheduling, network delays and upstream event frequency. A bounded queue can discard old events under severe overload. Periodic history refreshes reconcile sampled candles. The renderer is not an order-book or tick recorder.
- Chart, Ink, Chrome and Controls implement WinForms drawing and mouse or keyboard interaction. Studies calculates the overlays. CsvBars reads local files without sending their contents to a server.
- Market implements the symbol catalogue, the historical fallback and the size-limited disk cache. Only the chosen instrument is actively subscribed.

## Checks on the packaged build

- The numerical, import and feed tests passed. Coverage includes duplicate and malformed responses, session aggregation, 100,001 input rows, 36 simulated HTTP requests and the three simulated streaming transports.
- The UI suite completed 276 offscreen paints at different sizes and DPI settings. It also exercised drawing tools, chart navigation, stream bursts, stale callbacks, delayed history reconciliation and four-minute volume replacement.
- The benchmark runs a normal WinForms message loop with an offscreen window and forces full paints into a 1280 by 720 WinForms back buffer. It starts on 499 historical AAPL bars and then injects 1,000 simulated quotes over 250 repaint batches. The last run measured 36.72 MiB of process working set at idle and 37.46 MiB after the burst. Private committed memory was 16.46 and 17.20 MiB respectively. The two metrics overlap. Do not sum them. This is a short Windows test, not a long-run bound. Results vary with machine, display resolution and data frequency.
- Network restrictions in the build environment prevented direct contact with the live feeds. The benchmark covers disconnected retry and simulated activity. End-to-end delivery, latency, long-run memory, provider access and current symbol availability need confirmation on an internet-connected Windows machine. No code signing certificate is included.

## Live verification

Open BTCUSD at 5m and watch for Streaming and a changing receipt time. Open XAUUSD during an active session and inspect the quote time and age. Verify the source changes with the instrument. Exchange symbols can be quiet, delayed or unsupported. If history and the socket are both unavailable, the app shows an error or an explicitly labelled cache or sample. F5 refreshes history. Check the last candle time and compare with the same provider and instrument before relying on prices.

