SLATE   /   Desktop charts                                    1.1.0

GET STARTED

Open bin and double-click Slate.exe. The app is for Windows 10/11
with .NET Framework 4.8. No installer, browser, sign-in or API key is
required. The executable is unsigned. It runs as the current user.

On first launch Slate opens BTC/USD at 5 minutes. A candle updates during
those five minutes. Look at the status bar for the data source and age.
The last candle can still change. A green Streaming label requires a
recent update. Check the timestamp, especially around market closures.

Press Ctrl+K and type a ticker. Use the watchlist + to save a favourite.
Hover over a row and click its x to remove it. Use the ellipsis menu to
toggle streaming or inspect connection status. F5 requests fresh history.
Minimising disconnects the stream and pauses automatic history refreshes.
Restoring subscribes again. Closing saves your symbol and preferences.

WATCHLIST

Use the folder with a + beside Watchlist to create a category. Use the +
beside a category to add a symbol or move one there. Drag rows to change
their order or move them between categories. Right-click a symbol for a
list of destinations. Each symbol has one place in the watchlist.

Drag category headings to rearrange them. Click a heading to fold or
expand it. Its three-dot menu lets you rename or delete the category.
Deleting a category keeps the symbols. Slate remembers the layout.
Press W to show or hide the list, including on narrow windows.

PRICE ONLY

Choose Price only on the toolbar or press P. The current instrument's
price stays above other windows and continues updating. Drag the number
to position it. Double-click it or press P or Esc with Slate focused to
return to the chart. Slate remembers where you put the small window.

Green and red show the last price direction. Amber means there is no
recent streaming update. Hover to check the symbol and status. A dash
means no quote is available, including sample charts and local files.
Provider delays and market hours apply in both views.

PRICE SOURCES

Kraken   /   BTCUSD, ETHUSD, SOLUSD, XRPUSD, BTC-EUR and other pairs
The Kraken public WebSocket publishes candle updates on trade events.
The status bar shows the time the update arrived at this computer.
Kraken prices reflect that exchange only.

biquote   /   XAUUSD, EURUSD, GBPUSD, USDJPY, US500, USTEC, US30
These are indicative, sampled broker mid prices. Multiple quotes can
arrive within one second. Some upstream changes may be omitted. Tick
volume counts updates. It does not measure exchange trade size. The
timestamp is the provider's UTC quote time. Index and equity CFDs have
their own prices. You can search for AAPL.CFD or NVDA.CFD. Use BQ. plus
a supported symbol for other broker quotes, for example BQ.AMZN.

Yahoo Finance   /   AAPL, MSFT, NVDA, SPY, SPX, NDX, FTSE, GC=F
Slate uses unofficial chart and pricing interfaces for personal use.
Availability, delays and market hours vary by symbol. Exchanges may
delay quotes. Some tickers have history with no streaming coverage.
Yahoo price updates are sampled. Volume comes from historical refreshes.
Search GC=F for gold futures and XAUUSD for indicative spot gold.
The two prices can differ. SPX and US500 are also distinct instruments.

Only the selected symbol is subscribed. The watchlist is for navigation.
Slate accepts price messages as they arrive and groups rapid updates for
redrawing. The display has no 30-second quote timer. Historical bars are
requested separately to seed and reconcile a chart. If the socket goes
quiet, Slate checks available history periodically. Connections retry
with backoff. A fresh socket connection alone never earns a live label.
The app is a chart viewer. It does not place trades. Free sources do not
guarantee tick completeness, availability, accuracy or exchange latency.

OFFLINE AND IMPORT

If a connection fails, a previously downloaded chart may appear with
a Cached badge. With no data you can retry, open a local file, or select
the AAPL sample. The built-in Apple daily sample ends 16 February 2017,
uses unadjusted historical prices as recorded then, and is clearly marked.
Fresh Apple daily history replaces the sample if available.

Use Ctrl+O or drop a CSV or TSV file into the window. Supported columns
include time, open, high, low, close and optional volume. Use an ISO
date, ISO timestamp with an offset or Unix seconds or milliseconds.
Times without a timezone are treated as UTC. For MT5 exports the broker
clock is preserved and tick volume is preferred. Slate infers the interval
from the common timestamp gap and retains up to 5,000 recent candles.
F5 reloads a local file. Select a watchlist symbol to resume online data.

CHART CONTROLS

Wheel                 Zoom around the pointer
Drag chart            Pan through the loaded history
Drag right axis       Adjust vertical scale
Double-click axis     Return to automatic scaling
Home / End            Reset view / jump to the newest candles
C / I                 Toggle line and candle styles / indicators
T / H / M             Trend line / horizontal level / measure
Two clicks            Set the endpoints of a line or measurement
Esc / right-click     Cancel a drawing or close a menu
Ctrl+Z                Undo a drawing
F / W                 Focus mode / toggle watchlist
P                     Switch between chart and floating price
F1                    Shortcuts

Intervals include 1m, 4m, 5m, 15m, 30m, 1h, 4h and daily. Four-minute
bars are built from one-minute data. Some feeds offer only a short history.
Range buttons fit the chosen period within available bars. All labels
are in UTC. EMA 20, SMA 50 and RSI 14 use closing prices. Daily VWAP
resets at midnight UTC and needs intraday volume. A "VWAP (partial)"
label means the first loaded day starts after midnight. The calculation
only includes loaded bars. On biquote the weights are tick counts.

LOCAL DATA

Settings, online chart drawings and a cache of up to 16 recent series
are kept in %LOCALAPPDATA%\SlateCharts. Imported files are read locally
and are not sent to data providers. Local-file drawings last one session.
The app sends the selected symbol to its market data provider over HTTPS
and secure WebSockets. No broker credentials or trading permissions.

SOURCES

https://docs.kraken.com/exchange/api-reference/spot-websocket-v2/ohlc
https://docs.kraken.com/api-reference/market-data/get-ohlc-data
https://biquote.io/docs/
https://help.yahoo.com/kb/SLN2310.html
https://github.com/ranaroussi/yfinance/blob/main/yfinance/live.py
The historical sample is derived from the Apple OHLCV dataset at
https://github.com/plotly/datasets/blob/master/finance-charts-apple.csv
Dates run from 26 February 2015 to 16 February 2017. Prices rounded to cents.

