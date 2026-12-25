using System.Numerics;
using Xunit;

namespace ComplexNumberCalculator.Tests;

public class ComplexUtilsTests
{
    private static void AssertComplexNear(Complex actual, Complex expected, double tolerance = 1e-9)
    {
        double diff = (actual - expected).Magnitude;
        Assert.True(diff <= tolerance, $"Expected {expected}, got {actual} (diff={diff})");
    }

    [Theory]
    [InlineData("3 - 2i", ComplexForm.Algebraic, 3.0, -2.0)]
    [InlineData("-i", ComplexForm.Algebraic, 0.0, -1.0)]
    [InlineData("5", ComplexForm.Algebraic, 5.0, 0.0)]
    [InlineData("2 * (cos(0.5) + i * sin(0.5))", ComplexForm.Trigonometric, 1.7551651237807455, 0.958851077208406)]
    [InlineData("2 * e^(i * 0.5)", ComplexForm.Exponential, 1.7551651237807455, 0.958851077208406)]
    [InlineData("3 * exp(-0.5i)", ComplexForm.Exponential, 2.6327476856711183, -1.438276615812609)]
    public void TryParse_ParsesAllThreeForms(string input, ComplexForm expectedForm, double expectedRe, double expectedIm)
    {
        bool ok = ComplexUtils.TryParse(input, out Complex actual, out ComplexForm form);

        Assert.True(ok);
        Assert.Equal(expectedForm, form);
        AssertComplexNear(actual, new Complex(expectedRe, expectedIm));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("cos(1) + i * sin(2)")]
    public void TryParse_RejectsInvalidInput(string input)
    {
        bool ok = ComplexUtils.TryParse(input, out _, out ComplexForm form);

        Assert.False(ok);
        Assert.Equal(ComplexForm.Invalid, form);
    }

    [Theory]
    [InlineData(ComplexForm.Algebraic)]
    [InlineData(ComplexForm.Trigonometric)]
    [InlineData(ComplexForm.Exponential)]
    public void Format_RoundTripsAllForms(ComplexForm form)
    {
        Complex original = new(1.5, -2.25);

        string formatted = ComplexUtils.Format(original, form, "G15");
        bool ok = ComplexUtils.TryParse(formatted, out Complex parsed, out ComplexForm parsedForm);

        Assert.True(ok);
        Assert.Equal(form, parsedForm);
        AssertComplexNear(parsed, original);
    }

    [Fact]
    public void TryCalculate_BasicOperations_ReturnExpectedValues()
    {
        Complex a = new(3, 4);
        Complex b = new(1, -2);

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Conjugate, a, b, 0, out var conj, out _));
        AssertComplexNear(conj[0], new Complex(3, -4));

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Add, a, b, 0, out var add, out _));
        AssertComplexNear(add[0], new Complex(4, 2));

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Subtract, a, b, 0, out var sub, out _));
        AssertComplexNear(sub[0], new Complex(2, 6));

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Multiply, a, b, 0, out var mul, out _));
        AssertComplexNear(mul[0], a * b);

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Divide, a, b, 0, out var div, out _));
        AssertComplexNear(div[0], a / b);
    }

    [Fact]
    public void TryCalculate_PowerAndErrorCases_HandledCorrectly()
    {
        Complex a = new(1, 1);

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Power, a, Complex.Zero, 4, out var pow4, out _));
        AssertComplexNear(pow4[0], new Complex(-4, 0));

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Power, a, Complex.Zero, -2, out var powNeg2, out _));
        AssertComplexNear(powNeg2[0], new Complex(0, -0.5));

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Power, Complex.Zero, Complex.Zero, 0, out var pow0, out _));
        AssertComplexNear(pow0[0], Complex.One);

        Assert.False(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Divide, a, Complex.Zero, 0, out _, out _));
        Assert.False(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Power, Complex.Zero, Complex.Zero, -1, out _, out _));
    }

    [Fact]
    public void TryCalculate_Roots_ReturnsAllDistinctRoots()
    {
        Complex target = new(-16, 0);

        Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Root, target, Complex.Zero, 4, out var roots, out _));
        Assert.Equal(4, roots.Length);

        for (int i = 0; i < roots.Length; i++)
        {
            Assert.True(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Power, roots[i], Complex.Zero, 4, out var raised, out _));
            AssertComplexNear(raised[0], target, 1e-8);

            for (int j = i + 1; j < roots.Length; j++)
                Assert.True((roots[i] - roots[j]).Magnitude > 1e-3);
        }

        Assert.False(ComplexUtils.TryCalculate(CalculatorWindow.Operation.Root, target, Complex.Zero, 0, out _, out _));
    }
}
