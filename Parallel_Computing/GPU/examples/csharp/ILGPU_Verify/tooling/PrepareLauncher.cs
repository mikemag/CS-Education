using System;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Build.Utilities;

public sealed class PrepareLauncher : Task
{
    public string DirectoryPath { get; set; }
    public string Backend { get; set; }
    public bool BundleStamp { get; set; }
    public string Assets { get; set; }

    public override bool Execute()
    {
        var output = Path.Combine(DirectoryPath, "compiled");
        Directory.CreateDirectory(output);
        foreach (var dir in new[] { "generated", "rewritten" })
        {
            foreach (var file in Directory.GetFiles(Path.Combine(DirectoryPath, dir), "*.cs"))
            {
                // Load the exact native image after discovering the device architecture.
                if (Backend == "ROCm" && Path.GetFileName(file) == "ROCmKernelRegistrar.cs")
                    continue;
                var source = File.ReadAllText(file);
                if (BundleStamp && file.EndsWith("Stamp_CompiledKernel.cs"))
                {
                    // Stable entry-point name across host platforms and incremental builds.
                    source = Regex.Replace(source, @"method_Stamp_\d+", "ClassroomStamp");
                    var literal = Regex.Match(source, "KernelSource = @\"((?:[^\"]|\"\")*)\";", RegexOptions.Singleline);
                    if (!literal.Success) throw new InvalidDataException("Kernel source was absent from ILGPUC output.");
                    string kernel = literal.Groups[1].Value.Replace("\"\"", "\"").Replace("\r\n", "\n").Trim();
                    // The probe has one ArrayView structure; normalize its compiler-assigned ID.
                    if (Regex.Matches(kernel, @"struct struct_\d+\b").Count == 1)
                        kernel = Regex.Replace(kernel, @"\bstruct_\d+\b", "ProbeView");
                    // Normalize the one block label and any references without changing control flow.
                    if (Regex.Matches(kernel, @"\bblock_\d+:").Count == 1)
                        kernel = Regex.Replace(kernel, @"\bblock_\d+\b", "probe_block");
                    var filename = Backend == "ROCm" ? "Stamp.hip" : "Stamp.cu";
                    var emitted = Path.Combine(DirectoryPath, filename);
                    File.WriteAllText(emitted, kernel + "\n");
                    var cached = Path.Combine(Assets, filename);
                    if (!File.Exists(cached) || File.ReadAllText(cached).Replace("\r\n", "\n").Trim() != kernel)
                    {
                        Log.LogError(Backend + " kernel changed. Refresh the bundled images from " + emitted + " (see README).");
                        return false;
                    }
                    if (Backend == "ROCm")
                    {
                        // The pinned ILGPUC emits one architecture per constructor.
                        source = source.Replace("sealed class Stamp_CompiledKernel", "sealed partial class Stamp_CompiledKernel")
                            .Replace("public Stamp_CompiledKernel()", "public Stamp_CompiledKernel(string architecture)")
                            .Replace("FromArchitectureString(\"gfx1100\")", "FromArchitectureString(TargetArchitecture)")
                            .Replace("\"gfx1100\")", "architecture)")
                            .Replace("#warning Kernel source embedded as fallback", "// Kernel source embedded as fallback");
                    }
                    else
                    {
                        var ptx = File.ReadAllText(Path.Combine(Assets, "Stamp.ptx"));
                        var bytes = System.Text.Encoding.UTF8.GetBytes(ptx.TrimEnd() + "\0");
                        source = source.Replace("public override string GetSourceAsString()",
                            "public override ReadOnlyMemory<byte> GetCompiledBinary() => Convert.FromBase64String(\"" +
                            Convert.ToBase64String(bytes) + "\");\n    public override string GetSourceAsString()");
                    }
                }
                File.WriteAllText(Path.Combine(output, Path.GetFileName(file)), "namespace " + Backend + ";\n" + source);
            }
        }
        return true;
    }
}
