# 11. Reading a kernel you didn't write

Open Simon Boehm's [CUDA matrix multiplication worklog](https://siboehm.com/articles/22/CUDA-MMM) and look at his opening table. On an NVIDIA A6000 his naïve GPU kernel reached **309 GFLOP/s** and his shared-memory kernel reached **2,980 GFLOP/s**, about **9.6×** as fast. A GFLOP/s is a billion floating-point operations per second. A multiply-add counts as two. His table compares GPU computation with a tuned NVIDIA library, cuBLAS. Our opening chart uses the same throughput units for a 3,072-square product on an Apple GPU. Compare the changes between successive kernels within each chart; the hardware and matrix sizes differ.

You already know his first three algorithms. Enter at [Kernel 3, Shared Memory Cache-Blocking](https://siboehm.com/articles/22/CUDA-MMM#kernel-3-shared-memory-cache-blocking). Put his tiled loop beside the drawing below. We'll use **our** dimensions and tile width to translate the code.

![The fixed output tile from Lesson 10. Follow the arrow right through A, down through B, and keep the C pointer at the marked output tile.](figures/matmul-global-tiles.svg)

## Where his names come from

Some declarations are just above the excerpt in the [complete Kernel 3 source](https://github.com/siboehm/SGEMM_CUDA/blob/master/src/kernels/3_kernel_shared_mem_blocking.cuh). Here is the setup for reading that loop:

| Names in the listing | Who supplies them and what they locate |
|---|---|
| `M, K, N` and pointers `A, B, C` | The caller passes the dimensions and the starting addresses of the three global arrays. The row widths are `K`, `N` and `N`, respectively. |
| `BLOCKSIZE` | The caller selects a compile-time tile width. Picture our width of 16 as you trace it. |
| `cRow, cCol` | CUDA supplies a 2D block index. His code assigns `blockIdx.x` to the **block row** and `blockIdx.y` to the **block column**. For the highlighted tile starting at C row 48, column 80, the block coordinates are `(48/16, 80/16) = (3,5)`. |
| `threadRow, threadCol` | CUDA supplies `threadIdx.x`, the local ID for his 1D block. He divides it by the tile width for the local row and takes the remainder for the column. ID 39 gives `(2,7)`. |
| `As, Bs` | The kernel declares two shared arrays per block. These are our `tileA` and `tileB`. |
| `bkIdx, dotIdx, tmp` | The outer loop sets the first feature of the round, the inner loop selects a term inside the tile, and the thread keeps its dot product in `tmp` across rounds. |
| `alpha, beta` | The caller supplies the scalars in the final write, `C = alpha*(A×B) + beta*C`. Use 1 and 0 with an initially zero C to recover our product. The single-precision operation is called *SGEMM*. |

## Read the pointer updates against the drawing

A C++ pointer to `float` holds a starting address. Adding 16 advances it by **16 floats**. Boehm first moves the three pointers to the origins for this block. For block row 3 and block column 5, those are `A[48,0]`, `B[0,80]` and `C[48,80]`. Now follow the arrows for one round:

| Our C# loop | His CUDA loop |
|---|---|
| `start += width` moves the next A load 16 columns right. | `A += BLOCKSIZE` advances the A pointer by 16 floats. |
| The same `start` moves the next B load 16 rows down. | `B += BLOCKSIZE * N` advances the B pointer by `16 × 512 = 8,192` floats. |
| `c[row*N + col]` uses the original buffer and global coordinates. | The C pointer stays at the tile origin. Its final subscript uses local row and column, still with global row width `N`. |

By the third round the A pointer begins at offset **12320** and the B pointer at **16464**. Thread 39 fills its slot in each shared array, waits at `__syncthreads()` (our `Group.Barrier()`), and uses the shared values in its dot product. He advances his global pointers before doing the multiplies. That's safe because the round's inputs are already in shared memory. The second barrier protects those inputs until all readers finish.

## Pick up at Kernel 4

Give one thread two outputs in the same column. At `k = 0`, our dense layer gives the top output a first term of `−3 × 2` and the next output a first term of `−2 × 2`. Both use the same weight. Follow the amber arrows, then find where Boehm keeps that weight in [Kernel 4's inner loop](https://siboehm.com/articles/22/CUDA-MMM#kernel-4-1d-blocktiling-for-calculating-multiple-results-per-thread).

![One B value, B at row 0 and column 87, feeds two running sums. Each output uses a different A row.](figures/matmul-two-outputs.svg)

He calls it `Btmp`. The kernel reads one weight from shared memory into that thread-local variable, then reuses it while changing the output row. `threadResults` holds one running sum per output. The loop counter `resIdx` picks the sum, and the compile-time setting `TM` gives the number of output rows assigned to this thread. The sketch shows two; his example uses eight. In the same diagram, `BM` and `BN` give the output tile's height and width, and `BK` is the number of features processed in a round.

From here, follow his worklog in order. The performance discussion at the end of Kernel 3 is worth a second look once you've seen `Btmp`: the instruction listing shows two shared loads for one multiply-add. Now you know exactly which load Kernel 4 can reuse. [Kernel 3 profiling discussion](https://siboehm.com/articles/22/CUDA-MMM#occupancy-calculation-for-kernel-3)
