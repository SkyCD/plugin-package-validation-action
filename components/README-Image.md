# Installed Image package probe

This optional validator belongs in the standalone package validation action. It runs only for affected Image packages and must not run for every plugin.

After generic package validation resolves the selected nupkg path, invoke:

```powershell
$project = Join-Path $env:GITHUB_ACTION_PATH 'components/SkyCD.Image.PackageProbe/SkyCD.Image.PackageProbe.csproj'
dotnet restore $project --locked-mode --configfile "$env:GITHUB_ACTION_PATH/components/NuGet.Config"
if ($LASTEXITCODE) { exit $LASTEXITCODE }
try {
    dotnet run --project $project --configuration Release --no-restore -- $package
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
} finally {
    if (Test-Path -LiteralPath $env:SKYCD_IMAGE_PROBE_DIRECTORY) {
        Remove-Item -LiteralPath $env:SKYCD_IMAGE_PROBE_DIRECTORY -Recurse -Force
    }
}
```

Required caller context:

- Windows x64 with .NET 10.
- `$package`: the exact selected `SkyCD.Plugin.Metadata.Image.<version>.nupkg`, not a freshly packed replacement or a directory glob.
- `SKYCD_IMAGE_PROBE_DIRECTORY`: a unique nonexistent directory under runner temp. The caller deletes it after the subprocess exits because Windows retains loaded DLLs until process exit.
- `NuGetPackageSourceCredentials_skycd`: a read-only credential able to restore `SkyCD.SDK` from `https://nuget.pkg.github.com/SkyCD/index.json`. The action selects a locked SDK profile from the package's declared minimum SDK, including the feature namespaces introduced in alpha.121. The executable has no renderer packages; the profile uses the filesystem package needed by the selected SDK.

The probe verifies bounded ZIP identity, path safety, symlinks, duplicate entries and CRC integrity before extraction. It loads the packaged entry DLL and dependencies in isolation, requiring equivalent SVG/SVGZ metadata and 320×180 JPEG previews. Only bare Kernel32 aliases can load from the absolute Windows system directory; every other native dependency must resolve inside the selected package.

Unit/integration tests include a counterfeit installed plugin compiled against SDK alpha.2, validating historical ABI compatibility with the historical harness. The feature-namespace profile uses a fixture compiled against SDK alpha.121 and exercises the same installed-package checks. The dedicated workflow also pins the defective historical Image v0.1.0 package by SHA-256, requires rejection of its doubled native RID paths, and requires a separate synthetic copy correcting only those paths to render successfully on Windows. The original asset is never modified or published.

The Image component derives from SkyCD's installed-package probe and retains its BSD-2-Clause notice in `NOTICE-SkyCD-BSD-2-Clause.txt`.
