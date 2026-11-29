# Wahed Mirror Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A portable Windows app "Wahed Mirror" (control window + bundled UxPlay) that receives iPad AirPlay mirroring over WiFi in a window OBS can capture.

**Architecture:** A pure .NET class library (`WahedMirror.Core`) holds settings, UxPlay argument building, settings persistence, a log buffer and the firewall command — all unit-tested on any OS. A WinForms app (`WahedMirror.App`) shows the settings, starts/stops `uxplay.exe` as a child process and shows its log. A GitHub Actions workflow on `windows-latest` builds UxPlay in MSYS2 UCRT64, collects its DLLs and GStreamer plugins, publishes the app, and uploads one zip.

**Tech Stack:** C# / .NET 8 (WinForms, xUnit), UxPlay (GPLv3, pinned commit), MSYS2 UCRT64 + GStreamer, GitHub Actions.

**Spec:** `docs/2026-11-29-ipad-mirror-design.md`

## Global Constraints

- App name, window title, and default AirPlay server name: `Wahed Mirror`
- Windows 10/11 x64 only; WiFi only (no USB)
- UxPlay pinned to commit `dcbeb072d537521037d9a3f99e9ce00cf0a93b71` (master, 2026-11-28, includes the 1.74 built-in mDNS so Bonjour is not needed). No release tag 1.74 exists yet (latest tag v1.73.7).
- Resolutions offered exactly: `1280x720`, `1920x1080` (default), `2160x1620` (iPad Gen 8 native)
- FPS offered: 30 (default), 60
- Low-latency mode default ON → `-vsync no`
- Audio default ON; OFF → `-as 0`
- Always pass `-nh` (no `@hostname` suffix) and `-vs d3d11videosink` (my call: d3d11 is the more compatible Windows sink)
- OBS gets the picture via Window Capture; the README tells the user to match by executable `uxplay.exe` (window title of the UxPlay window on Windows is not documented)
- Settings saved to `settings.json` next to `WahedMirror.exe`
- No recording, no watermark, no USB, no OBS plugin
- UI text in Thai
- Zip must run after unzip with nothing else installed (self-contained .NET publish)

## Review Focus

1. Empty or whitespace server name → falls back to `Wahed Mirror`; Thai / spaces / quotes in name are passed intact (Task 1 test).
2. `settings.json` missing, empty, or corrupt → defaults load, no crash (Task 2 test).
3. `uxplay.exe` exits right after start (port busy because ApowerMirror is running, missing DLL) → UI returns to "หยุดแล้ว" and shows the last log lines (Task 2 LogBuffer test + Task 3 manual check).
4. Closing Wahed Mirror while mirroring → `uxplay.exe` is killed, no orphan keeps the AirPlay name (Task 3 manual check).
5. App unzipped to a path with spaces or Thai characters → firewall rule and process start still work (Task 2 test on netsh args; Task 4 smoke test uses such a path).

---

## File Structure

```
wahed-mirror/
  WahedMirror.sln
  src/WahedMirror.Core/WahedMirror.Core.csproj      net8.0
  src/WahedMirror.Core/MirrorSettings.cs            settings record + enums
  src/WahedMirror.Core/UxPlayArgs.cs                settings → argument list
  src/WahedMirror.Core/SettingsStore.cs             load/save settings.json
  src/WahedMirror.Core/LogBuffer.cs                 keeps last N log lines
  src/WahedMirror.Core/FirewallCommand.cs           netsh argument string
  tests/WahedMirror.Core.Tests/...                  xUnit tests per file
  src/WahedMirror.App/WahedMirror.App.csproj        net8.0-windows, WinForms
  src/WahedMirror.App/Program.cs
  src/WahedMirror.App/MainForm.cs                   UI
  src/WahedMirror.App/UxPlayProcess.cs              start/stop child process
  packaging/bundle-uxplay.sh                        MSYS2: build + collect deps
  .github/workflows/build.yml                       Windows CI → zip artifact
  LICENSES/UxPlay-GPLv3.txt
  README.th.md                                      วิธีใช้ภาษาไทย
```

Zip layout:
```
WahedMirror/
  WahedMirror.exe
  uxplay/bin/uxplay.exe + *.dll
  uxplay/lib/gstreamer-1.0/*.dll
  uxplay/libexec/gstreamer-1.0/gst-plugin-scanner.exe
  README.th.md, LICENSES/
```

---

### Task 1: Settings model and UxPlay arguments

