# Serial sensor map sample output

Run the startup checks and list the benchmark methods in this project. This takes no timing measurements.

```console
$ dotnet run -c Release -- --list flat
Verified 100,003 samples.
SensorBenchmarks.Serial
```

## Full benchmark run

```sh
dotnet run -c Release -- --filter "*"
```

The [BenchmarkDotNet report](benchmark-results.md) contains all 3 cases and the machine and runtime details.

## Lesson 2 assembly

Lesson 2 uses this same project. Search the [ARM64 assembly listing](sample-serial-asm.txt) for `Tier1-OSR` to find the optimized loop and its scalar `fmul` and `fadd`.

Follow the [disassembly commands](../../02-processor-basics.md#get-the-assembly-on-your-machine) to generate the listing on your own CPU. The terminal prints the same checks and method names shown above.

<details>
<summary>Release build output (project-relative paths)</summary>

```console
$ dotnet build -c Release
Determining projects to restore...
  All projects are up-to-date for restore.
  Lesson01 -> bin/Release/net10.0/Lesson01.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:00.41
```

</details>

<details>
<summary>Lesson 1 project setup (SDK 10.0.400, project paths shortened)</summary>

```console
$ dotnet new console -n ParallelLab
The template "Console App" was created successfully.

Processing post-creation actions...
Restoring ParallelLab/ParallelLab.csproj:
  Determining projects to restore...
  Restored ParallelLab/ParallelLab.csproj (in 23 ms).
Restore succeeded.
```

```console
$ cd ParallelLab
$ dotnet add package BenchmarkDotNet --version 0.15.8
info : X.509 certificate chain validation will use the fallback certificate bundle at '/usr/local/share/dotnet/sdk/10.0.400/trustedroots/codesignctl.pem'.
info : X.509 certificate chain validation will use the fallback certificate bundle at '/usr/local/share/dotnet/sdk/10.0.400/trustedroots/timestampctl.pem'.
info : Adding PackageReference for package 'BenchmarkDotNet' into project 'ParallelLab/ParallelLab.csproj'.
info : Restoring packages for ParallelLab/ParallelLab.csproj...
info :   CACHE https://api.nuget.org/v3/vulnerabilities/index.json
info :   CACHE https://api.nuget.org/v3-vulnerabilities/2026.11.20.05.34.20/vulnerability.base.json
info :   CACHE https://api.nuget.org/v3-vulnerabilities/2026.11.20.05.34.20/2026.11.29.11.35.20/vulnerability.update.json
info : Package 'BenchmarkDotNet' is compatible with all the specified frameworks in project 'ParallelLab/ParallelLab.csproj'.
info : PackageReference for package 'BenchmarkDotNet' version '0.15.8' added to file 'ParallelLab/ParallelLab.csproj'.
info : Generating MSBuild file ParallelLab/obj/ParallelLab.csproj.nuget.g.props.
info : Generating MSBuild file ParallelLab/obj/ParallelLab.csproj.nuget.g.targets.
info : Writing assets file to disk. Path: ParallelLab/obj/project.assets.json
log  : Restored ParallelLab/ParallelLab.csproj (in 82 ms).
```

</details>
