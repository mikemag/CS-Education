# Parallel Computing

This is a series of (hopefully!) short lessons on parallel computing. The goal is to give a basic introduction to
threads, SIMD, and GPU programming.

We'll be using C#, and [ILGPU](https://github.com/m4rs-mt/ILGPU) for the GPU portions to work on Windows or macOS with
Nvidia, AMD, or Apple Silicon.

## Lessons

- [1. Basics of Parallel Computing](Lessons/01-intro.md)
- [2. CPU Cores, Instructions, and Caches](Lessons/02-processor-basics.md)
- [3. CPU Threads](Lessons/03-cpu-threads.md)
- [4. SIMD](Lessons/04-cpu-simd.md)
- [4B. Advanced SIMD](Lessons/04b-advanced-simd.md)
- [5. GPU: your first kernel](Lessons/05-gpu-your-first-kernel.md)
- [6. CUDA and GPU Architecture](Lessons/06-gpu-architecture.md)

### Matrix multiplication on the GPU

How much faster can we multiply the same two matrices just by changing how threads get the data? In Lessons 7–11
we follow one neural-network layer from three CPU loops to a GPU kernel whose threads share tiles. You can run the
examples on your machine. By Lesson 11 you’ll be ready to pick up Simon Boehm’s CUDA matrix multiplication worklog
at Kernel 4, where one thread starts computing several outputs.

- [7. How fast is one matrix multiply?](Lessons/07-matrix-multiplication.md)
- [8. One GPU thread per output](Lessons/08-gpu-matrix-product.md)
- [9. What do neighboring threads read?](Lessons/09-gpu-neighboring-threads.md)
- [10. Sharing a tile](Lessons/10-gpu-shared-tiles.md)
- [11. Reading a kernel you didn't write](Lessons/11-reading-a-matmul-kernel.md)

To reproduce the opening chart, use
the [3,072-square GPU benchmark](Lessons/examples/README.md#run-the-square-gpu-benchmark).
To follow the smaller layer in the drawings, start
with [Lesson 8’s rectangular run](Lessons/08-gpu-matrix-product.md#run-the-comparison).

### Upcoming

I'd like to add a lesson on data-parallel algorithms and building blocks. Copying, merging, prefix sums, reductions,
reordering, searching, set operations, sorting, and generalized transformations. I'll decide after I see how far
students get with the current material.

## Why?

We've had a number of students in recent years who want to learn about threads and GPUs. I'm hoping these lessons will
help.

### Why so much before GPUs?

The world tends to explain how GPUs work assuming you know threads, SIMD, and basic CPU hardware architecture. I'm
giving you that background first so you're armed to go read more elsewhere.

## How I’ve used AI

I chose the topics, their order, and what I wanted each lesson to cover. For lessons 1–3, I used AI to get a first
draft, then rewrote about 80% of each.

For lessons 4 and 4B, I tried a different approach. I chose the examples and references, worked out the details I wanted
to explain, and guided OpenAI’s Codex as it drafted the lessons in a style closer to my own. I continued this process
with lessons 5-11, improving my agent guidance along the way. At this point Codex largely generates each lesson after
3-5 rounds of iterative feedback. The feedback tends to be about visual clarity of the figures, presentation order, and
ensuring it introduces concepts smoothly without assuming the reader has already read the entire upcoming lesson.

For future lessons I plan to keep refining [those instructions](Lessons/AGENTS.md) so I can spend less time getting from
an outline to a more complete result.

## Student PRs

I'm also hoping the students following these lessons will help me improve them. I'd like each student to open at least
one PR to improve a lesson. Fix something that wasn't clear, add something missing, add more useful links to other
content online, etc.

## Setup

For the GPU lessons we'll need to confirm ILGPU works with your system. In the short term we'll use a custom build from
dev branch of ILGPU v2. To check if it can see your devices use
the [.NET 10 GPU verification sample](GPU/examples/csharp/ILGPU_Verify/README.md).
