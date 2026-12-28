using System.Numerics;

namespace AstroNucleaus.Domain.LeadCycle;

/// <summary>
/// exp(A)·y by the Chebyshev rational approximation of order 16 in incomplete partial fraction form
/// (IPF-CRAM16; M. Pusa, Nucl. Sci. Eng. 182, 297 (2016)). Valid for matrices whose eigenvalues lie near the
/// negative real axis, as for decay and capture networks, whatever the length of the step.
/// </summary>
internal static class Cram16
{
    private const double Alpha0 = 2.124853710495224e-16;

    private static readonly (Complex Alpha, Complex Theta)[] Poles =
    [
        (new(+5.464930576870210e+3, -3.797983575308356e+4), new(+3.509103608414918, 8.436198985884374)),
        (new(+9.045112476907548e+1, -1.115537522430261e+3), new(+5.948152268951177, 3.587457362018322)),
        (new(+2.344818070467641e+2, -4.228020157070496e+2), new(-5.264971343442647, 16.22022147316793)),
        (new(+9.453304067358312e+1, -2.951294291446048e+2), new(+1.419375897185666, 10.92536348449672)),
        (new(+7.283792954673409e+2, -1.205646080220011e+5), new(+6.416177699099435, 1.194122393370139)),
        (new(+3.648229059594851e+1, -1.155509621409682e+2), new(+4.993174737717997, 5.996881713603942)),
        (new(+2.547321630156819e+1, -2.639500283021502e+1), new(-1.413928462488886, 13.49772569889275)),
        (new(+2.394538338734709e+1, -5.650522971778156e+0), new(-10.84391707869699, 19.27744616718165)),
    ];

    /// <summary>Returns exp(<paramref name="matrix"/>·<paramref name="dt"/>)·<paramref name="y"/>.</summary>
    public static double[] Apply(double[,] matrix, double dt, double[] y)
    {
        var n = y.Length;
        var result = (double[])y.Clone();
        var a = new Complex[n][];
        var b = new Complex[n];
        foreach (var (alpha, theta) in Poles)
        {
            for (var r = 0; r < n; r++)
            {
                a[r] = new Complex[n];
                for (var c = 0; c < n; c++)
                    a[r][c] = matrix[r, c] * dt;
                a[r][r] -= theta;
                b[r] = result[r];
            }

            Solve(a, b);
            for (var i = 0; i < n; i++)
                result[i] += 2 * (alpha * b[i]).Real;
        }

        for (var i = 0; i < n; i++)
            result[i] *= Alpha0;
        return result;
    }

    /// <summary>Gaussian elimination with partial pivoting; skips the many zeros of a network matrix.</summary>
    private static void Solve(Complex[][] a, Complex[] b)
    {
        var n = b.Length;
        for (var col = 0; col < n; col++)
        {
            var pivot = col;
            var best = Size(a[col][col]);
            for (var r = col + 1; r < n; r++)
            {
                if (Size(a[r][col]) > best)
                {
                    pivot = r;
                    best = Size(a[r][col]);
                }
            }

            (a[col], a[pivot]) = (a[pivot], a[col]);
            (b[col], b[pivot]) = (b[pivot], b[col]);
            for (var r = col + 1; r < n; r++)
            {
                if (a[r][col] == Complex.Zero)
                    continue;
                var factor = a[r][col] / a[col][col];
                for (var c = col + 1; c < n; c++)
                {
                    if (a[col][c] != Complex.Zero)
                        a[r][c] -= factor * a[col][c];
                }

                b[r] -= factor * b[col];
            }
        }

        for (var r = n - 1; r >= 0; r--)
        {
            for (var c = r + 1; c < n; c++)
            {
                if (a[r][c] != Complex.Zero)
                    b[r] -= a[r][c] * b[c];
            }

            b[r] /= a[r][r];
        }
    }

    private static double Size(Complex value) => Math.Abs(value.Real) + Math.Abs(value.Imaginary);
}
