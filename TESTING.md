# Testing EU Composite Floor

## 1. Automated tests (design engine — no Robot required)

### Prerequisites
- [.NET SDK 8.0+](https://dotnet.microsoft.com/download) (provides `dotnet test`)

### Run
```powershell
cd "c:\Users\sbaba\OneDrive\Belgeler\Projeler\APPS\EU_Composite_Floor"
dotnet test tests\EU_CompositeFloor.Design.Tests\EU_CompositeFloor.Design.Tests.csproj
```

Tests cover:
- IPE/HEA/HEB profile classification
- Composite moment resistance and shear connection η
- Pick-best-section logic
- Value parsing (`6,00 m`, `142 kN·m`, `C30/37`)

---

## 2. Build the WPF app + Robot 2027 link

### Prerequisites
- Visual Studio 2019/2022 with:
  - **.NET desktop development** workload
  - **.NET Framework 4.8 targeting pack** (Visual Studio Installer → Individual components)
- **Robot Structural Analysis Professional 2027** (64-bit)
- `Interop.RobotOM.dll` in `lib\` (copied from RSA `Exe` folder) — auto-detected via `Directory.Build.props`

Quick build script (from **Developer PowerShell for VS** or after targeting pack is installed):

```powershell
.\build.ps1
```

### Steps in Visual Studio
1. Open `EU_CompositeFloor.sln`.
2. Set configuration to **Debug** or **Release** (platform **Any CPU** — projects target **x64** internally).
3. Build → **Build Solution** (Ctrl+Shift+B).
4. Set startup project: **EU_CompositeFloor.App**.
5. Start Robot with a model open, then **Debug → Start** (F5).

### If Interop reference is missing
- Confirm `lib\Interop.RobotOM.dll` exists (copy from RSA `Exe` folder if needed).
- Or: Core project → Add Reference → Browse → select the DLL from the Robot 2027 `Exe` folder.
- Rebuild **EU_CompositeFloor.Core** first, then the App project.

---

## 3. Manual integration test with Robot

| Step | Action | Expected |
|------|--------|----------|
| 1 | Open RSA, load a model with beams | — |
| 2 | Run **static analysis** | Results available |
| 3 | Select one or more **bars** in the model | — |
| 4 | Start plugin → **Connect** | Status: connected |
| 5 | **Cases and combinations** page | RSA case names in dropdown |
| 6 | **Static calculations** → **Refresh from Robot** | Beam table shows V, M, Δ from RSA |
| 7 | **Extreme results** | Δ and force extremes populated |
| 8 | **Design** → **Design selected beam** | Utilization, η, pass/fail updated |
| 9 | **Pick best section** + **Design all beams** | Best IPE/HEA/HEB assigned to bars |

If results are empty: confirm analysis finished, bars are selected, and try case **All** vs a specific combination.

---

## 4. Optional: script runner (needs MSBuild)

If Visual Studio Build Tools are installed:

```powershell
.\tools\Run-DesignTests.ps1
```

This builds and runs a lightweight console test runner for the design engine.
