using System.Globalization;
using System.Numerics;
using Dear_ImGui_Sample.Backends;
using ImGuiNET;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OTKVector2 = OpenTK.Mathematics.Vector2;
using OTKVector4 = OpenTK.Mathematics.Vector4;
using SNVector2 = System.Numerics.Vector2;
using SNVector4 = System.Numerics.Vector4;

namespace ComplexNumberCalculator;

public class CalculatorWindow : GameWindow
{
    public enum Operation
    {
        Conjugate,
        Add,
        Subtract,
        Multiply,
        Divide,
        Power,
        Root
    }

    private static readonly Color4 ColorA = Color4.IndianRed;
    private static readonly Color4 ColorB = Color4.RoyalBlue;
    private static readonly Color4 ColorResult = Color4.LimeGreen;

    private string _aNumberString = "1 + i";
    private string _bNumberString = "2 + 4i";
    private string[] _resultStrings = [""];

    private string _prevANumberString = "";
    private string _prevBNumberString = "";

    private (Complex number, ComplexForm form) _aComplexNumber;
    private (Complex number, ComplexForm form) _bComplexNumber;
    private Complex[] _resultComplexNumbers = [];
    private string _resultError = "";

    private int _selectedOperation = 1;
    private readonly string[] _operationItems = ComplexUtils.GetEnumNames<Operation>(ComplexUtils.GetOperationName);

    private int _selectedResultForm = 0;
    private readonly string[] _resultFormItems = ComplexUtils.GetEnumNames<ComplexForm>(ComplexUtils.GetFormName, ComplexForm.Algebraic);

    private int _n = 2;

    private OTKVector2 _viewCenter = OTKVector2.Zero;
    private float _pixelsPerUnit = 60f;

    public CalculatorWindow(int width, int height, string title) : base(
        GameWindowSettings.Default,
        new NativeWindowSettings
        {
            ClientSize = (width, height),
            Title = title,
            NumberOfSamples = 4
        })
    {
    }

    protected override void OnLoad()
    {
        base.OnLoad();

        GL.ClearColor(0.075f, 0.075f, 0.1f, 1f);
        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Multisample);

        Shaders.Compile();
        InitImGui();
        GridRenderer.Init();
        LineRenderer.Init();