**Files:**
- Create: `wahed-mirror/WahedMirror.sln`, `src/WahedMirror.Core/WahedMirror.Core.csproj`, `src/WahedMirror.Core/MirrorSettings.cs`, `src/WahedMirror.Core/UxPlayArgs.cs`
- Test: `tests/WahedMirror.Core.Tests/UxPlayArgsTests.cs`

**Interfaces:**
- Produces:
  - `enum MirrorResolution { R720, R1080, IPadNative }`
  - `sealed record MirrorSettings(string ServerName = "Wahed Mirror", MirrorResolution Resolution = MirrorResolution.R1080, int Fps = 30, bool LowLatency = true, bool Audio = true)` with `const string DefaultName = "Wahed Mirror"`
  - `static class UxPlayArgs { static string ResolutionText(MirrorResolution r); static IReadOnlyList<string> Build(MirrorSettings s); }`

- [ ] **Step 1: Write failing tests**

```csharp
[Fact] void Defaults_ProduceExpectedArgs() =>
  Assert.Equal(new[]{"-n","Wahed Mirror","-nh","-s","1920x1080","-fps","30","-vs","d3d11videosink","-vsync","no"},
               UxPlayArgs.Build(new MirrorSettings()));
[Fact] void AudioOff_AddsAs0() => Assert.Equal(new[]{"-as","0"}, UxPlayArgs.Build(new MirrorSettings(Audio:false)).TakeLast(2));
[Fact] void LowLatencyOff_OmitsVsync() => Assert.DoesNotContain("-vsync", UxPlayArgs.Build(new MirrorSettings(LowLatency:false)));
[Theory] [InlineData(MirrorResolution.R720,"1280x720")] [InlineData(MirrorResolution.IPadNative,"2160x1620")]
void Resolution_Text(MirrorResolution r, string t) => Assert.Equal(t, UxPlayArgs.Build(new MirrorSettings(Resolution:r))[4]);
[Fact] void Fps60_Passed() => Assert.Equal("60", UxPlayArgs.Build(new MirrorSettings(Fps:60))[6]);
[Theory] [InlineData("")] [InlineData("   ")] void BlankName_FallsBack(string n) => Assert.Equal("Wahed Mirror", UxPlayArgs.Build(new MirrorSettings(ServerName:n))[1]);
[Fact] void ThaiNameWithSpacesAndQuotes_Intact() => Assert.Equal("ครู \"วาเฮด\" iPad", UxPlayArgs.Build(new MirrorSettings(ServerName:"  ครู \"วาเฮด\" iPad "))[1]);
[Theory] [InlineData(0)] [InlineData(45)] void InvalidFps_Becomes30(int f) => Assert.Equal("30", UxPlayArgs.Build(new MirrorSettings(Fps:f))[6]);
```

- [ ] **Step 2:** `dotnet test` → FAIL (types not defined)
- [ ] **Step 3:** Implement. Name is trimmed; blank → `DefaultName`. Fps other than 30/60 → 30. Order fixed: `-n name -nh -s res -fps n -vs d3d11videosink [-vsync no] [-as 0]`. Returned as a list (callers use `ProcessStartInfo.ArgumentList`, never a joined string).
- [ ] **Step 4:** `dotnet test` → all PASS
- [ ] **Step 5:** Commit `feat(core): settings model and UxPlay args`

### Task 2: Settings store, log buffer, firewall command

**Files:**
- Create: `src/WahedMirror.Core/SettingsStore.cs`, `LogBuffer.cs`, `FirewallCommand.cs`
- Test: `tests/WahedMirror.Core.Tests/SettingsStoreTests.cs`, `LogBufferTests.cs`, `FirewallCommandTests.cs`

**Interfaces:**
- Consumes: `MirrorSettings`
- Produces:
  - `static class SettingsStore { static MirrorSettings Load(string path); static void Save(string path, MirrorSettings s); }` — System.Text.Json, enums as strings, UTF-8
  - `sealed class LogBuffer(int capacity = 200) { void Add(string line); IReadOnlyList<string> Lines { get; } string Tail(int n); }` — thread-safe (lock)
  - `static class FirewallCommand { const string RuleName = "Wahed Mirror"; static string NetshArgs(string uxplayExePath); }`

- [ ] **Step 1: Write failing tests**

