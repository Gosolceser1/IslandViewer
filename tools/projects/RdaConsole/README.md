# RdaConsole

Console/explorer for the game's own RDA archives. It reads the real files under
`<game>\maindata` with the same reader the editor uses
(`IslandEditor.Formats.Archive`: `RdaFileSystem`, `RdaArchive`, `RdaMemberReader`).
Nothing is copied to `rda-resources` first, so what the console sees is exactly what the
game ships.

## Build

```powershell
dotnet build tools\projects\RdaConsole\RdaConsole.csproj -c Release -p:Platform=x64
```

The executable is `tools\projects\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe`.

## Commands

```powershell
$rda = "tools\projects\RdaConsole\bin\x64\Release\net10.0\RdaConsole.exe"
$game = "C:\Program Files (x86)\Steam\steamapps\common\Anno 1800"

& $rda archives  $game
& $rda info      $game                 # entries / stored / plain bytes per archive
& $rda list      $game water --all     # entry paths containing "water"
& $rda find      $game "*ambientsettings*"
& $rda read      $game "data/config/engine/ambientsettings/local/moderate_01.xml"
& $rda read      $game "data/config/engine/ambientsettings/local/moderate_01.xml" out.xml
& $rda extract   $game "data/config/engine/ambientsettings" .\ambients
& $rda verify    $game data/config     # read every entry under the prefix
& $rda verify    $game                 # read every entry of every archive
```

`verify` exits with code 1 and prints `FAIL <path>: <reason>` if any entry cannot be
read/decompressed. A clean run means every file of the retail install is readable by the
editor's own RDA code.
