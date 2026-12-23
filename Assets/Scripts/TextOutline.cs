using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 文字的粗外框：沿著一圈把文字多畫幾次，邊緣圓滑又夠粗，
/// 在泳池那種白色場景裡，白字也看得清楚。粗細會跟著字的大小變。
/// </summary>
[RequireComponent(typeof(Text))]
public class TextOutline : BaseMeshEffect
{
    [Tooltip("外框顏色")]
    public Color color = new Color(0.03f, 0.05f, 0.09f, 1f);
    [Tooltip("外框粗細 = 字的大小 × 這個比例")]
    [Range(0f, 0.2f)] public float thickness = 0.085f;
    [Tooltip("外框最少幾個像素")]
    public float minWidth = 4f;
    [Tooltip("一圈畫幾次（越多越圓滑）")]
    [Range(4, 16)] public int samples = 12;

    private static readonly List<UIVertex> source = new List<UIVertex>();
    private static readonly List<UIVertex> result = new List<UIVertex>();

    /// <summary>把文字原本的細外框換成粗外框。</summary>
    public static TextOutline Apply(Text text)
    {
        if (text == null) return null;
        foreach (Shadow s in text.GetComponents<Shadow>()) s.enabled = false; // Outline 也是 Shadow
        TextOutline o = text.GetComponent<TextOutline>();
        return o != null ? o : text.gameObject.AddComponent<TextOutline>();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        source.Clear(); result.Clear();
        vh.GetUIVertexStream(source);
        Text text = (Text)graphic;
        float w = Mathf.Max(minWidth, text.fontSize * thickness);
        for (int s = 0; s < samples; s++)
        {
            float a = s * Mathf.PI * 2f / samples;
            Vector3 offset = new Vector3(Mathf.Cos(a) * w, Mathf.Sin(a) * w, 0f);
            for (int i = 0; i < source.Count; i++)
            {
                UIVertex v = source[i];
                // 淡入淡出時外框跟著文字；平方讓外框比文字晚出現、早消失，不會只剩一團黑
                float alpha = v.color.a / 255f;
                Color32 c = color; c.a = (byte)(color.a * alpha * alpha * 255f);
                v.position += offset;
                v.color = c;
                result.Add(v);
            }
        }
        result.AddRange(source);
        vh.Clear();
        vh.AddUIVertexTriangleStream(result);
    }
}
