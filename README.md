# Slate

Slate is a Windows desktop app for tracking market prices. Open a candlestick chart, organise symbols into watchlist categories, or press **P** to keep just the price above other windows. Slate displays market data and cannot place orders.

![Slate displaying the included historical Apple sample and a watchlist](docs/chart.png)

## Build on another Windows PC

Use Windows 10 or 11 with .NET Framework 4.8 or later. The Windows C# compiler builds the application locally. You can build offline, without Visual Studio, NuGet, Python or a broker account.

1. [Download the source ZIP](https://github.com/RobertasBurskys/Slate/archive/refs/heads/main.zip) and choose **Extract All**.
2. Open the extracted folder and double-click **build.cmd**.
3. Open **bin** and run **Slate.exe**. You can copy this single unsigned executable to another compatible PC.

If you use Git, run these commands in PowerShell instead.

```powershell
git clone https://github.com/RobertasBurskys/Slate.git
Set-Location Slate
.\build.cmd
.\bin\Slate.exe
```

To update a clean clone, close Slate, run `git pull --ff-only`, then run `.\build.cmd` again. A running copy of Slate can lock the output file. Use [Releases](https://github.com/RobertasBurskys/Slate/releases) for versioned downloads.

## Use Slate

| Action | Control |
| --- | --- |
| Search for a symbol | **Ctrl+K** |
| Create a watchlist category | Click the folder with a plus beside **Watchlist** |
| Reorder symbols or categories | Drag a symbol or category heading |
| Move a symbol | Drag it to another category or right-click it |
| Show or hide the watchlist | **W** |
| Switch to a floating price | **P** or **Price only** |
| Return to the chart | Double-click the price, or press **P** or **Esc** with Slate focused |
| Import a local CSV or TSV | **Ctrl+O** or drag the file onto the chart |
| See all shortcuts | **F1** |

![Example floating price from a simulated quote](docs/price.png)

Drag the floating price anywhere on screen. Green and red show the direction of the last change. Amber means there is no recent streaming update. Hover to check the instrument and feed status. A dash means no quote is available. Minimising through Windows pauses streaming.

Only the selected instrument streams. Kraken, biquote and Yahoo Finance coverage, delays and trading hours vary by symbol. The chart above uses the built-in historical sample. The floating price example uses a simulated quote.

## Move your own watchlist

Preferences and drawings stay on your PC. To transfer them, close Slate on both PCs, open `%LOCALAPPDATA%\SlateCharts` in File Explorer and privately copy `preferences.txt` to the same folder on the new PC. Run Slate once first to create the folder. Back up any existing preferences on the destination before replacing them.

## Development

Run `.\Tests\Run.ps1` from PowerShell for indicator, data import, streaming and Windows UI tests. Python 3 enables extra local HTTP fixtures. The app itself has no Python dependency.

See [the user guide](Readme.txt) for chart controls and data sources and [the development notes](DEVELOPMENT.md) for the architecture and verification details.
