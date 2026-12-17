using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GolfTrajectory.Rendering;

/// <summary>Draws the predicted path with one persistent world-space LineRenderer.</summary>
internal sealed class TrajectoryLine
{
    private GameObject _go;
    private LineRenderer _line;
    private Material _material;
    private bool _visible;

    public bool IsVisible => _visible;

    public void Show(Vector3[] points, Color color, float width)
    {
        Ensure();

        if (ReferenceEquals(_line, null) || _line.Pointer == IntPtr.Zero || points.Length < 2)
            return;

        var buffer = new Il2CppStructArray<Vector3>(points.Length);
        for (int i = 0; i < points.Length; i++)
            buffer[i] = points[i];

        _line.positionCount = points.Length;
        _line.SetPositions(buffer);
        _line.startColor = color;
        _line.endColor = new Color(color.r, color.g, color.b, 0.35f);
        _line.startWidth = width;
        _line.endWidth = width * 0.6f;

        _go.SetActive(true);
        _visible = true;
    }

    public void SetColor(Color color)
    {
        if (!_visible || ReferenceEquals(_line, null) || _line.Pointer == IntPtr.Zero)
            return;

        _line.startColor = color;
        _line.endColor = new Color(color.r, color.g, color.b, 0.35f);
    }

    public void Hide()
    {
        if (!_visible)
            return;

        _visible = false;
        if (!ReferenceEquals(_go, null) && _go.Pointer != IntPtr.Zero)
            _go.SetActive(false);
    }

    public void Dispose()
    {
        if (!ReferenceEquals(_go, null) && _go.Pointer != IntPtr.Zero)
            UnityEngine.Object.Destroy(_go);

        if (!ReferenceEquals(_material, null) && _material.Pointer != IntPtr.Zero)
            UnityEngine.Object.Destroy(_material);

        _go = null;
        _line = null;
        _material = null;
        _visible = false;
    }

    private void Ensure()
    {
        if (!ReferenceEquals(_go, null) && _go.Pointer != IntPtr.Zero)
            return;

        _go = new GameObject("GolfTrajectoryLine");
        _go.hideFlags = HideFlags.DontSave;
        UnityEngine.Object.DontDestroyOnLoad(_go);

        _line = _go.AddComponent<LineRenderer>();
        _line.useWorldSpace = true;
        _line.alignment = LineAlignment.View;
        _line.textureMode = LineTextureMode.Stretch;
        _line.numCapVertices = 2;
        _line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        _line.receiveShadows = false;

        // A stripped build can miss one shader; try a few before giving up.
        string[] shaderNames = { "Sprites/Default", "Legacy Shaders/Particles/Alpha Blended", "Unlit/Color" };
        for (int i = 0; i < shaderNames.Length && ReferenceEquals(_material, null); i++)
        {
            var shader = Shader.Find(shaderNames[i]);
            if (ReferenceEquals(shader, null) || shader.Pointer == IntPtr.Zero)
                continue;

            _material = new Material(shader);
            _line.material = _material;
        }

        if (ReferenceEquals(_material, null))
            Plugin.Log.LogWarning("Trajectory: no line shader found. The preview line may be invisible.");

        _go.SetActive(false);
    }
}
