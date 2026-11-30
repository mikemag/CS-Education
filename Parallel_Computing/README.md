# Parallel Computing

This is a series of (hopefully!) short lessons on parallel computing. The goal is to give a basic introduction to
threads, SIMD, and GPU programming.

We'll be using C#, and [ILGPU](https://github.com/m4rs-mt/ILGPU) for the GPU portions to work on Windows or macOS with
Nvidia, AMD, or Apple Silicon.

## Lessons

- [1. Basics of Parallel Computing](Lessons/01-intro.md)
- [2. What does one CPU core do?](Lessons/02-processor-basics.md)
- [3. Give two CPU threads different ranges](Lessons/03-cpu-threads.md)
- [4. SIMD](Lessons/04-cpu-simd.md)
- [4B. Advanced SIMD](Lessons/04b-advanced-simd.md)

**Upcoming lessons**

- GPU architecture
- First GPU compute kernel
- Perhaps some GPU image processing
- GPU group operations, intrinsics, reductions -- getting cores to cooperate

## Why?

We've had a number of students in recent years who want to learn about threads and GPUs. I'm hoping these lessons will
help.

## How I’ve used AI

I chose the topics, their order, and what I wanted each lesson to cover. For lessons 1–3, I used AI to get a first
draft, then rewrote about 80% of each.

For lessons 4 and 4B, I tried a different approach. I chose the examples and references, worked out the details I
wanted to explain, and guided OpenAI’s Codex as it drafted the lessons in a style closer to my own. For the upcoming
lessons, I plan to keep refining [those instructions](Lessons/AGENTS.md) so I can spend less time getting from an
outline to a more complete result.

## Student PRs

I'm also hoping the students following them will help me improve them. I'd like each student to open at least one PR to
improve a lesson. Fix something that wasn't clear, add something missing, add more useful links to other content online,
etc.

## Setup

For the GPU lessons we'll need to confirm ILGPU works with your system. In the short term we'll use a custom build from
dev branch of ILGPU v2. To check if it can see your devices use
the [.NET 10 GPU verification sample](GPU/examples/csharp/ILGPU_Verify/README.md).
