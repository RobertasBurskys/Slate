# Building Slate

Open `bin\Slate.exe` to run Slate on Windows with .NET Framework 4.8. To rebuild, close the running app and open PowerShell in the directory containing this file.

```powershell
.\build.ps1
.\Tests\Run.ps1
.\Tests\Bench.ps1
```

Both build commands use `build.cmd` and the Windows C# compiler. The build embeds the icon, sample data and DPI manifest in one x86 executable under `bin`. No package restore or network connection is required to build. Test binaries, screenshots and fixtures go into `bin\Tests`. The optional Python test uses only the standard library.

## Data flow

- Desktop owns the active instrument, selection version and single history request worker. A later selection supersedes pending history. UI changes run on the form thread.
- Feed parses public Kraken and Yahoo responses. Biquote parses broker quotes and history. KrakenLive, Biquote and YahooLive own their WebSocket transports and retry logic. The Yahoo interface is unofficial and can change.
- Streaming queues bursts, merges updates and refreshes the chart. Its 16 ms UI timer runs when messages are pending. Timing depends on Windows scheduling, network delays and upstream event frequency. A bounded queue can discard old events under severe overload. Periodic history refreshes reconcile sampled candles. The renderer is not an order-book or tick recorder.
- Chart, Ink, Chrome and Controls implement WinForms drawing and mouse or keyboard interaction. Studies calculates the overlays. CsvBars reads local files without sending their contents to a server.
- Market implements the symbol catalogue, the historical fallback and the size-limited disk cache. Only the chosen instrument is actively subscribed.

## Slate 1.1.0

- Watchlist, WatchDrag and WatchMenus keep a user's category order and symbol order separate from the market catalogue. The flat watch record migrates on first load. Group records store escaped names, collapse state and ordered codes. Each symbol appears once. Changes replace the preferences file after a complete write.
- PriceWindow temporarily changes the same form into a borderless topmost window. The existing subscription continues, and the app skips indicator updates until the full chart returns. Only the floating position is persisted. A real Windows minimise still pauses the feed.
- The full test run passed on 1 January 2027. WatchTests exercises the sidebar, compact drawer, moving and renaming, duplicate names, deletion, drag cancellation, migration and reopening preferences. PriceWindowTests exercises the toolbar, keyboard, drag bounds, colours, stale and missing quotes, candle rollover and returning to the chart. These tests inject prices and use isolated settings.

## Slate 1.0.1 verification on 1 January 2027

- The numerical, import and feed tests passed. Coverage includes duplicate and malformed responses, session aggregation, 100,001 input rows, 36 simulated HTTP requests and the three simulated streaming transports.
- The UI suite completed 278 offscreen paints at different sizes and DPI settings. It exercised compact RSI, drawing tools, navigation, stream bursts, reconnects, stale callbacks and delayed history on four-minute and five-minute charts. Kraken tests include nanosecond timestamps.
- The 1280 by 720 benchmark started with 499 historical AAPL bars, then injected 1,000 simulated quotes over 250 repaint batches. Process working set measured 40.40 MiB at idle and 40.05 MiB after the burst. Private committed memory was 18.39 and 18.59 MiB respectively. These metrics overlap. The short benchmark ran with the network disconnected and does not establish long-run usage.
- The separate desktop test showed changing BTC/USD prices and Kraken receipt times on the 5m chart. XAUUSD and AAPL loaded history on 4m. Live gold and stock updates, end-to-end latency and long-run stability remain unverified. The executable is unsigned.

## Live verification

Open BTCUSD at 5m and watch for Streaming and a changing receipt time. Open XAUUSD during an active session and inspect the quote time and age. Verify the source changes with the instrument. Exchange symbols can be quiet, delayed or unsupported. If history and the socket are both unavailable, the app shows an error or an explicitly labelled cache or sample. F5 refreshes history. Check the last candle time and compare with the same provider and instrument before relying on prices.

