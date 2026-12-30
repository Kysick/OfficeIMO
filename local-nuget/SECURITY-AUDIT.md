# Security review: local OfficeIMO package feed

- Date: 2026-12-30
- Scope: the 10 packages in this folder, version `4.0.0-local.6`
- Source revision of the packed assemblies: `9c712b9f8cfe5728334cca1f5d7b1056d4dc8adf`
- Intended use: XLSX to PDF, XLS, HTML and CSV conversion in a closed project

This is a source and package review, not a penetration test or a formal security
certification. It records the evidence collected and the controls the consuming
application still has to apply.

## Verdict

The XLSX-to-output conversion path does not contain telemetry, outbound network
calls, process launches, script engines or dynamic assembly loading. No known
vulnerable NuGet dependency remains in either the `net10.0` or `netstandard2.0`
dependency graph of version `4.0.0-local.6`.

The packages do contain explicit APIs for URL loading, remote image authoring
and opening a saved file in the operating system's associated application.
Those APIs are not called by the conversion methods, but they are present in the
same assemblies. Do not call them with untrusted input. See the residual-risk
section below.

Version `4.0.0-local.6` keeps the opt-in `ExcelSaveOptions.DropUnsupportedXlsContent`
flag. It is a lossy native XLS export path: unsupported tables, drawings,
charts, images and chart sheets are dropped while supported cells, formulas and
layout are written. Unsupported font and style metadata is ignored or falls back
to the default style. It also preserves authored worksheet column widths in the
semantic HTML table through a `<colgroup>` and `table-layout:fixed`, and adds the
opt-in `ExcelHtmlExportOptions.AllowTextOverflow` callback so selected
left-aligned text cells can overflow into empty columns on the right. None of
these changes add network, process or dynamic-loading code.

## Packages in scope

| Package | Role |
| --- | --- |
| `OfficeIMO.Core` | Shared document, drawing, image, font, XML and package primitives |
| `OfficeIMO.Csv` | CSV reader and writer |
| `OfficeIMO.Excel` | XLSX/XLS engine and native XLS writer |
| `OfficeIMO.Excel.Pdf` | XLSX to PDF |
| `OfficeIMO.Excel.Html` | XLSX to HTML |
| `OfficeIMO.Excel.Csv` | XLSX to CSV |
| `OfficeIMO.Pdf` | PDF writer used by the Excel PDF adapter |
| `OfficeIMO.Html` | HTML model and resource helpers used by the Excel HTML adapter |
| `OfficeIMO.Html.Core` | HTML document and CSS primitives |
| `OfficeIMO.Html.AngleSharp` | AngleSharp provider for the HTML engine |

All packages declare the MIT license. `OfficeIMO.Core` and `OfficeIMO.Pdf` ship
their embedded third-party notices and license texts. The other packages do not
embed third-party binaries; the AngleSharp and Microsoft BCL packages are
restored as NuGet dependencies.

Package integrity files:

- `SHA256SUMS.txt` lists the SHA-256 hash of every `.nupkg` in this folder.
- The package contents are limited to managed `lib/` assemblies, XML
  documentation, README, icon and notice/license files. There are no
  `build/`, `buildTransitive/`, `tools/`, analyzer, executable, native binary,
  JavaScript or PowerShell payloads in the local packages.
- Dependency entries carry `exclude="Build,Analyzers"`, so build assets and
  analyzers from dependencies are not imported into the consumer.
- The packages are unsigned local builds. Integrity currently depends on the git
  commit and the hash manifest. For a controlled environment, pin the commit and
  verify `SHA256SUMS.txt` before restoring, or sign repacked artifacts with an
  organization certificate.

## Conversion path: network and remote influence

The reviewed path is:

```text
ExcelDocument.Load(stream or path)
  -> SaveAsPdf / SaveAsHtml / SaveAsCsv / Save(".xls")
```

Evidence from the built net10.0 assemblies:

- `OfficeIMO.Excel.Pdf`, `OfficeIMO.Excel.Html`, `OfficeIMO.Pdf`,
  `OfficeIMO.Html`, `OfficeIMO.Html.Core`, `OfficeIMO.Html.AngleSharp`,
  `OfficeIMO.Csv` and `OfficeIMO.Excel.Csv` do not reference `System.Net.Http`.
- `OfficeIMO.Html` and `OfficeIMO.Pdf` contain no HTTP client, socket or DNS
  calls in their source.
- `OfficeIMO.Excel` references `System.Net.Http` only for its explicit
  `ExcelDocument.Load(Uri)` / reader URI overloads.
- `OfficeIMO.Core` references `System.Net.Http`, `System.Net.Sockets` and
  `System.Net.NameResolution` for the internal remote-image loader. The loader
  is reached only from APIs that explicitly load an image from a URL.
