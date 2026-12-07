public static class MatrixMath
{
    public static float[] Multiply(float[] a, float[] b, int M, int K, int N)
    {
        var c = new float[M * N];
        for (int row = 0; row < M; row++)
        {
            for (int col = 0; col < N; col++)
            {
                float sum = 0;
                for (int k = 0; k < K; k++)
                    sum += a[row * K + k] * b[k * N + col];
                c[row * N + col] = sum;
            }
        }
        return c;
    }

    public static float[] MultiplyAcrossColumns(float[] a, float[] b, int M, int K, int N)
    {
        var c = new float[M * N];
        for (int row = 0; row < M; row++)
        {
            for (int k = 0; k < K; k++)
            {
                float input = a[row * K + k];
                for (int col = 0; col < N; col++)
                    c[row * N + col] += input * b[k * N + col];
            }
        }
        return c;
    }
}
