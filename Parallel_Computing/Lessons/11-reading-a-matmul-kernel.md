# 11. Reading a kernel you didn't write

At the end of Lesson 10, each thread still read two values from shared memory for every multiply. What if it could use
one of those values again? Simon Boehm tries that idea in
his [CUDA matrix multiplication worklog](https://siboehm.com/articles/22/CUDA-MMM). This is an excellent writeup of how
to do matrix multiplication on a GPU, from simple to quite complex. It's been my goal with these lessons to get you to
the point where you can read this. I hope we did that!

Look at rows 3 and 4 of his [opening table](https://siboehm.com/articles/22/CUDA-MMM). His shared-tile kernel reaches
**2,980 GFLOP/s** on an NVIDIA A6000. The next kernel reaches **8,475 GFLOP/s** on the same GPU.

You already know his [Kernel 3](https://siboehm.com/articles/22/CUDA-MMM#kernel-3-shared-memory-cache-blocking) -- we
just built it in the last lesson. Boehm calls global memory **GMEM** and shared memory **SMEM**. Here’s the multiply
from our inner loop alongside his. In both kernels, a thread reads across a shared row of A and down a shared column of
B. Our `j` and his `dotIdx` select the same term in the dot product.

| Our Lesson 10                                                                 | Boehm’s Kernel 3                                                                            |
|-------------------------------------------------------------------------------|---------------------------------------------------------------------------------------------|
| `sum +=`<br>`tileA[localRow * width + j] *`<br>`tileB[j * width + localCol];` | `tmp +=`<br>`As[threadRow * BLOCKSIZE + dotIdx] *`<br>`Bs[dotIdx * BLOCKSIZE + threadCol];` |

## A reading aid for Kernel 3

If you’re tracing the CUDA around that multiply, the pointer updates are easiest to read against our sliding tiles. (You
can also [pick up at Kernel 4](#pick-up-at-kernel-4) now.)

![Lesson 10’s tiles. A moves right by one tile width, B moves down by the same number of rows, and the block keeps its tile of C.](figures/matmul-global-tiles.svg)

Our C# loop advances `start`. Boehm moves the starting addresses, or **pointers**, for his next two loads. Adding one to
a pointer to a float moves it by one float. His `BLOCKSIZE` is the edge of a Kernel 3 tile, our `width`.

| In his outer loop    | In our drawing                                           |
|----------------------|----------------------------------------------------------|
| `A += BLOCKSIZE`     | Move right one tile width in A.                          |
| `B += BLOCKSIZE * N` | Move down one tile height in B. Each row has `N` floats. |

The block keeps its C pointer at the corner of its output tile. It can move the A and B pointers as soon as the inputs
are in shared memory. The two calls to `__syncthreads()` do the job of our two barriers. At the first barrier, the
threads wait until both tiles are full. At the second, they wait until everyone has finished reading those tiles.

A few names come from outside the
excerpt. [Complete Kernel 3 source](https://github.com/siboehm/SGEMM_CUDA/blob/master/src/kernels/3_kernel_shared_mem_blocking.cuh)

| Names                                   | Where they come from                                                                                                                                                                                                                    |
|-----------------------------------------|-----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `M, K, N` and `A, B, C`                 | The caller passes the dimensions and the starting addresses. A has shape M × K, B has shape K × N, and C has shape M × N. The caller selects `BLOCKSIZE` at compile time.                                                               |
| `cRow, cCol` and `threadRow, threadCol` | CUDA supplies the block coordinates and the thread ID. Boehm takes the block row and column from `blockIdx.x` and `blockIdx.y`. He divides the thread ID by `BLOCKSIZE` for its local row and takes the remainder for its local column. |
| `bkIdx, dotIdx, tmp`                    | The outer loop sets the round’s first feature. The inner loop picks a feature within the round. The thread keeps its running sum in `tmp`.                                                                                              |
| `alpha, beta`                           | The caller supplies these for the final write, `C = alpha*(A×B) + beta*C`. With 1 and 0 and an initially zero C, we get our matrix product.                                                                                             |

## Pick up at Kernel 4

In Lesson 10 all three tiles were square, so one `width` described them all. Boehm changes their shapes in Kernel 4.
Here’s one block during one round, with the names and sizes he chose.

![The A tile has BM = 64 rows and BK = 8 features. The B tile has the same 8 features and BN = 64 columns. In the 64 × 64 output tile, one thread owns a vertical strip of TM = 8 cells in one column.](figures/matmul-kernel4-tiles.svg)

Boehm opens with the size of the block’s shared memory. You can read his arithmetic right off the two input tiles. A
contributes 64 × 8 floats and B contributes 8 × 64, for **1,024 floats** in all. That 8 is `BK`, the **features per
round**. Over in C, `TM` counts **output rows per thread**. He chose 8 for that too. Each cell in the amber strip gets
its own running sum in the thread’s `threadResults` array.

Open Kernel 4 and find the line that loads the weight into `Btmp`. **How many output sums use that weight before the
thread loads another one?** Look at the loop immediately below the load. Its counter `resIdx` visits one sum for each
cell in the strip, from 0 through `TM - 1`. That gives you eight sums from one shared read of
B. [Continue with Kernel 4 in Boehm’s worklog](https://siboehm.com/articles/22/CUDA-MMM#kernel-4-1d-blocktiling-for-calculating-multiple-results-per-thread)