        UpdateInputsAndCalculate(force: true);
    }

    protected override void OnUnload()
    {
        base.OnUnload();

        LineRenderer.Unload();
        GridRenderer.Unload();
        Shaders.Unload();
    }

    private void InitImGui()
    {
        ImGui.CreateContext();
        ImGuiIOPtr io = ImGui.GetIO();
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableKeyboard;
        io.ConfigFlags |= ImGuiConfigFlags.NavEnableGamepad;
        io.ConfigFlags |= ImGuiConfigFlags.DockingEnable;
        io.ConfigFlags |= ImGuiConfigFlags.ViewportsEnable;
        io.Fonts.AddFontFromFileTTF("JetBrainsMono-Regular.ttf", 20, null,
            io.Fonts.GetGlyphRangesCyrillic());

        ImGui.StyleColorsDark();

        ImGuiStylePtr style = ImGui.GetStyle();
        if ((io.ConfigFlags & ImGuiConfigFlags.ViewportsEnable) != 0)
            style.WindowRounding = 8.0f;

        ImguiImplOpenTK4.Init(this);
        ImguiImplOpenGL3.Init();
    }

    protected override void OnRenderFrame(FrameEventArgs e)
    {
        base.OnRenderFrame(e);

        RenderImGui();

        GL.Viewport(0, 0, FramebufferSize.X, FramebufferSize.Y);
        GL.Clear(ClearBufferMask.ColorBufferBit);

        RenderPlane();

        ImguiImplOpenGL3.RenderDrawData(ImGui.GetDrawData());
        if (ImGui.GetIO().ConfigFlags.HasFlag(ImGuiConfigFlags.ViewportsEnable))
        {
            ImGui.UpdatePlatformWindows();
            ImGui.RenderPlatformWindowsDefault();
            Context.MakeCurrent();
        }

        SwapBuffers();
    }

    private void RenderImGui()
    {
        ImguiImplOpenGL3.NewFrame();
        ImguiImplOpenTK4.NewFrame();
        ImGui.NewFrame();

        ImGuiViewportPtr vp = ImGui.GetMainViewport();
        HandlePlaneInput(vp.Pos, vp.Size);
        DrawAxisNumbers(ImGui.GetBackgroundDrawList(vp), vp.Pos, vp.Size);

        ImGui.DockSpaceOverViewport(0, vp, ImGuiDockNodeFlags.PassthruCentralNode);

        if (ImGui.Begin("Калькулятор Комплексных Чисел"))
        {
            int prevOp = _selectedOperation;
            ImGui.Combo("Операция", ref _selectedOperation, _operationItems, _operationItems.Length);
            Operation op = (Operation)_selectedOperation;

            ImGui.Dummy(new SNVector2(0f, 16f));

            ImGui.Text("a =");
            ImGui.SameLine();
            ImGui.InputText("##aNum", ref _aNumberString, 128);
            ImGui.SameLine();
            ImGui.Text($"Форма: {_aComplexNumber.form.GetFormName()}");

            bool changed = _selectedOperation != prevOp;

            if (NeedsSecondOperand(op))
            {
                ImGui.Text("b =");
                ImGui.SameLine();
                ImGui.InputText("##bNum", ref _bNumberString, 128);
                ImGui.SameLine();
                ImGui.Text($"Форма: {_bComplexNumber.form.GetFormName()}");
            }
            else if (op is Operation.Power or Operation.Root)
            {
                int prevN = _n;
                ImGui.Text("n =");
                ImGui.SameLine();
                ImGui.InputInt("##nNum", ref _n);
                if (op == Operation.Root)
                    _n = Math.Clamp(_n, 1, 64);
                else
                    _n = Math.Clamp(_n, -64, 64);
                changed |= _n != prevN;
            }

            ImGui.Dummy(new SNVector2(0f, 16f));

            int prevForm = _selectedResultForm;
            if (!string.IsNullOrEmpty(_resultError) || _resultStrings.Length <= 1)
            {
                ImGui.Text("c =");
                ImGui.SameLine();
                string resText = !string.IsNullOrEmpty(_resultError) ? _resultError : (_resultStrings.Length == 1 ? _resultStrings[0] : "");
                ImGui.InputText("##resultNum", ref resText, 128, ImGuiInputTextFlags.ReadOnly | ImGuiInputTextFlags.AutoSelectAll);
                ImGui.SameLine();
                ImGui.Text("Форма:");
                ImGui.SameLine();
                ImGui.Combo("##resultForm", ref _selectedResultForm, _resultFormItems, _resultFormItems.Length);
            }
            else
            {
                ImGui.Text("Форма:");
                ImGui.SameLine();
                ImGui.Combo("##resultForm", ref _selectedResultForm, _resultFormItems, _resultFormItems.Length);
                for (int i = 0; i < _resultStrings.Length; i++)
                {
                    ImGui.Text($"c{i} =");
                    ImGui.SameLine();
                    ImGui.InputText($"##resultNum{i}", ref _resultStrings[i], 128, ImGuiInputTextFlags.ReadOnly | ImGuiInputTextFlags.AutoSelectAll);
                }
            }

            changed |= _selectedResultForm != prevForm;
            UpdateInputsAndCalculate(force: changed);
        }
        ImGui.End();

        DrawVectorLabels(ImGui.GetBackgroundDrawList(vp), vp.Pos, vp.Size);

        ImGui.Render();
    }

    private void UpdateInputsAndCalculate(bool force)
    {
        bool changed = force;

        if (_aNumberString != _prevANumberString)
        {
            _prevANumberString = _aNumberString;
            if (!ComplexUtils.TryParse(_aNumberString, out _aComplexNumber.number, out _aComplexNumber.form))
                _aComplexNumber.form = ComplexForm.Invalid;
            changed = true;
        }

        if (_bNumberString != _prevBNumberString)
        {
            _prevBNumberString = _bNumberString;
            if (!ComplexUtils.TryParse(_bNumberString, out _bComplexNumber.number, out _bComplexNumber.form))
                _bComplexNumber.form = ComplexForm.Invalid;
            changed = true;
        }

        if (!changed)
            return;

        Operation op = (Operation)_selectedOperation;
        if (_aComplexNumber.form == ComplexForm.Invalid || (NeedsSecondOperand(op) && _bComplexNumber.form == ComplexForm.Invalid))
        {
            _resultComplexNumbers = [];
            _resultError = "Неверный ввод";
            _resultStrings = [_resultError];
            return;
        }

        if (!ComplexUtils.TryCalculate(op, _aComplexNumber.number, _bComplexNumber.number, _n, out _resultComplexNumbers, out _resultError))
        {
            _resultComplexNumbers = [];
            _resultStrings = [_resultError];
            return;
        }

        ComplexForm outForm = (ComplexForm)(_selectedResultForm + 1);
        _resultStrings = new string[_resultComplexNumbers.Length];
        for (int i = 0; i < _resultComplexNumbers.Length; i++)
            _resultStrings[i] = ComplexUtils.Format(_resultComplexNumbers[i], outForm);
    }

    private void RenderPlane()
    {
        SNVector2 vpSize = ImGui.GetMainViewport().Size;
        OTKVector4 view = GetViewVector(vpSize);

        GridRenderer.Render(view);

        LineRenderer.Begin(view, _pixelsPerUnit);

        Operation op = (Operation)_selectedOperation;
        
        if (_aComplexNumber.form != ComplexForm.Invalid)
            LineRenderer.DrawVector(OTKVector2.Zero, ToVec(_aComplexNumber.number), ColorA);

        if (NeedsSecondOperand(op) && _bComplexNumber.form != ComplexForm.Invalid)
            LineRenderer.DrawVector(OTKVector2.Zero, ToVec(_bComplexNumber.number), ColorB);

        foreach (Complex res in _resultComplexNumbers)
            LineRenderer.DrawVector(OTKVector2.Zero, ToVec(res), ColorResult);

        LineRenderer.End();
    }

    private void HandlePlaneInput(SNVector2 vpPos, SNVector2 vpSize)
    {
        var io = ImGui.GetIO();
        if (io.WantCaptureMouse)
            return;

        if (ImGui.IsMouseDragging(ImGuiMouseButton.Left) || ImGui.IsMouseDragging(ImGuiMouseButton.Right))
        {
            SNVector2 delta = io.MouseDelta;
            _viewCenter += new OTKVector2(-delta.X / _pixelsPerUnit, delta.Y / _pixelsPerUnit);
        }

        if (MathF.Abs(io.MouseWheel) > 0.01f)
        {
            OTKVector2 worldBefore = ScreenToWorld(io.MousePos, vpPos, vpSize);
            _pixelsPerUnit = Math.Clamp(_pixelsPerUnit * MathF.Pow(1.15f, io.MouseWheel), 0.1f, 5000f);
            OTKVector2 worldAfter = ScreenToWorld(io.MousePos, vpPos, vpSize);
            _viewCenter += worldBefore - worldAfter;
        }
    }

    private void DrawAxisNumbers(ImDrawListPtr drawList, SNVector2 vpPos, SNVector2 vpSize)
    {
        OTKVector2 tl = ScreenToWorld(vpPos, vpPos, vpSize);
        OTKVector2 br = ScreenToWorld(vpPos + vpSize, vpPos, vpSize);
        SNVector2 origin = WorldToScreen(OTKVector2.Zero, vpPos, vpSize);

        uint col = ImGui.GetColorU32(new SNVector4(1f, 1f, 1f, 0.75f));
        double step = ComputeStep(36.0 / _pixelsPerUnit);

        if (origin.Y >= vpPos.Y - 20 && origin.Y <= vpPos.Y + vpSize.Y + 20)
        {
            float y = Math.Clamp(origin.Y + 4f, vpPos.Y + 4f, vpPos.Y + vpSize.Y - 24f);
            for (double x = Math.Ceiling(tl.X / step) * step; x <= br.X; x += step)
            {
                if (Math.Abs(x) < step * 0.25) continue;
                SNVector2 p = WorldToScreen(new OTKVector2((float)x, 0f), vpPos, vpSize);
                drawList.AddText(new SNVector2(p.X - 6f, y), col, x.ToString("0.###", CultureInfo.InvariantCulture));
            }
        }

        if (origin.X >= vpPos.X - 40 && origin.X <= vpPos.X + vpSize.X + 40)
        {
            float x = Math.Clamp(origin.X + 6f, vpPos.X + 6f, vpPos.X + vpSize.X - 40f);
            for (double y = Math.Ceiling(br.Y / step) * step; y <= tl.Y; y += step)
            {
                if (Math.Abs(y) < step * 0.25) continue;
                SNVector2 p = WorldToScreen(new OTKVector2(0f, (float)y), vpPos, vpSize);
                drawList.AddText(new SNVector2(x, p.Y - 10f), col, y.ToString("0.###", CultureInfo.InvariantCulture) + "i");
            }
        }
    }

    private void DrawVectorLabels(ImDrawListPtr drawList, SNVector2 vpPos, SNVector2 vpSize)
    {
        Operation op = (Operation)_selectedOperation;

        if (_aComplexNumber.form != ComplexForm.Invalid)
            DrawVectorLabel(drawList, vpPos, vpSize, _aComplexNumber.number, "a", ColorA);

        if (NeedsSecondOperand(op) && _bComplexNumber.form != ComplexForm.Invalid)
            DrawVectorLabel(drawList, vpPos, vpSize, _bComplexNumber.number, "b", ColorB);

        if (_resultComplexNumbers.Length == 1)
        {
            DrawVectorLabel(drawList, vpPos, vpSize, _resultComplexNumbers[0], "c", ColorResult);
        }
        else
        {
            for (int i = 0; i < _resultComplexNumbers.Length; i++)
                DrawVectorLabel(drawList, vpPos, vpSize, _resultComplexNumbers[i], $"c{i}", ColorResult);
        }
    }

    private void DrawVectorLabel(ImDrawListPtr drawList, SNVector2 vpPos, SNVector2 vpSize, Complex c, string text, Color4 color)
    {
        if (!double.IsFinite(c.Real) || !double.IsFinite(c.Imaginary))
            return;

        OTKVector2 tip = ToVec(c);
        SNVector2 screenPos = WorldToScreen(tip, vpPos, vpSize);
        OTKVector2 dir = tip.LengthSquared > float.Epsilon ? OTKVector2.Normalize(tip) : new OTKVector2(1f, 1f);
        SNVector2 offset = new(dir.X * 10f + 4f, -dir.Y * 10f - 10f);

        uint col = ImGui.GetColorU32(new SNVector4(color.R, color.G, color.B, 1f));
        drawList.AddText(screenPos + offset, col, text);
    }

    private static double ComputeStep(double minStep)
    {
        if (minStep <= 1.0) return 1.0;
        double exp = Math.Pow(10.0, Math.Floor(Math.Log10(minStep)));
        double frac = minStep / exp;
        double nice = frac <= 1.0 ? 1.0 : frac <= 2.0 ? 2.0 : frac <= 5.0 ? 5.0 : 10.0;
        return Math.Max(1.0, nice * exp);
    }

    private OTKVector4 GetViewVector(SNVector2 vpSize) =>
        new(_viewCenter.X, _viewCenter.Y, vpSize.X * 0.5f / _pixelsPerUnit, vpSize.Y * 0.5f / _pixelsPerUnit);

    private SNVector2 WorldToScreen(OTKVector2 world, SNVector2 vpPos, SNVector2 vpSize) =>
        new(vpPos.X + vpSize.X * 0.5f + (world.X - _viewCenter.X) * _pixelsPerUnit,
            vpPos.Y + vpSize.Y * 0.5f - (world.Y - _viewCenter.Y) * _pixelsPerUnit);

    private OTKVector2 ScreenToWorld(SNVector2 screen, SNVector2 vpPos, SNVector2 vpSize) =>
        new(_viewCenter.X + (screen.X - (vpPos.X + vpSize.X * 0.5f)) / _pixelsPerUnit,
            _viewCenter.Y - (screen.Y - (vpPos.Y + vpSize.Y * 0.5f)) / _pixelsPerUnit);

    private static bool NeedsSecondOperand(Operation op) =>
        op is Operation.Add or Operation.Subtract or Operation.Multiply or Operation.Divide;

    private static OTKVector2 ToVec(Complex c) => new((float)c.Real, (float)c.Imaginary);

    protected override void OnFramebufferResize(FramebufferResizeEventArgs e)
    {
        base.OnFramebufferResize(e);
        GL.Viewport(0, 0, e.Width, e.Height);
    }
}
