# 2. CPU Cores, Instructions, and Caches

In [Lesson 1, Intro](01-intro.md) you timed `z[i] = 2 * x[i] + y[i]` on one CPU core. But wht did that core actually do,
and did it do just one thing at a time?

In this lesson we'll see what a program really is, build a mental model of any "core" on a CPU or GPU, learn what a
thread is, and look a bit
at [instruction level parallelism (ILP)](https://en.wikipedia.org/wiki/Instruction-level_parallelism).

## What's a program to a computer?

Seems like a silly question, but let's stop and try to be precise.

* A program is a list of instructions, ultimately for the hardware
* These instructions modify state, either in main memory or in a core (registers)

When we look at our programs we likely realize this is true, but we often don't think about it like this. And a language
like C# doesn't translate directly to hardware instructions anyway!

## Cores, instructions, threads

### Core

A physical processing unit on a chip. A simple mental model includes three components:

* Circuits to **fetch and decode** instructions.
* **Execution units**, the simplest of which we call
  an [Arthmetic Logic Unit (ALU)](https://en.wikipedia.org/wiki/Arithmetic_logic_unit). This literally lets us add
  values together. There are many per core for different things, and even many copies of the same execution unit.
* **[Registers](https://en.wikipedia.org/wiki/Processor_register)** which are the fastest and smallest memory available
  on a chip. CPU's like Intel's X64 series have 16 *general purpose registers*, which are the registers that hold your
  data.

![One core contains an orange fetch/decode block, a yellow ALU, and a blue bank of registers.](figures/core-add.svg)

### Instructions

Here we mean actual hardware instructions, the smallest things we can ask a core to do. We don't need to go learn
assembly language, but a simple mental model is useful.

Instructions are tiny, and do one of a few things:

* Read or write memory -- literally pull data from main memory into a register or write a register back to memory.
* Ask an execution unit to do something -- add two things together, subtract, compare, etc. Results go into other
  registers.
* Choose which instruction runs next -- a **conditional branch** changes the **program counter** to allow us branch,
  execute loops, etc.

*(There is a lot more than that, but we're going for a simple mental model here!)*

Here's a small C# function and some of the ARM64 assembly: https://godbolt.org/z/rsEd64hTE

<table>
<tr>
<td>

```csharp
static int Foo(int a, int b, int c, int d) {
    var x = a + b;
    var y = c + d;
    return a * x + b * y;
}
```

</td>
<td>

```armasm
add     w4, w0, w1          // w4 = w0 + w1
add     w2, w2, w3          // w2 = w2 + w3
mul     w1, w2, w1          // w1 = w2 * w1
madd    w0, w4, w0, w1      // w0 = (w4 * w0) + w1
```

</td>
</tr>
</table>

Instructions tend to be pretty small, and I crafted a case where the instructions match the C# pretty well. But I think
you can see, if you assume the args have been loaded into registers w0-4 already, what the core will do.

### Thread

A [*thread*](https://en.wikipedia.org/wiki/Thread_(computing)) is a term which gets used in a bunch of different ways,
software and hardware related. For now, whenever you see "thread" think about a single sequence of instructions
executing on a single core.

A thread includes a core's register state, a pointer to the next instruction to execute (the **program counter**), and a
chunk of memory carved out just for it to run your functions which we call the thread's **stack**.

### Parallelism on a single core

Chip designers realized a while ago that most code has instructions that could be done at the same time if they just add
more copies of some execution units. Today, most cores have multiple ALUs at a minimum, and can therefore do many math
ops at the same time.

We call this [instruction level parallelism (ILP)](https://en.wikipedia.org/wiki/Instruction-level_parallelism), and
more specifically [superscalar execution](https://en.wikipedia.org/wiki/Superscalar_processor).

In our example above, the two `add` instructions are independent. If their inputs are ready and two ALUs are available,
a superscalar core can issue both in the same clock cycle.

![One add starts on each ALU in the same cycle. ALU 2 starts mul once w2 holds the sum, then madd once w1 holds the product. ALU 1 is idle at both later starts. A downward arrow labeled “time” shows the order of starts.](figures/foo-dependencies.svg)

You get this for free, and it's important to understand that a core can do many things at once as long as the code
allows it.

### Exercise

* Can you rewrite the ARM64 asm to defeat all superscalar execution for this function?

### Stanford's lecture

[Lecture 1, 40:50 - 57:18](https://youtu.be/V1tINV2-9p4?si=OVzoM2n2A91fN_HE&t=2450) covers these same topics very well.

## Why did chips grow more cores?

For years, smaller transistors let chip designers get faster and faster clock speeds. Shorter cycles and more execution
units helped an existing single-thread program finish sooner. But physics matters, more power means more heat, and by
the mid-2000s it started getting harder and harder to just make CPUs go faster.

Today's chips typically include lots of cores each with several execution units and large on-chip memory *caches* (see
below). One thread benefits from these improvements, but to use multiple cores at once it's up to us to write programs
with larger, independent pieces of work.

[Wikipedia's Multi-core processor](https://en.wikipedia.org/wiki/Multi-core_processor) page has more details about the
history here.

[CS149 Lecture 1, 57:18–1:03:27](https://www.youtube.com/watch?v=V1tINV2-9p4&t=3438s) has more detail, too.

## Caches and how ludicrously slow memory is

Every program we write reads and writes memory. We don't even think that hard about it. But believe it or not, accessing
memory is incredibly slow and our CPUs often spend the vast majority of their time just waiting for data from memory.
And without data to work on the core just sits there, idle... waiting... wondering... hoping...

To help with this chips have *caches*. These are very small chunks of very fast memory, built right into the chip often
as part of each core, or right next to groups of cores. These are automatically used inbetween the core and main memory;
the core manages cache access under the covers and to us we just still see load and store instructions like normal.

The smallest, fastest cache is called **L1** (level 1) and it almost as fast as a core's registers. L1 is always
per-core, tiny, and split into space for instructions vs. data.

**L2** is the next level, usually larger and sometimes shared between a few cores.

Finally, **L3** is the largest cache, usually measured in MB, and is often shared by all cores on the chip. It's the
slowest cache, but still faster than main memory by far.

Whenever a core wants to access memory it will check the caches first, in order, and use the result if it gets lucky. If
it needs to, it will bring data in from main memory and populate the caches with it so future accesses are faster.

![Each core repeats the same orange fetch/decode, yellow ALU, and blue register blocks alongside its own L1 instruction, L1 data, and L2 caches. A shared L3 sits inside the CPU chip. Main memory (DRAM) is outside it.](figures/core-cache-memory.svg)

Because going to main memory is slow, cores bring back chunks of memory at a time. Even if you ask for just one byte it
will pull in a **cache line**, typically 64 bytes on CPUs these days. So the caches don't store individual values, they
store cache lines.

Suppose `x[0]` starts on a 64-byte line boundary and its line isn't in cache yet. The loop asks for one four-byte
float. When that line comes in, which of `x[15]` and `x[16]` comes with it? Start at the load in the
[cache-line drawing](#cache-line-floats) and follow the bracket.

<a id="cache-line-floats"></a>

![Each cell is a four-byte float labeled by its array index. One 64-byte cache line spans x[0] through x[15]. The adjacent x[16] starts the next line.](figures/cache-line-floats.svg)

The next 15 reads can use the line we just brought in. That's why reading an array in order is so handy.
We call that *spatial locality*. Reading the same line again soon is *temporal locality*. When the cache is full
something has got to go, and it's most likely the line you haven't touched in the longest.

Okay, so I keep saying "slow" and "fast". What are we talking about here? Here are some sizes and speeds copied from the
CS149 lecture. The timings are for Intel's 7th-generation Core processor family (Kaby Lake circa 2016) at 4 GHz,
where four cycles take one
nanosecond.

| Where         | Example capacity |           Load latency | Time at 4 GHz |
|---------------|-----------------:|-----------------------:|--------------:|
| L1 data cache |  32 KiB per core |               4 cycles |          1 ns |
| L2 cache      | 256 KiB per core |              12 cycles |          3 ns |
| L3 cache      |     8 MiB shared |              38 cycles |        9.5 ns |
| DRAM          |      Several GiB | ~248 cycles, best case |        ~62 ns |

Suppose the loop asks for `x[0]`. On this processor a load that finds the sample in L2 takes about 3 ns.
If the load has to reach DRAM, the table gives about 62 ns even in the best case. Those are times for the whole load
depending on where it finds the data.

Go watch the time-scale animation for
sure: [CS149 Lecture 2 replay and explanation](https://www.youtube.com/watch?v=CKmNpAO5rS4&t=1510s) This will drive home
just how slow memory is.

## Revisit your serial results

1. For each Lesson 1 length (100, 100,000 and 10,000,000), calculate how many bytes the elements of all three arrays
   occupy together. Which cache in the table could hold the whole recording between benchmark passes? Which could still
   help with adjacent samples even when the whole recording exceeds L3?
2. Put those byte counts beside the **ns per sample** in your Lesson 1 report.
3. Capture the assembly that your CPU ran for the serial loop. Open up the results and look at the assembly for
   `TransformRange` (see below). You don't need to understand much of it, but I'd like you to see a real sequence of
   instructions, with branching, for a simple method you already know. Can you find the math in this function? Can you
   find a pair of instructions that are independent and could maybe run at the same time?

### Get the assembly on your machine

Open a terminal in your Lesson 1 `ParallelLab` directory, or use the [Lesson 1 example](examples/01-intro/).
In either case, build once with `dotnet build -c Release`. Then run the commands for your shell.

**macOS or Linux (Zsh or Bash)**

```sh
DOTNET_JitDisasm='SensorMap:TransformRange' DOTNET_JitStdOutFile=serial-asm.txt dotnet run -c Release --no-build -- --list flat
```

**Windows (PowerShell)**

```powershell
$env:DOTNET_JitDisasm = 'SensorMap:TransformRange'
$env:DOTNET_JitStdOutFile = 'serial-asm.txt'
dotnet run -c Release --no-build -- --list flat
Remove-Item Env:DOTNET_JitDisasm, Env:DOTNET_JitStdOutFile
```

The JIT appends to `serial-asm.txt`. Use a fresh filename for another
capture. [Sample ARM64 listing](examples/01-intro/sample-serial-asm.txt)

Now picture two cores, each walking half of the largest recording. Which work can they do independently? Which part of
the memory system might both need at once? Bring that prediction and your original benchmark
to [Lesson 3, CPU threads](03-cpu-threads.md).
