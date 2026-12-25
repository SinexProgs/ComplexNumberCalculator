using System.Runtime.InteropServices;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace ComplexNumberCalculator;

public static class LineRenderer
{
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct Vertex2D(Vector2 position, Color4 color)
    {
        public const int PositionSize = sizeof(float) * 2;
        public const int ColorSize = sizeof(float) * 4;
        public const int Size = PositionSize + ColorSize;
        
        public float X = position.X;
        public float Y = position.Y;
        
        public float R = color.R;
        public float G = color.G;
        public float B = color.B;
        public float A = color.A;
    }

    private static readonly List<Vertex2D> Vertices = new(256);

    private static int _vertexArrayObject;
    private static int _vertexBufferObject;
    private static int _viewUniformLocation;

    private static Vector4 _view;
    private static float _pixelsPerUnit = 60f;

    private const float Epsilon = 1e-6f;

    public static void Init()
    {
        _vertexArrayObject = GL.GenVertexArray();
        GL.BindVertexArray(_vertexArrayObject);

        _vertexBufferObject = GL.GenBuffer();
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vertexBufferObject);

        GL.EnableVertexAttribArray(0);
        GL.VertexAttribPointer(0, 2, VertexAttribPointerType.Float, false, Vertex2D.Size, 0);

        GL.EnableVertexAttribArray(1);
        GL.VertexAttribPointer(1, 4, VertexAttribPointerType.Float, false, Vertex2D.Size, Vertex2D.PositionSize);

        GL.BindVertexArray(0);

        _viewUniformLocation = GL.GetUniformLocation(Shaders.LineProgram, "uView");
    }

    public static void Unload()
    {
        GL.BindVertexArray(0);
        GL.UseProgram(0);
        GL.DeleteBuffer(_vertexBufferObject);
        GL.DeleteVertexArray(_vertexArrayObject);
    }

    public static void Begin(Vector4 view, float pixelsPerUnit)
    {
        Vertices.Clear();
        _view = view;
        _pixelsPerUnit = MathF.Max(pixelsPerUnit, float.Epsilon);
    }

    public static void End()
    {
        if (Vertices.Count == 0)
            return;

        GL.Disable(EnableCap.DepthTest);
        GL.Enable(EnableCap.Blend);
        GL.BlendFunc(BlendingFactor.SrcAlpha, BlendingFactor.OneMinusSrcAlpha);

        GL.UseProgram(Shaders.LineProgram);
        GL.Uniform4(_viewUniformLocation, _view);

        GL.BindVertexArray(_vertexArrayObject);
        GL.BindBuffer(BufferTarget.ArrayBuffer, _vertexBufferObject);

        Span<Vertex2D> span = CollectionsMarshal.AsSpan(Vertices);
        GL.BufferData(BufferTarget.ArrayBuffer, span.Length * Vertex2D.Size, ref span[0], BufferUsageHint.StreamDraw);
        GL.DrawArrays(PrimitiveType.Triangles, 0, span.Length);

        GL.BindVertexArray(0);
        GL.UseProgram(0);
    }

    public static void DrawLine(Vector2 a, Vector2 b, Color4 color, float thicknessPx = 2f)
    {
        if (!IsFinite(a) || !IsFinite(b))
            return;

        Vector2 delta = b - a;
        float len = delta.Length;
        if (len <= Epsilon)
            return;

        Vector2 dir = delta / len;
        Vector2 normal = new(-dir.Y, dir.X);
        Vector2 offset = normal * ((thicknessPx * 0.5f) / _pixelsPerUnit);

        AddTriangle(a - offset, a + offset, b + offset, color);
        AddTriangle(b + offset, b - offset, a - offset, color);
    }

    public static void DrawVector(Vector2 from, Vector2 to, Color4 color, float thicknessPx = 2.5f, float headLenPx = 12f, float headWidthPx = 8f)
    {
        if (!IsFinite(from) || !IsFinite(to))
            return;

        Vector2 delta = to - from;
        float len = delta.Length;
        if (len <= Epsilon)
            return;

        Vector2 dir = delta / len;
        float headLen = headLenPx / _pixelsPerUnit;
        float headHalfW = (headWidthPx * 0.5f) / _pixelsPerUnit;

        if (len < headLen * 1.4f)
        {
            float scale = len / (headLen * 1.4f);
            headLen *= scale;
            headHalfW *= scale;
        }

        Vector2 shaftEnd = to - dir * headLen;
        DrawLine(from, shaftEnd, color, thicknessPx);

        Vector2 normal = new(-dir.Y, dir.X);
        AddTriangle(to, shaftEnd + normal * headHalfW, shaftEnd - normal * headHalfW, color);
    }

    private static void AddTriangle(Vector2 p0, Vector2 p1, Vector2 p2, Color4 color)
    {
        Vertices.Add(new Vertex2D(p0, color));
        Vertices.Add(new Vertex2D(p1, color));
        Vertices.Add(new Vertex2D(p2, color));
    }

    private static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);
}
