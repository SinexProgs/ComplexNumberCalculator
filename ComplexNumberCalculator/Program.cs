using System.Diagnostics.CodeAnalysis;

namespace ComplexNumberCalculator;

class Program
{
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(OpenTK.Windowing.Desktop.GameWindow))]
    static void Main(string[] args)
    {
        using var window = new CalculatorWindow(1280, 720, "Калькулятор Комплексных Чисел");
        window.Run();
    }
}