- No telemetry, analytics, license server, update check or hard-coded
  third-party API endpoint was found. Hosts found in the packaged assemblies are
  documentation, specification, license and XML namespace URLs.
- Workbook pictures are read from the embedded `a:blip` `r:embed` relationship.
  An external `r:link` image target is not fetched. External workbook links are
  handled as stored metadata; the converters do not call
  `ExcelExternalLink.UpdateCachedValues`.
- Excel PDF export does not use the PDF signature revocation fetcher. That
  feature is caller-supplied and opt-in in `OfficeIMO.Pdf` and is not on the
  Excel-to-PDF path.

Explicit network APIs outside the conversion path:

- `ExcelDocument.Load(Uri)` and the corresponding asynchronous/reader overloads.
- Remote picture authoring such as `ExcelTemplate.FromUrlAsync`,
  `ExcelReportBuilder.HeaderLogoFromUrlAsync` / `FooterLogoFromUrlAsync`, and
  image URL overloads on worksheets.
- The internal `OfficeRemoteImageLoader`, used by those authoring APIs.

`OfficeRemoteImageLoadOptions.AllowPrivateNetworkAddresses` defaults to `false`.
The shared network policy rejects loopback, private, link-local and other
non-public destinations, disables automatic redirects and cookies, and bounds
response size and redirects. This protects the explicit APIs; the conversion
path does not call them at all.

## Process, dynamic code and native calls

- The only process launch in the 10 packages is
  `ExcelDocument.OpenInApplication(string?)`, which calls
  `Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })`.
  Conversion methods do not call it.
- No `Assembly.Load`, `AssemblyLoadContext`, `Reflection.Emit`, C# script engine,
  JavaScript engine or HTML script execution is present in the reviewed
  packages.
- P/Invoke appears only in `OfficeIMO.Core` and covers Windows/Unix file identity,
  owner-only temporary files, file commit operations and VBA signature
  verification (`crypt32`). No networking or process-creation P/Invoke is
  present.

## File and environment access

- Input is read from the caller-supplied path or stream; output is written to
  the caller-supplied path or stream.
- Streaming export can create an owner-only temporary file under the system
  temporary directory. The file is created with exclusive creation and
  delete-on-close semantics.
- PDF layout may read installed system fonts, the user's font directories and
  the local Office font cache to resolve workbook font families. Directories
  that are symbolic links or reparse points are skipped and font metadata is
  validated.
- Environment reads are limited to the globalization-invariant switch,
  well-known folder paths for fonts and temporary files, and the local machine
  name for UNC path identity. No credential store, browser data, registry,
  environment-variable dump or certificate store read was found.
- `ExcelRuntimePreflight` reads `DOTNET_SYSTEM_GLOBALIZATION_INVARIANT` and
  reports runtime/culture information to its caller; it is not called by the
  conversion methods.

## XML and HTML safety

- XML package parts are parsed with DTD processing prohibited and
  `XmlResolver = null` at the reviewed call sites. The default .NET
  `XmlReaderSettings` used by direct `XDocument.Load` calls also has
  `DtdProcessing = Prohibit`; a DTD was rejected in a runtime check.
- One HTML content-safety helper for EPUB XHTML enables DTD parsing with a null
  resolver and bounded `MaxCharactersFromEntities`/`MaxCharactersInDocument`
  values. It is not on the Excel-to-HTML path.
- Excel HTML text and attribute values use HTML encoding and CSS string
  escaping. The Excel-to-HTML export does not emit scripts.
- Generated PDF and HTML preserve workbook content by design: cell text,
  embedded pictures, drawing geometry and supported chart data. Visual-review
  HTML can include SVG and data-URI images. Hyperlinks present in the source
  workbook can be written as hyperlinks in the output.

## Third-party dependencies and vulnerability scan

Resolved external packages for the final `4.0.0-local.6` feed:

- `net10.0`: AngleSharp 1.8.3, AngleSharp.Css 1.1.3.
- `netstandard2.0` and `net472`: AngleSharp 1.8.3, AngleSharp.Css 1.1.3,
  Microsoft.Bcl.AsyncInterfaces 10.0.16, System.Text.Json 10.0.16,
  System.Text.Encoding.CodePages 10.0.16, System.Text.Encodings.Web 10.0.16,
  System.IO.Pipelines 10.0.16, System.Memory 4.6.3, System.Buffers 4.6.1,
  System.Numerics.Vectors 4.6.1, System.Runtime.CompilerServices.Unsafe 6.1.2,
  System.Threading.Tasks.Extensions 4.6.3, plus `NETStandard.Library` 2.0.3.