```csharp
// SettingsStore
[Fact] void MissingFile_ReturnsDefaults() => Assert.Equal(new MirrorSettings(), SettingsStore.Load(Path.Combine(tmp,"none.json")));
[Theory] [InlineData("")] [InlineData("{not json")] [InlineData("null")] void CorruptFile_ReturnsDefaults(string c) { File.WriteAllText(p,c); Assert.Equal(new MirrorSettings(), SettingsStore.Load(p)); }
[Fact] void SaveThenLoad_RoundTrips() { var s = new MirrorSettings("ห้อง Change", MirrorResolution.IPadNative, 60, false, false); SettingsStore.Save(p,s); Assert.Equal(s, SettingsStore.Load(p)); }
// LogBuffer
[Fact] void KeepsOnlyLastCapacity() { var b=new LogBuffer(3); foreach(var i in Enumerable.Range(1,5)) b.Add($"l{i}"); Assert.Equal(new[]{"l3","l4","l5"}, b.Lines); }
[Fact] void Tail_JoinsLastN() { var b=new LogBuffer(); b.Add("a"); b.Add("b"); b.Add("c"); Assert.Equal("b\r\nc", b.Tail(2)); }
// FirewallCommand
[Fact] void PathWithSpacesAndThai_IsQuoted() => Assert.Equal(
  "advfirewall firewall add rule name=\"Wahed Mirror\" dir=in action=allow program=\"C:\\Users\\ครู\\My Apps\\WahedMirror\\uxplay\\bin\\uxplay.exe\" enable=yes profile=private",
  FirewallCommand.NetshArgs(@"C:\Users\ครู\My Apps\WahedMirror\uxplay\bin\uxplay.exe"));
```

- [ ] **Step 2:** `dotnet test` → FAIL
- [ ] **Step 3:** Implement the three classes per Interfaces. `Load` catches `IOException`/`JsonException` and null result → defaults; after load, values go through the same normalization as Task 1 (blank name, bad fps).
- [ ] **Step 4:** `dotnet test` → all PASS
- [ ] **Step 5:** Commit `feat(core): settings store, log buffer, firewall command`

### Task 3: WinForms control window

**Files:**
- Create: `src/WahedMirror.App/WahedMirror.App.csproj` (`net8.0-windows`, `UseWindowsForms`, `EnableWindowsTargeting=true` so it builds on Linux too), `Program.cs`, `MainForm.cs`, `UxPlayProcess.cs`

**Interfaces:**
- Consumes: everything from Tasks 1–2
- Produces: `sealed class UxPlayProcess : IDisposable { UxPlayProcess(string exePath, LogBuffer log); bool IsRunning { get; } void Start(MirrorSettings s); void Stop(); event Action<int>? Exited; }`

Behavior (all text Thai):
- Window title `Wahed Mirror`. Controls: ชื่อเครื่อง (TextBox), ความละเอียด (ComboBox: `720p (1280x720)`, `1080p (1920x1080)`, `เต็มจอไอแพด (2160x1620)`), FPS (30/60), ☑ โหมดหน่วงต่ำ, ☑ เสียง, ปุ่ม `เริ่ม` / `หยุด`, ปุ่ม `อนุญาต Firewall`, สถานะ (`หยุดแล้ว` / `กำลังรอไอแพด…`), กล่อง log อ่านอย่างเดียว.
- Exe path: `Path.Combine(AppContext.BaseDirectory, "uxplay","bin","uxplay.exe")`; if missing → status shows `ไม่พบ uxplay.exe` and Start is disabled.
- `UxPlayProcess.Start`: `ArgumentList` from `UxPlayArgs.Build`; `CreateNoWindow=true`; redirect stdout/stderr into `LogBuffer`; env `GST_PLUGIN_PATH`=`uxplay\lib\gstreamer-1.0`, `GST_PLUGIN_SYSTEM_PATH`=same, `GST_PLUGIN_SCANNER`=`uxplay\libexec\gstreamer-1.0\gst-plugin-scanner.exe`, `PATH` prefixed with `uxplay\bin`. `EnableRaisingEvents` → `Exited(exitCode)`.
- Settings controls disabled while running. On `Exited` (marshal to UI thread): status `หยุดแล้ว`, re-enable, and if exit was not from Stop show `uxplay หยุดทำงาน (รหัส N)` plus `log.Tail(10)`.
- Start saves settings via `SettingsStore.Save` first; form load calls `SettingsStore.Load`.
- `FormClosing` and `Dispose` → `Stop()` which kills the process tree (`Kill(entireProcessTree:true)`) and waits up to 3 s.
- Firewall button: `Process.Start(new ProcessStartInfo("netsh", FirewallCommand.NetshArgs(exe)){ Verb="runas", UseShellExecute=true })`; user cancelling UAC (`Win32Exception` 1223) → message `ยกเลิกแล้ว`.

