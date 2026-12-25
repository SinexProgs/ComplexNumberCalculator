using System.Globalization;
using System.Numerics;

namespace ComplexNumberCalculator;

public enum ComplexForm
{
    Invalid,
    Algebraic,
    Trigonometric,
    Exponential
}

public static class ComplexUtils
{
    private const double Epsilon = 1e-6;

    public static bool TryParse(string input, out Complex result, out ComplexForm form)
    {
        return TryParse(input.AsSpan(), out result, out form);
    }

    public static bool TryParse(ReadOnlySpan<char> input, out Complex result, out ComplexForm form)
    {
        result = Complex.Zero;
        form = ComplexForm.Invalid;

        if (input.IsWhiteSpace())
            return false;

        Span<char> s = stackalloc char[input.Length];

        input.ToLowerInvariant(s);
        RemoveChar(s, ref s, ' ');
        RemoveChar(s, ref s, '\t');
        s.Replace(',', '.');

        if (s.Contains("cos(", StringComparison.InvariantCulture) && s.Contains("sin(", StringComparison.InvariantCulture))
        {
            if (TryParseTrigonometric(s, out result))
            {
                form = ComplexForm.Trigonometric;
                return true;
            }
            return false;
        }

        if (s.Contains("e^", StringComparison.InvariantCulture) || s.Contains("exp(", StringComparison.InvariantCulture))
        {
            if (TryParseExponential(s, out result))
            {
                form = ComplexForm.Exponential;
                return true;
            }
            return false;
        }

        if (TryParseAlgebraic(s, out result))
        {
            form = ComplexForm.Algebraic;
            return true;
        }

        return false;
    }

    private static bool TryParseAlgebraic(ReadOnlySpan<char> s, out Complex result)
    {
        result = Complex.Zero;
        double real = 0, imag = 0;
        bool hasReal = false, hasImag = false;

        int start = 0;
        for (int i = 1; i <= s.Length; i++)
        {
            bool isSplitPoint = i == s.Length || ((s[i] == '+' || s[i] == '-') && s[i - 1] != 'e');
            if (!isSplitPoint)
                continue;

            ReadOnlySpan<char> term = s[start..i];
            start = i;

            if (term.EndsWith('i'))
            {
                if (hasImag) return false;
                ReadOnlySpan<char> coeff = term[..^1].TrimEnd('*');
                if (!TryParseCoefficient(coeff, out imag))
                    return false;
                hasImag = true;
            }
            else
            {
                if (hasReal) return false;
                if (!double.TryParse(term, NumberStyles.Float, CultureInfo.InvariantCulture, out real))
                    return false;
                hasReal = true;
            }
        }

        if (!hasReal && !hasImag)
            return false;

        result = new Complex(real, imag);
        return true;
    }

    private static bool TryParseTrigonometric(ReadOnlySpan<char> s, out Complex result)
    {
        result = Complex.Zero;

        int cosIdx = s.IndexOf("cos(", StringComparison.Ordinal);
        int sinIdx = s.IndexOf("sin(", StringComparison.Ordinal);
        if (cosIdx < 0 || sinIdx < 0 || sinIdx < cosIdx)
            return false;

        ReadOnlySpan<char> prefix = s[..cosIdx].TrimEnd('(').TrimEnd('*');
        if (!TryParseCoefficient(prefix, out double r))
            return false;

        int cosEnd = s.IndexOf(')', cosIdx + 4);
        if (cosEnd < 0) return false;
        ReadOnlySpan<char> phi1Str = s[(cosIdx + 4)..cosEnd];

        int sinEnd = s.IndexOf(')', sinIdx + 4);
        if (sinEnd < 0) return false;
        ReadOnlySpan<char> phi2Str = s[(sinIdx + 4)..sinEnd];

        if (!double.TryParse(phi1Str, NumberStyles.Float, CultureInfo.InvariantCulture, out double phi1) ||
            !double.TryParse(phi2Str, NumberStyles.Float, CultureInfo.InvariantCulture, out double phi2))
            return false;

        if (Math.Abs(phi1 - phi2) > Epsilon)
            return false;

        ReadOnlySpan<char> between = s[(cosEnd + 1)..sinIdx];
        if (!between.Contains('i'))
            return false;

        int sinSign = between.StartsWith("-") ? -1 : between.StartsWith("+") ? 1 : 0;
        if (sinSign == 0)
            return false;

        result = new Complex(r * Math.Cos(phi1), sinSign * r * Math.Sin(phi1));
        return true;
    }