All are MIT or Microsoft's .NET Library license. `dotnet list package
--vulnerable --include-transitive` reported no vulnerable packages for either
target framework on the final feed.

History: `4.0.0-local.1` resolved `System.Text.Json` 10.0.9 for
`netstandard2.0` and `net472`. That version is affected by two high-severity
denial-of-service advisories:

- GHSA-jhxf-6qff-p2jg / CVE-2026-128145
- GHSA-mr7c-36pq-2g89 / CVE-2026-136570

Both are fixed in `System.Text.Json` 10.0.16. Version `4.0.0-local.6` uses
10.0.16. The Excel conversion path itself does not parse JSON; the dependency is
present because `OfficeIMO.Excel` uses a serialization attribute. The package
was still updated so a dependency scanner and an application that shares the
package graph are not exposed.

Runtime note: the .NET 10 runtime itself is affected by the same advisories for
versions up to 10.0.15. Use .NET 10.0.16 or newer; .NET 11.0.1 or newer for the
11.0 line.

Third-party notice validation:

```powershell
python Build/validate_third_party_notices.py package local-nuget
```

reported that third-party material is declared and shipped with its notices.

## Verification performed

All commands used the local .NET SDK 10.0.405 (runtime 10.0.16) and fresh NuGet
package-cache directories so a cached official or older package could not be
reused.

- Restored isolated consumers for `net10.0` and `netstandard2.0` with package
  source mapping: every `OfficeIMO.*` package resolved from `local-nuget`, and
  third-party packages from nuget.org.
- Ran `workbook.Save("out.xls")`, `workbook.SaveAsPdf("out.pdf")`,
  `workbook.SaveAsHtml("out.html", ...)` and
  `workbook["Sales"].SaveAsCsv("out.csv")`. All four outputs were produced.
  The HTML used `IncludeHeading = false` and `IncludeSheetHeadings = false` and
  contained no `<h1>` or `<h2>`.
- Ran 375 native XLS save tests, including the new lossy-content tests, and
  verified from the packed `4.0.0-local.6` package that a table/chart workbook
  saves with `DropUnsupportedXlsContent = true`, keeps its cell values and
  drops the table and chart. A second packaged-consumer check confirmed that a
  theme-font `scheme` attribute no longer blocks the save and that the cell
  stays bold.
- Ran 240 Excel HTML conversion tests and confirmed authored column widths are
  preserved through the semantic table `<colgroup>` with `table-layout:fixed`
  and a summed table width.
- Ran `dotnet list package --vulnerable --include-transitive` for both target
  frameworks; no vulnerable packages were reported.
- Verified the assembly dependency lists and the absence of network/process
  references in the conversion adapters as described above.
- Verified the default XML reader rejects a DTD.
- Verified the package hash manifest.

Not performed: a live packet capture or firewall-isolated run, fuzzing of
malformed XLSX files, independent penetration testing, or signing of the local
packages. For a high-assurance closed deployment, combine this review with
egress blocking at the process/container boundary and an independent review of
the trusted input pipeline.

## Required controls in the consuming project

1. Use only `4.0.0-local.6` (or a later patched version). Remove cached older
   local packages (`4.0.0-local.1` through `4.0.0-local.5`) from the NuGet
   global packages folder on every machine.
2. Pin the repository commit or verify every `.nupkg` against `SHA256SUMS.txt`.
   Use NuGet package source mapping so `OfficeIMO.*` cannot silently resolve from
   nuget.org.
3. For untrusted XLSX input, pass explicit load options. The default
   `ExcelDocument.Load` has a 512 MiB input cap but leaves `PackageSecurity`
   unset, so structural package-bomb checks are not applied unless supplied:

   ```csharp
   using var workbook = ExcelDocument.Load(stream, new ExcelLoadOptions {
       // Structural limits, while keeping hyperlinks and active-content compatibility.
       PackageSecurity = OfficePackageSecurityOptions.SecureDefaults,
       MaxInputBytes = 64L * 1024 * 1024
   });
   ```

   If macros, OLE payloads, ActiveX controls and external relationships are not
   needed, `OfficePackageSecurityOptions.UntrustedDefaults` additionally rejects
   them. Note that this also rejects externally stored hyperlinks, which many
   business workbooks contain.
4. Do not call `OpenInApplication`, `Load(Uri)`, remote-image authoring APIs or
   PDF revocation fetchers with untrusted input. Block outbound network for the
   conversion process unless a feature explicitly needs it.
5. Keep the .NET runtime at 10.0.16+ (or 11.0.1+). Updating the package
   reference alone does not patch a vulnerable shared runtime.
6. Treat generated HTML and PDF as untrusted output when the source workbook is
   untrusted. It can contain workbook text, pictures, chart SVG and hyperlinks;
   apply a Content Security Policy or sanitize before serving it in a browser.
7. For distribution outside the organization, add the MIT license texts for the
   AngleSharp and Microsoft dependency graph to the application's third-party
   notices even though the local packages themselves are MIT-licensed.
