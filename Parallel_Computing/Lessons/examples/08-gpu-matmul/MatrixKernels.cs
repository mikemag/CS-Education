using ILGPU;
using ILGPU.Runtime;
using View = ILGPU.Runtime.ArrayView1D<float, ILGPU.Stride1D.Dense>;

static class MatrixKernels
{
    public const int MaxWidth = 16;

    public static void Launch(AcceleratorStream stream, int lesson, int width,
        int m, int n, int K, View a, View b, View c)
    {
        int blockRows = (m + width - 1) / width;
        int blockCols = (n + width - 1) / width;
        var config = new KernelConfig(blockRows * blockCols, width * width);
        switch (lesson)
        {
            case 8:
                stream.Launch(in config, _ => RowsFirst(a, b, c, m, n, K, width, blockCols));
                break;
            case 9:
                stream.Launch(in config, _ => ColsFirst(a, b, c, m, n, K, width, blockCols));
                break;
            case 10:
                if (width > MaxWidth || m % width != 0 || n % width != 0 || K % width != 0)
                    throw new System.ArgumentException("Use whole tiles within the shared arrays.");
                stream.Launch(in config, _ => Tiled(a, b, c, n, K, width, blockCols));
                break;
        }
    }

    internal static void RowsFirst(View a, View b, View c, int m, int n, int K,
        int width, int blockCols)
    {
        int block = (int)Grid.Index;
        int localRow = Group.Index % width;
        int localCol = Group.Index / width;
        int row = (block / blockCols) * width + localRow;
        int col = (block % blockCols) * width + localCol;
        if (row >= m || col >= n)
            return;

        float sum = 0;
        for (int k = 0; k < K; k++)
            sum += a[row * K + k] * b[k * n + col];
        c[row * n + col] = sum;
    }

    internal static void ColsFirst(View a, View b, View c, int m, int n, int K,
        int width, int blockCols)
    {
        int block = (int)Grid.Index;
        int localRow = Group.Index / width;
        int localCol = Group.Index % width;
        int row = (block / blockCols) * width + localRow;
        int col = (block % blockCols) * width + localCol;
        if (row >= m || col >= n)
            return;

        float sum = 0;
        for (int k = 0; k < K; k++)
            sum += a[row * K + k] * b[k * n + col];
        c[row * n + col] = sum;
    }

    internal static void Tiled(View a, View b, View c, int n, int K,
        int width, int blockCols)
    {
        int block = (int)Grid.Index;
        int localRow = Group.Index / width;
        int localCol = Group.Index % width;
        int row = (block / blockCols) * width + localRow;
        int col = (block % blockCols) * width + localCol;
        var tileA = Group.GetSharedMemory<float>(MaxWidth * MaxWidth);
        var tileB = Group.GetSharedMemory<float>(MaxWidth * MaxWidth);

        float sum = 0;
        for (int start = 0; start < K; start += width)
        {
            tileA[Group.Index] = a[row * K + start + localCol];
            tileB[Group.Index] = b[(start + localRow) * n + col];
            Group.Barrier();

            for (int j = 0; j < width; j++)
                sum += tileA[localRow * width + j] * tileB[j * width + localCol];

            Group.Barrier();
        }
        c[row * n + col] = sum;
    }
}