    private static bool TryParseExponential(ReadOnlySpan<char> s, out Complex result)
    {
        result = Complex.Zero;

        ReadOnlySpan<char> prefix;
        ReadOnlySpan<char> expPart;

        int expFuncIdx = s.IndexOf("exp(", StringComparison.Ordinal);
        if (expFuncIdx >= 0)
        {
            if (!s.EndsWith(')')) return false;
            prefix = s[..expFuncIdx].TrimEnd('*');
            expPart = s.Slice(expFuncIdx + 4, s.Length - expFuncIdx - 5);
        }
        else
        {
            int ePowIdx = s.IndexOf("e^", StringComparison.Ordinal);
            if (ePowIdx < 0) return false;
            prefix = s[..ePowIdx].TrimEnd('*');
            expPart = s[(ePowIdx + 2)..];

            if (expPart.StartsWith('(') && expPart.EndsWith(')'))
                expPart = expPart[1..^1];
        }

        if (!TryParseCoefficient(prefix, out double r))
            return false;

        int iIdx = expPart.IndexOf('i');
        if (iIdx < 0 || expPart[(iIdx + 1)..].Contains('i'))
            return false;

        Span<char> angleStr = stackalloc char[expPart.Length];
        RemoveAt(expPart, ref angleStr, iIdx);
        RemoveChar(angleStr, ref angleStr, '*');

        if (!TryParseCoefficient(angleStr, out double phi))
            return false;

        result = Complex.FromPolarCoordinates(r, phi);
        return true;
    }

