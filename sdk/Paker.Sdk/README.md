# PakerSoft Intelligence SDK 0.1.0 Preview

Platform-neutral .NET 8 library used by the Windows and Android Manager and contract tests. No collectors, filesystem scanning, app installation, privilege elevation or background jobs are started by referencing this library. Verified download and portable archive APIs are explicitly called by hosts.

Build: `dotnet pack sdk/Paker.Sdk/Paker.Sdk.csproj -c Release`. A project reference or a local NuGet package may be used. No public NuGet registration is implied.

Usage history remains local; the host requests consent before collecting and separately before using aggregates. `SmartUsage.Preferences` yields editable hints only: at least two active days with at least one recent observation and 60 total seconds, or 300 recent seconds. It gives distinct active days, recent seconds and total seconds by profile. Rules are heuristics, not an occupation or personal identity inference. A user confirms the displayed profiles; nothing is installed automatically. No persisted profile scores. Impossible totals are discarded, history is bounded to 90 UTC days. Android does not request usage access.

File Manager integration: pass explicitly agreed task capability signals only, never paths, filenames, contents or raw usage logs. Do not start a parallel watcher. The host retains its own permission and installation gates. Production Android release hold remains active.
