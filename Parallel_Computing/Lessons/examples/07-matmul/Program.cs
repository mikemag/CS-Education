float[] a = [1, 2, 1, 0, 3, 4, 0, 1];
float[] b = [5, 6, 1, 7, 8, 2, 1, 2, 3, 3, 4, 5];
ShowProduct(a, b, 2, 3, 4, [20, 24, 8, 46, 54, 16]);

static void ShowProduct(float[] a, float[] b, int m, int n, int K, float[] expected)
{
    var c = MatrixMath.Multiply(a, b, m, n, K);
    Console.WriteLine($"{m} x {K} times {K} x {n}");
    for (int row = 0; row < m; row++)
        Console.WriteLine(string.Join("  ", c.AsSpan(row * n, n).ToArray()));
    var across = MatrixMath.MultiplyAcrossColumns(a, b, m, n, K);
    if (!c.SequenceEqual(expected) || !across.SequenceEqual(expected))
        throw new Exception("The product differs from the worked answer.");
}
