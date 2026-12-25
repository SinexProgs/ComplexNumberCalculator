using OpenTK.Graphics.OpenGL4;

namespace ComplexNumberCalculator;

public static class Shaders
{
    public const string FullscreenQuadVertexSource =
    """
    #version 330 core

    layout(location = 0) in vec2 aPosition;

    out vec2 vNdc;

    void main()
    {
        vNdc = aPosition;
        gl_Position = vec4(aPosition, 0.0, 1.0);
    }
    """;

    private const string GridFragmentSource =
    """
    #version 330 core

    in vec2 vNdc;
    out vec4 FragColor;

    uniform vec4 uView;

    void main()
    {
        vec2 worldPos = uView.xy + vNdc * uView.zw;
        vec2 pxSize = max(fwidth(worldPos), vec2(1e-6));
        float pixelsPerUnit = 1.0 / max(pxSize.x, pxSize.y);

        vec2 gridDist = abs(fract(worldPos - 0.5) - 0.5) / pxSize;
        float gridLine = 1.0 - smoothstep(0.0, 1.15, min(gridDist.x, gridDist.y));
        float gridAlpha = 0.25 * gridLine * smoothstep(3.0, 10.0, pixelsPerUnit);

        vec2 axisDist = abs(worldPos) / pxSize;
        float axisMask = 1.0 - smoothstep(0.75, 1.65, min(axisDist.x, axisDist.y));

        float alpha = max(gridAlpha, axisMask);
        if (alpha <= 1e-6)
            discard;

        vec3 gridColor = vec3(0.5, 0.75, 0.85);
        vec3 axisColor = vec3(1.0, 1.0, 1.0);
        vec3 color = mix(gridColor, axisColor, axisMask);

        FragColor = vec4(color, alpha);
    }
    """;

    private const string LineVertexSource =
    """
    #version 330 core

    layout(location = 0) in vec2 aPosition;
    layout(location = 1) in vec4 aColor;

    uniform vec4 uView;
    out vec4 vColor;

    void main()
    {
        vec2 ndc = (aPosition - uView.xy) / uView.zw;
        gl_Position = vec4(ndc, 0.0, 1.0);
        vColor = aColor;
    }
    """;

    private const string LineFragmentSource =
    """
    #version 330 core

    in vec4 vColor;
    out vec4 FragColor;

    void main()
    {
        FragColor = vColor;
    }
    """;

    public static int GridProgram { get; private set; }
    public static int LineProgram { get; private set; }

    public static void Compile()
    {
        GridProgram = CompileShaderProgram(FullscreenQuadVertexSource, GridFragmentSource);
        LineProgram = CompileShaderProgram(LineVertexSource, LineFragmentSource);
    }

    private static int CompileShaderProgram(string vertexSource, string fragmentSource)
    {
        int vertexShader = CompileShader(ShaderType.VertexShader, vertexSource);
        int fragmentShader = CompileShader(ShaderType.FragmentShader, fragmentSource);

        int shaderProgram = GL.CreateProgram();
        GL.AttachShader(shaderProgram, vertexShader);
        GL.AttachShader(shaderProgram, fragmentShader);
        GL.LinkProgram(shaderProgram);

        GL.GetProgram(shaderProgram, GetProgramParameterName.LinkStatus, out int status);
        if (status == 0)
            throw new InvalidOperationException(GL.GetProgramInfoLog(shaderProgram));

        GL.DetachShader(shaderProgram, vertexShader);
        GL.DetachShader(shaderProgram, fragmentShader);
        GL.DeleteShader(vertexShader);
        GL.DeleteShader(fragmentShader);

        return shaderProgram;
    }

    private static int CompileShader(ShaderType type, string source)
    {
        int shader = GL.CreateShader(type);
        GL.ShaderSource(shader, source);
        GL.CompileShader(shader);

        GL.GetShader(shader, ShaderParameter.CompileStatus, out int status);
        if (status == 0)
            throw new InvalidOperationException(GL.GetShaderInfoLog(shader));

        return shader;
    }

    public static void Unload()
    {
        GL.DeleteProgram(GridProgram);
        GL.DeleteProgram(LineProgram);
    }
}
