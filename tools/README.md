# Build and package

Run from the repository root in PowerShell with Risk of Rain 2 and a BepInEx 5 profile installed.

```powershell
.\tools\build.ps1 -GameDirectory '<Risk of Rain 2 folder>' -BepInExDirectory '<profile BepInEx folder>'
.\tools\package.ps1
```

The DLL and Thunderstore ZIP go in `build/`. The build uses the Windows .NET Framework C# compiler and the installed game and BepInEx assemblies.

Bump the plugin and manifest versions when cutting a release. The DLL and ZIP at the repository root are the latest release artifacts.