    private static bool TryParseCoefficient(ReadOnlySpan<char> s, out double value)
    {
        switch (s)
        {
            case "":
            case "+":
                value = 1.0;
                return true;
            case "-":
                value = -1.0;
                return true;
            default:
                return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }

    private static void RemoveChar(ReadOnlySpan<char> source, ref Span<char> destination, char toRemove)
    {
        int destIndex = 0;
        foreach (char c in source)
        {
            if (c != toRemove)
                destination[destIndex++] = c;
        }
        destination = destination[..destIndex];
    }

    private static void RemoveAt(ReadOnlySpan<char> source, ref Span<char> destination, int index)
    {
        source[..index].CopyTo(destination);
        source[(index + 1)..].CopyTo(destination[index..]);
        destination = destination[..^1];
    }

    private static int IndexOf(this ReadOnlySpan<char> aSpan, char aChar, int startIndex)
    {
        int indexInSlice = aSpan[startIndex..].IndexOf(aChar);
        return indexInSlice == -1 ? -1 : startIndex + indexInSlice;
    }

    public static bool TryCalculate(CalculatorWindow.Operation operation, Complex a, Complex b, int n, out Complex[] results, out string error)
    {
        results = [];
        error = string.Empty;

        switch (operation)
        {
            case CalculatorWindow.Operation.Conjugate:
                results = [Complex.Conjugate(a)];
                return true;

            case CalculatorWindow.Operation.Add:
                results = [a + b];
                return true;

            case CalculatorWindow.Operation.Subtract:
                results = [a - b];
                return true;

            case CalculatorWindow.Operation.Multiply:
                results = [a * b];
                return true;

            case CalculatorWindow.Operation.Divide:
                if (b.Magnitude < Epsilon)
                {
                    error = "Деление на ноль";
                    return false;
                }
                results = [a / b];
                return true;

            case CalculatorWindow.Operation.Power:
                if (a.Magnitude < Epsilon && n < 0)
                {
                    error = "0 в отрицательной степени";
                    return false;
                }
                Complex pow = PowInt(a, n);
                if (!double.IsFinite(pow.Real) || !double.IsFinite(pow.Imaginary))
                {
                    error = "Переполнение";
                    return false;
                }
                results = [pow];
                return true;

            case CalculatorWindow.Operation.Root:
                if (n < 1)
                {
                    error = "n должно быть >= 1";
                    return false;
                }
                if (a.Magnitude < Epsilon)
                {
                    results = [Complex.Zero];
                    return true;
                }
                double r = Math.Pow(a.Magnitude, 1.0 / n);
                double phi = a.Phase;
                results = new Complex[n];
                for (int k = 0; k < n; k++)
                    results[k] = Complex.FromPolarCoordinates(r, (phi + 2.0 * Math.PI * k) / n);
                return true;

            default:
                error = "Неизвестная операция";
                return false;
        }
    }

    private static Complex PowInt(Complex z, int n)
    {
        if (n == 0) return Complex.One;

        long exp = n;
        if (exp < 0)
        {
            z = Complex.One / z;
            exp = -exp;
        }

        Complex result = Complex.One;
        Complex current = z;
        while (exp > 0)
        {
            if ((exp & 1L) != 0)
                result *= current;
            exp >>= 1;
            if (exp > 0)
                current *= current;
        }
        return result;
    }

    public static string Format(Complex number, ComplexForm form, string numberFormat = "0.###")
    {
        CultureInfo provider = CultureInfo.InvariantCulture;

        return form switch
        {
            ComplexForm.Algebraic => FormatAlgebraic(number, numberFormat, provider),
            ComplexForm.Trigonometric => FormatTrigonometric(number, numberFormat, provider),
            ComplexForm.Exponential => FormatExponential(number, numberFormat, provider),
            _ => "Неизвестная форма записи."
        };
    }

    private static double CleanZero(double v) => Math.Abs(v) < Epsilon ? 0.0 : v;

    private static string FormatAlgebraic(Complex c, string numberFormat, IFormatProvider provider)
    {
        double re = CleanZero(c.Real);
        double im = CleanZero(c.Imaginary);

        if (im == 0)
            return re.ToString(numberFormat, provider);

        if (re == 0)
        {
            if (Math.Abs(im - 1) < Epsilon) return "i";
            if (Math.Abs(im + 1) < Epsilon) return "-i";
            return $"{im.ToString(numberFormat, provider)}i";
        }

        string sign = im < 0 ? "-" : "+";
        double absIm = Math.Abs(im);
        string imPart = Math.Abs(absIm - 1) < Epsilon ? "i" : $"{absIm.ToString(numberFormat, provider)}i";

        return $"{re.ToString(numberFormat, provider)} {sign} {imPart}";
    }

    private static string FormatTrigonometric(Complex c, string numberFormat, IFormatProvider provider)
    {
        double r = CleanZero(c.Magnitude);
        double phi = r == 0 ? 0 : CleanZero(c.Phase);
        string phiStr = phi.ToString(numberFormat, provider);

        return $"{r.ToString(numberFormat, provider)} * (cos({phiStr}) + i * sin({phiStr}))";
    }

    private static string FormatExponential(Complex c, string numberFormat, IFormatProvider provider)
    {
        double r = CleanZero(c.Magnitude);
        double phi = r == 0 ? 0 : CleanZero(c.Phase);

        return $"{r.ToString(numberFormat, provider)} * e^(i * {phi.ToString(numberFormat, provider)})";
    }

    public static string GetFormName(this ComplexForm form)
    {
        return form switch
        {
            ComplexForm.Algebraic => "Алгебраическая",
            ComplexForm.Trigonometric => "Тригонометрическая",
            ComplexForm.Exponential => "Экспоненциальная",
            _ => "Неверная"
        };
    }

    public static string GetOperationName(this CalculatorWindow.Operation operation)
    {
        return operation switch
        {
            CalculatorWindow.Operation.Conjugate => "Сопряжение",
            CalculatorWindow.Operation.Add => "Сложение",
            CalculatorWindow.Operation.Subtract => "Вычитание",
            CalculatorWindow.Operation.Multiply => "Умножение",
            CalculatorWindow.Operation.Divide => "Деление",
            CalculatorWindow.Operation.Power => "Возведение в степень",
            CalculatorWindow.Operation.Root => "Вычисление корня",
            _ => "Неизвестная операция"
        };
    }

    public static string[] GetEnumNames<TEnum>(Func<TEnum, string> nameSelector, TEnum? min = null, TEnum? max = null) where TEnum : struct, Enum
    {
        var values = Enum.GetValues<TEnum>();
        var result = new string[values.Length];
        int resultIndex = 0;

        foreach (TEnum val in values)
        {
            if (min.HasValue && val.CompareTo(min.Value) < 0)
                continue;

            if (max.HasValue && val.CompareTo(max.Value) > 0)
                continue;

            result[resultIndex++] = nameSelector(val);
        }
        Array.Resize(ref result, resultIndex);

        return result;
    }
}
