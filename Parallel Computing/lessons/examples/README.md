# Lesson programs

Each directory is a complete console project. Open its `Program.cs` to read the solution. Use a .NET 9 or newer SDK and run commands from the example's own directory so it can find its project file.

When extending an example, use ordinary loops for data generation, transforms and result checks so each pass over the data is visible.

In Rider, choose **File → Open** and select [LessonExamples.sln](LessonExamples.sln) to load both projects. Choose **Debug** to step through the examples or **Release** to run the benchmarks.

| Lesson | Program |
|---|---|
| 1 | [Serial sensor map and benchmark](01-intro/Program.cs) |
| 2 | Reuse Lesson 1 to [inspect the serial loop’s assembly](../02-processor-basics.md#get-the-assembly-on-your-machine) |
| 3 | [CPU threads, per-element loops and chunks](03-cpu-threads/Program.cs) |

For Lessons 1 and 3, try `dotnet run -c Release -- --job Dry --filter "*"` to check every case. Choose a Short or full run according to the question you're asking. [Lesson 1 benchmark guide](../01-intro.md#choose-a-benchmark-run)
