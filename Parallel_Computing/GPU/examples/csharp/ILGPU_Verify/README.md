# Does ILGPU run on my GPU?

## Run the student download

Choose the ZIP for the operating system and processor running the verifier. The GPU brand does not affect which ZIP to choose.

| Computer | ZIP |
| --- | --- |
| Windows on Intel or AMD | [ILGPU_Verify-win-x64.zip](https://github.com/mikemag/CS-Education/releases/download/ilgpu-verify-v2/ILGPU_Verify-win-x64.zip) (also distributed as `ILGPU_Verify.zip`) |
| Windows on Arm | [ILGPU_Verify-win-arm64.zip](https://github.com/mikemag/CS-Education/releases/download/ilgpu-verify-v2/ILGPU_Verify-win-arm64.zip) |
| Apple silicon Mac | [ILGPU_Verify-osx-arm64.zip](https://github.com/mikemag/CS-Education/releases/download/ilgpu-verify-v2/ILGPU_Verify-osx-arm64.zip) |
| Intel Mac | [ILGPU_Verify-osx-x64.zip](https://github.com/mikemag/CS-Education/releases/download/ilgpu-verify-v2/ILGPU_Verify-osx-x64.zip) |
| 64-bit glibc Linux on Intel or AMD | [ILGPU_Verify-linux-x64.zip](https://github.com/mikemag/CS-Education/releases/download/ilgpu-verify-v2/ILGPU_Verify-linux-x64.zip) |
| 64-bit glibc Linux on Arm | [ILGPU_Verify-linux-arm64.zip](https://github.com/mikemag/CS-Education/releases/download/ilgpu-verify-v2/ILGPU_Verify-linux-arm64.zip) |

Extract the ZIP and open a terminal in that folder. Run `./ILGPU_Verify` on macOS or Linux, or `.\ILGPU_Verify.exe` in Windows PowerShell. The executable includes the .NET runtime and the GPU kernels. GPU discovery uses the drivers installed on the machine.

Look for your GPU's name on a `RUN` line followed by `PASS` for that backend. Zero GPU passes means GPU execution has yet to be confirmed, even if the CPU passes.

## Run from source

With the .NET 10 SDK installed, open a terminal in the folder containing `ILGPU_Verify.csproj` and run `dotnet run -c Release`.

In Rider, open `ILGPU_Verify.slnx` and run the project. In VS Code, open the `ILGPU_Verify` folder with C# Dev Kit and press F5. The `feed/` folder supplies the packages for offline restore.

[Kernel.cs](Kernel.cs) contains one C# kernel for every device. Each of 65,536 threads writes its index plus one. [Program.cs](Program.cs) zeroes the buffer before launch, waits for the device, copies the results back, and checks every value. It runs the CPU check last.

## Tested hardware

Each entry below matched all 65,536 values. The Mac rows were rerun with classroom package revision 4. The Windows rows are from revision 3.

| Machine | Device | Passing backend | Configuration |
| --- | --- | --- | --- |
| Windows 11 | Intel UHD Graphics 770 | OpenCL | Release |
| Windows 11 | NVIDIA GeForce RTX 4090 | CUDA (bundled PTX) | Release |
| Same Windows PC | Host CPU | CPU (SIMD) | Release |
| Mac with Apple M4 Max | Apple GPU | Metal | Debug and Release |
| Same Mac | Apple CPU | CPU (SIMD) | Debug and Release |

## If you have a Radeon

The verifier checks Radeon through OpenCL and native ROCm when the driver exposes those devices. For ROCm, it reads the device's gfx processor identifier and loads the matching embedded HIP code object. A `SKIP  ROCm` line identifies a processor without a bundled image. Radeon hardware validation is pending.

When reporting a result, include the GPU model, OS, driver version, and output from `FOUND` through `Summary`.

## Build details

The bundled ILGPU and ILGPUC packages (`2.0.0-classroom.b6439a32.4`) were built from the [classroom-gpu branch of mikemag/ILGPU](https://github.com/mikemag/ILGPU/tree/classroom-gpu) at commit `526d928c`.

Required build inputs live in `tooling/`. ILGPUC generates the backend launchers under `obj/` and gives each set its own namespace. For OpenCL, the driver compiles the generated OpenCL C 1.2 source when the kernel loads.

The CUDA path targets SM 8.0 or newer. The bundled PTX lets students run it without the CUDA Toolkit. If you change the kernel, the build checks its generated CUDA source against `tooling/Stamp.cu`. If they differ, copy the emitted `Stamp.cu` named in the build error to `tooling/` and regenerate the PTX with a CUDA compiler:

```sh
nvcc -ptx -arch=compute_80 tooling/Stamp.cu -o tooling/Stamp.ptx
```

Update the expected result in `Program.cs` if you change the computation. The original package license notices are in the NuGet archives.

The ROCm build compares ILGPUC's normalized HIP output with `tooling/Stamp.hip`. After a kernel change, copy the emitted file named by the build error and run `tooling/build-rocm-images.sh` with upstream Clang and LLD (tested with LLVM 21.1.8 and its AMDGPU target). Commit the refreshed `tooling/rocm/*.hsaco` files with the source. The images use HSA code object version 5. Each filename identifies one supported gfx processor.

## Build the student downloads

From `Parallel_Computing/GPU/examples/csharp` run `./build-student-zip.sh` using Bash on macOS or Linux with the .NET 10 SDK, zip, and unzip installed. To build a subset, pass runtime identifiers, for example `./build-student-zip.sh win-x64 osx-arm64`. The release restore uses the classroom feed for ILGPU, ILGPUC, and Tensors, and NuGet.org for Microsoft runtime packs and SDK tools. The offline source-project restore still uses the classroom feed.

Distribute the ZIPs in `build/`. The script publishes self-contained executables, includes the license notices and student instructions, and checks each archive before replacing it. To smoke-test a download, extract it to an empty folder on the matching OS and follow `RUN.txt`.
