# 6. CUDA and GPU Architecture

You're going to hear about **CUDA** a lot. I even used it a little in the last lesson without saying what it is. There's
a good reason for that.

CUDA (Compute Unified Device Architecture) is NVIDIA's platform for general-purpose GPU programming. It includes the
programming model, tools, and libraries.

NVIDIA introduced CUDA with the GeForce 8800 in 2006. When the toolkit shipped in 2007, you could write a kernel in C
and run it on the same card you used for games, without turning your calculation into a graphics problem. By May 2008,
NVIDIA had shipped [more than 70 million CUDA-capable GPUs](https://www.nvidia.com/docs/IO/55506/GeForce_GTX_200_GPU_Technical_Brief.pdf#page=21).
That combination of tools and hardware is what brought GPU computing into the mainstream.

To this day CUDA is the most common way to program GPUs, and it's a major reason the dominant GPUs for AI are NVIDIA's.

I want you to know what CUDA is and be able to open the docs and understand how they talk about GPU architecture. Even if you have an AMD GPU or use a Mac.

The [CUDA Programming Guide](https://docs.nvidia.com/cuda/cuda-programming-guide/index.html) is your entry for all
things CUDA. I'm going to refer to it heavily from now on. Spend some time exploring it after this lesson.

For a video overview, see Stephen Jones's 2025
talk [Getting Started with CUDA and Parallel Programming](https://www.youtube.com/watch?v=GmNkYayuaA4). I recommend just
the first half for now, up to about 20min in. We'll dig into the concepts of the last half in a future lesson.

[Stanford's CS149 2023 Lecture 7](https://youtu.be/qQTDF0CBoxE?si=u_q2103Oyq_XVIS6) is on GPU architecture and CUDA. The
first 13min is history, then he gets into CUDA
from [13:45 - 26:16](https://youtu.be/qQTDF0CBoxE?si=dKTG8FuCVLI2ZfNx&t=825). Later parts of the lecture cover CPU vs.
GPU arch, and more advanced topics of memory and scheduling details. Like all of those lectures the whole video is worth
it, but it's long.

## The CUDA programming model

NVIDIA's docs on
the [CUDA programming model](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html)
will show you everything you want to know about the pieces we're working with here.

Section 1.2 is excellent, and I recommend reading most of
it. [Figure 2](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#gpu-cpu-system-diagram)
shows a CPU connected to a GPU, where memory is, and a rough breakdown of what's inside each. The important thing to
note is that GPU memory is separate from CPU memory on the discrete card shown here. Our Lesson 5 example copies the recordings into device buffers.

[Figure 3](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#thread-hierarchy-grid-of-thread-blocks)
illustrates that grids hold thread blocks which hold threads.
And [figure 4](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#thread-block-scheduling)
suggests how thread blocks are given to SMs.

[Figure 7](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/programming-model.html#active-warp-lanes)
is a nice graphic of how if statements work and what **divergent execution** is.

When you're
ready, [section 2.3 Writing SIMT Kernels](https://docs.nvidia.com/cuda/cuda-programming-guide/02-basics/writing-cuda-kernels.html)
is where you should spend your time next. More about the thread hierarchy, the many different kinds of memory available,
etc. I'd skim 2.3.1 - 2.3.3.

## CPU and GPU architecture

The [CUDA intro](https://docs.nvidia.com/cuda/cuda-programming-guide/01-introduction/introduction.html) has a pretty
useful diagram. It shows the biggest differences between CPUs and GPUs.

* **Overall goals**: CPUs focus on low **latency**, executing one thread as fast as possible. GPUs focus on
  **throughput**, finishing many independent threads in parallel. GPUs trade off lower single-threaded perf for greater
  total throughput.
* **Transistor use**: CPUs dedicate many, many transistors to caching, advanced flow control (branch prediction,
  speculative execution, instruction reordering) while GPUs spend their transistors on data processing units.
* **Parallelism.** In [Lesson 4](04-cpu-simd.md#where-do-four-samples-fit), one CPU thread doubled four samples with
  one **SIMD** instruction on a vector. In our GPU kernel, each thread doubles one sample. An NVIDIA **streaming
  multiprocessor** (SM) issues the multiply to a **warp** of 32 threads. Each active lane doubles its own value.
  That's **SIMT** (single instruction, multiple threads).
* **Caches and waiting**: CPU cores try to look ahead at independent instructions. SMs can issue work from another ready
  warp while waiting for memory.
* **Branching**: CPUs use complex branch prediction to try to keep going. For GPUs, when lanes in a warp take different
  paths, the warp executes each path with only its participating lanes active. This is **divergence**.

A **CUDA core** is an arithmetic unit inside an SM. The SM contains many such units, along with the registers and
schedulers that keep warps running.

To make this real, let's look at a 2022 NVIDIA architecture,
Hopper. [Figure 4](https://developer.nvidia.com/blog/nvidia-hopper-architecture-in-depth/#h100_sm_architecture) shows
the layout of one SM on a real chip. Just above it, Figure 3 shows the full GH100 die, the piece of silicon inside an H100.
That's 144 SMs × 128 FP32 CUDA cores, or **18,432 CUDA cores on one chip**. The shipping H100 SXM enables 132 of those
SMs, so a kernel can use **16,896** of those arithmetic units.

For a sense of scale, a high-end AMD EPYC CPU has 256 cores. Each CPU core can run an instruction stream of its own.
On GH100 each FP32 CUDA core does arithmetic for a warp instruction issued by its SM.

In consumer GPUs, a 5090 has 21,760 cores and even the 4090 I have in my gaming machine has 16,384.

## Compute capability and GPU hardware

By now I'm sure you've noticed every GPU is different inside. To program them well you have to understand how many cores
are available, what your warp size is, how many threads you can put in a group, etc. The more you learn about advanced
GPU features the more you will need to **"write to the hardware"**, i.e., specialize your code for specific chips.

**Compute capability** (CC) identifies the hardware features and limits a CUDA kernel can use. There's similar info for
all GPUs, but again, I'm just gonna pretend like it's all CUDA all the time :)

Look up your exact model GPU from Lesson 5's `Running on` line, or use the GeForce RTX 4090 below as a reference if your
machine has an AMD or Apple
GPU. [NVIDIA GPU lookup](https://developer.nvidia.com/cuda/gpus) · [Older NVIDIA GPUs](https://developer.nvidia.com/cuda/gpus/legacy)
Find your compute capability.

With a recent NVIDIA driver you can get the model and capability together.

```sh
nvidia-smi --query-gpu=name,compute_cap --format=csv
```

For the RTX 4090, **8.9** is the hardware's major and minor capability. In a compiler command, `sm_89` targets that
architecture. The CUDA version in the ordinary `nvidia-smi` banner is the software version supported by the driver.

Devices with the same architecture and CC can have different amounts of memory. An RTX 4060 has 8 GB, a 4090 has
24 GB, and a data-center L40S has 48 GB. Yet all three are CC 8.9.

In the programming guide
section [5.1 Compute Capabilities](https://docs.nvidia.com/cuda/cuda-programming-guide/05-appendices/compute-capabilities.html)
will tell you what's possible with your GPU.

* [5.1.3. Features and Technical Specifications](https://docs.nvidia.com/cuda/cuda-programming-guide/05-appendices/compute-capabilities.html#features-and-technical-specifications)
  tells us what special features are available.
* [Table 33, Device and SM Information](https://docs.nvidia.com/cuda/cuda-programming-guide/05-appendices/compute-capabilities.html#compute-capabilities-table-device-and-streaming-multiprocessor-sm-information-per-compute-capability)
  gives the launch limits. For CC 8.9, a block can have up to 1,024 threads. Each SM can keep 1,536 threads resident,
  or 48 warps of 32. Their state stays on the SM so its schedulers can choose a warp that's ready to run.
* Further tables explain how much of different kinds of special memory are available, tensor core data types, etc.

One row in Table 33 is worth a closer look. On the RTX 4090, peak arithmetic throughput for FP32 (C# `float`) is
**64 times** that for FP64 (`double`). On the H100 SXM the ratio is about **2 to 1**. These are rates for ordinary
floating-point arithmetic, excluding Tensor Cores. Our sensor kernel also spends time reading and writing recordings,
so switching it to `double` won't necessarily make the whole kernel 64 times slower. [H100 specifications](https://www.nvidia.com/en-us/data-center/h100/)

When you're choosing a block size, your CC gives you the hardware ceiling. A block of 2,048 threads exceeds the limit
on the 4090. Even below the ceiling, the block has to fit the kernel's registers and shared memory on one SM.

## CUDA libraries

So far we've talked about writing the lowest level kernels by hand. There are many libraries built on CUDA, all highly
tuned for supported architectures by NVIDIA. Honestly, they're pure gold. We'll come back to some of these in later
lessons.

- [**Thrust**](https://nvidia.github.io/cccl/unstable/thrust/index.html#thrust-api-example) applies a plethora of algorithms to a range of
  values. Its
  introductory example copies a vector to the GPU and sorts it with one call. Copying, merging, prefix sums, reductions,
  reordering, searching, set operations, sorting, and transformations.
- [**CUB**](https://nvidia.github.io/cccl/unstable/cub/index.html) supplies primitives at warp, block, and device scope.
  A block-wide *reduction* can find the largest sample in each block. A device-wide reduction can combine those maxima
  into one result. It provides lower-level CUDA building blocks, and it's so highly optimized that if there is a CUB
  algorithm for what you want you'd be crazy not to use it :)
- [**cuBLAS**, CUDA Basic Linear Algebra Subroutine library](https://docs.nvidia.com/cuda/cublas/index.html) implements
  standard vector and matrix operations. Its `cublasSaxpy` computes our familiar `a * x[i] + y[i]` for single-precision
  floats and writes the result into `y`. This is the CUDA version of the very famous [BLAS](https://netlib.org/blas/)
  library.
- **CUTLASS** provides C++ building blocks for writing matrix kernels. Figure 1 shows how a matrix product is divided
  into tiles for blocks, warps, and
  threads. [CUTLASS diagrams](https://developer.nvidia.com/blog/cutlass-linear-algebra-cuda/)