- [ ] **Step 1:** Build: `dotnet build src/WahedMirror.App -c Release` → succeeds with 0 warnings-as-errors
- [ ] **Step 2:** Core tests still pass: `dotnet test`
- [ ] **Step 3:** Commit `feat(app): control window`
- Manual checks (on Windows, in Task 4 smoke test): start/stop; close while running leaves no `uxplay.exe` in Task Manager; run while ApowerMirror is open shows exit message + log.

### Task 4: Windows build, bundle, docs

**Files:**
- Create: `packaging/bundle-uxplay.sh`, `.github/workflows/build.yml`, `README.th.md`, `LICENSES/UxPlay-GPLv3.txt` (copied from UxPlay repo `LICENSE`)

**`bundle-uxplay.sh <outdir>`** (runs in MSYS2 UCRT64 shell):
1. `git clone https://github.com/FDH2/UxPlay` and `git checkout dcbeb072d537521037d9a3f99e9ce00cf0a93b71`
2. `cmake -G Ninja -B build && ninja -C build` → `build/uxplay.exe`
3. Copy `uxplay.exe` to `<outdir>/bin`; copy all `$MINGW_PREFIX/lib/gstreamer-1.0/*.dll` to `<outdir>/lib/gstreamer-1.0`; copy `$MINGW_PREFIX/libexec/gstreamer-1.0/gst-plugin-scanner.exe` to `<outdir>/libexec/gstreamer-1.0`
4. For `uxplay.exe`, the scanner and every plugin DLL: `ldd` → copy each dependency under `$MINGW_PREFIX/bin` into `<outdir>/bin` (dedupe)
5. Fail (`set -euo pipefail`) if `<outdir>/bin/uxplay.exe` missing or if `d3d11` plugin (`libgstd3d11.dll`) and `libgstlibav.dll` are not in the plugin dir

**`build.yml`** (`on: push, workflow_dispatch`; `runs-on: windows-latest`):
- `msys2/setup-msys2@v2` with `msystem: UCRT64`, install: `git mingw-w64-ucrt-x86_64-cmake mingw-w64-ucrt-x86_64-ninja mingw-w64-ucrt-x86_64-gcc mingw-w64-ucrt-x86_64-libplist mingw-w64-ucrt-x86_64-openssl mingw-w64-ucrt-x86_64-gstreamer mingw-w64-ucrt-x86_64-gst-plugins-base mingw-w64-ucrt-x86_64-gst-plugins-good mingw-w64-ucrt-x86_64-gst-plugins-bad mingw-w64-ucrt-x86_64-gst-libav`
- Run bundle script → `dist/WahedMirror/uxplay`
- `actions/setup-dotnet` 8.x; `dotnet test`; `dotnet publish src/WahedMirror.App -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -o dist/WahedMirror`
- Smoke: `dist\WahedMirror\uxplay\bin\uxplay.exe -h` (with the GST env vars) exits 0 and prints usage — proves DLLs resolve
- Copy README + LICENSES; `actions/upload-artifact` name `WahedMirror-win-x64` path `dist/WahedMirror`

**`README.th.md`**: unzip → เปิด `WahedMirror.exe` → กด `อนุญาต Firewall` ครั้งแรก → ตั้งเครือข่าย WiFi เป็น Private, ไม่ใช้ WiFi Guest → กด `เริ่ม` → ไอแพด: ศูนย์ควบคุม → การสะท้อนหน้าจอ → `Wahed Mirror` → OBS: เพิ่ม Window Capture → เลือกหน้าต่างของ `uxplay.exe`, ตั้ง Window Match Priority = "Match title, otherwise find window of same executable" → Alt+Enter = เต็มจอ (ถ้า sink รองรับ). หมายเหตุ GPLv3 ของ UxPlay.

- [ ] **Step 1:** Write the four files
- [ ] **Step 2:** `bash -n packaging/bundle-uxplay.sh` passes; workflow YAML parses (`python3 -c "import yaml,sys;yaml.safe_load(open('.github/workflows/build.yml'))"`)
- [ ] **Step 3:** Commit `build: Windows bundle workflow and Thai README`
- [ ] **Step 4:** Push to the GitHub repo the user names (ask first) → workflow run green → download artifact
- [ ] **Step 5:** User smoke test on Windows from a path with spaces/Thai: firewall, start, mirror from iPad, OBS capture, stop, close-while-running, Review Focus 3

## Self-review notes
- Spec coverage: name/Thai UI (T3), resolution/fps/latency/audio (T1), persistence (T2), firewall (T2/T3), Window Capture (T4 README), portable zip on GitHub (T4), non-goals untouched.
- Cannot run the WinForms app or MSYS2 build in this Linux workspace; those are verified by CI (T4 S4) and the user's Windows smoke test (T4 S5).
