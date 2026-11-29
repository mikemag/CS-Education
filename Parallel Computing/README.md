# Parallel Computing

This is a series of (hopefully!) short lessons on parallel computing. The goal is to give a basic introduction to
threads, SIMD, and GPU programming.

We'll be using C#, and [ILGPU](https://github.com/m4rs-mt/ILGPU) for the GPU portions to work on Windows or macOS with
Nvidia, AMD, or Apple Silicon.

## Lessons

- [1. Basics of Parallel Computing](lessons/01-intro.md)
- [2. What does one CPU core do?](lessons/02-processor-basics.md)
- [3. Give two CPU threads different ranges](lessons/03-cpu-threads.md)

**Upcoming lessons**

- SIMD
- GPU architecture
- First GPU compute kernel
- Perhaps some GPU image processing
- GPU group operations, intrinsics, reductions -- getting cores to cooperate

## Why?

We've had a number of students in recent years who want to learn about threads and GPUs. I'm hoping these lessons will
help.

## Student PRs

I'm also hoping the students following them will help me improve them. I'd like each student to open at least one PR to
improve a lesson. Fix something that wasn't clear, add something missing, add more useful links to other content online,
etc.

## Setup

For the GPU lessons we'll need to confirm ILGPU works with your system. In the short term we'll use a custom build from
dev branch of ILGPU v2. To check if it can see your devices use
the [.NET 10 GPU verification sample](GPU/examples/csharp/ILGPU_Verify/README.md).

