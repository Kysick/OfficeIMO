# Local OfficeIMO packages

This folder is a local NuGet feed for Excel conversion without installing the
official OfficeIMO packages. It contains the Excel engine, the PDF/HTML/CSV
adapters, and every OfficeIMO package those adapters depend on:

| Need | Package |
| --- | --- |
| XLSX/XLS engine, native XLS output | `OfficeIMO.Excel` |
| XLSX to PDF | `OfficeIMO.Excel.Pdf` |
| XLSX to HTML | `OfficeIMO.Excel.Html` |
| XLSX to CSV | `OfficeIMO.Excel.Csv` |

The current packages use version `4.0.0-local.6` and include the Excel HTML
`IncludeHeading` / `IncludeSheetHeadings` options, worksheet column widths in
the HTML table, the `AllowTextOverflow` text-overflow option, and the
`DropUnsupportedXlsContent` native-XLS option. This version also uses the
patched `System.Text.Json` 10.0.16 and `System.Text.Encoding.CodePages` 10.0.16
packages for the netstandard2.0 and .NET Framework builds. See
[SECURITY-AUDIT.md](SECURITY-AUDIT.md) for the review findings, dependency
evidence and host-side controls.

## Consume on another machine

1. Clone or pull this repository.
2. Add a `nuget.config` to the consumer solution. Replace the feed path with the
   absolute path to this folder on that machine:

```xml
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
    <add key="officeimo-local" value="C:\path\to\OfficeIMO\local-nuget" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="officeimo-local">
      <package pattern="OfficeIMO.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
```

The source mapping keeps every `OfficeIMO.*` package on this local feed, so a
missing package fails the restore instead of silently taking an official one
from nuget.org. Third-party packages (AngleSharp, System.Memory, and the BCL
packages) still come from nuget.org.

3. Reference the adapters you need with the local version:

```xml
<PackageReference Include="OfficeIMO.Excel" Version="4.0.0-local.6" />
<PackageReference Include="OfficeIMO.Excel.Pdf" Version="4.0.0-local.6" />
<PackageReference Include="OfficeIMO.Excel.Html" Version="4.0.0-local.6" />
<PackageReference Include="OfficeIMO.Excel.Csv" Version="4.0.0-local.6" />
```

The package hashes are listed in `SHA256SUMS.txt`. Verify a checkout before
restoring it when the feed is used in a controlled environment:

```powershell
Get-Content .\local-nuget\SHA256SUMS.txt | ForEach-Object {
    $hash, $file = $_ -split '\s+', 2
    $actual = (Get-FileHash (Join-Path .\local-nuget $file) -Algorithm SHA256).Hash
    if ($actual -ne $hash) { throw "Hash mismatch: $file" }
}
```

4. Restore with the new configuration, for example
   `dotnet restore --configfile nuget.config`.

## XLSX to legacy XLS

```csharp
using OfficeIMO.Excel;

using var workbook = ExcelDocument.Load("input.xlsx");
workbook.Save("output.xls", new ExcelSaveOptions {
    Format = ExcelFileFormat.Xls,
    DropUnsupportedXlsContent = true
});
```

`DropUnsupportedXlsContent` keeps editable cells, supported formulas, styles,
merges and hyperlinks, and drops features that BIFF8 cannot store: Excel
tables, drawings, charts, images, chart sheets and unsupported worksheet
extensions. Unsupported font and style metadata is ignored or falls back to the
default style instead of failing the whole workbook. Without the flag the
strict preflight still rejects those features with `NotSupportedException`.
Formula grammar the native XLS writer cannot encode, such as structured table
references like `SUM(Sales[Amount])`, still fails the save.

## Rebuild the feed

Run the pack script from the repository root:

```powershell
./Build/Build-LocalPackages.ps1 -Version 4.0.0-local.7
```

The script packs all ten packages with the same version, so their nuspec
dependencies point at the local feed instead of nuget.org. Use .NET SDK
10.0.405 or newer; older SDKs cannot load the repository's PowerForge
source generator. Pass `-Dotnet` when the correct SDK is not the one on PATH.

Increment the version whenever you repack. NuGet caches packages by identity and
version, so reusing a version on another machine requires clearing that package
from its global packages folder.
