using System.Collections;
using UnityEngine;

/// <summary>撿到蛋時，原地冒出一小團往上飄、慢慢消失的光點。</summary>
public class PickupBurst : MonoBehaviour
{
    private static Texture2D dot;
    private static Mesh quad;

    public static void Play(Vector3 at, Material glow, Color color, int count = 10)
    {
        if (glow == null) return;
        GameObject go = new GameObject("PickupBurst");
        go.transform.position = at;
        go.AddComponent<PickupBurst>().StartCoroutine(Run(go, glow, color, count));
    }

    private static IEnumerator Run(GameObject root, Material glow, Color color, int count)
    {
        EnsureAssets();
        Material mat = new Material(glow);
        mat.mainTexture = dot;
        Transform[] parts = new Transform[count];
        Vector3[] vel = new Vector3[count];
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        MeshRenderer[] rs = new MeshRenderer[count];
        for (int i = 0; i < count; i++)
        {
            GameObject p = new GameObject("p");
            p.transform.SetParent(root.transform, false);
            p.AddComponent<MeshFilter>().sharedMesh = quad;
            rs[i] = p.AddComponent<MeshRenderer>();
            rs[i].sharedMaterial = mat;
            rs[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            parts[i] = p.transform;
            Vector3 d = Random.onUnitSphere; d.y = Mathf.Abs(d.y) * 0.6f + 0.4f;
            vel[i] = d * Random.Range(0.4f, 1.1f);
        }
        Camera cam = VRPlayerRig.Instance != null ? VRPlayerRig.Instance.headCamera : Camera.main;
        const float life = 0.9f;
        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            float k = t / life;
            for (int i = 0; i < count; i++)
            {
                parts[i].localPosition += vel[i] * Time.deltaTime;
                vel[i] *= 1f - 2.2f * Time.deltaTime;
                parts[i].localScale = Vector3.one * Mathf.Lerp(0.09f, 0.03f, k);
                if (cam != null) parts[i].rotation = Quaternion.LookRotation(parts[i].position - cam.transform.position);
                Color c = color; c.a = (1f - k) * (1f - k);
                block.SetColor("_Color", c);
                rs[i].SetPropertyBlock(block);
            }
            yield return null;
        }
        Destroy(mat);
        Destroy(root);
    }

    private static void EnsureAssets()
    {
        if (dot == null)
        {
            const int w = 32;
            dot = new Texture2D(w, w, TextureFormat.RGBA32, false);
            dot.wrapMode = TextureWrapMode.Clamp;
            Color[] px = new Color[w * w];
            for (int y = 0; y < w; y++) for (int x = 0; x < w; x++)
            {
                float dx = (x + 0.5f) / w - 0.5f, dy = (y + 0.5f) / w - 0.5f;
                float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float k = Mathf.Clamp01((r - 0.8f) / 0.2f);
                px[y * w + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Exp(-r * r * 6f)) * (1f - k * k * (3f - 2f * k)));
            }
            dot.SetPixels(px);
            dot.Apply();
        }
        if (quad == null)
        {
            quad = new Mesh();
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0), new Vector3(0.5f, -0.5f, 0), new Vector3(-0.5f, 0.5f, 0), new Vector3(0.5f, 0.5f, 0) };
            quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quad.RecalculateBounds();
        }
    }
}
