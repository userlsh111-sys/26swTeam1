using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

// Vertex-colour gradient for any UI Graphic. Used for placeholder backgrounds and name plates.
[AddComponentMenu("UI/Effects/Vertical Gradient")]
public class UIVerticalGradient : BaseMeshEffect
{
    [SerializeField] private Color top = Color.white;
    [SerializeField] private Color bottom = Color.black;

    private readonly List<UIVertex> verts = new List<UIVertex>();

    public void SetColors(Color topColor, Color bottomColor)
    {
        top = topColor;
        bottom = bottomColor;
        if (graphic != null) graphic.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        verts.Clear();
        vh.GetUIVertexStream(verts);
        float min = float.MaxValue, max = float.MinValue;
        for (int i = 0; i < verts.Count; i++)
        {
            min = Mathf.Min(min, verts[i].position.y);
            max = Mathf.Max(max, verts[i].position.y);
        }
        float height = Mathf.Max(0.0001f, max - min);
        for (int i = 0; i < verts.Count; i++)
        {
            UIVertex v = verts[i];
            Color c = Color.Lerp(bottom, top, (v.position.y - min) / height);
            v.color = c * (Color)v.color;
            verts[i] = v;
        }
        vh.Clear();
        vh.AddUIVertexTriangleStream(verts);
    }
}
