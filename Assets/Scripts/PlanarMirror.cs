using UnityEngine;

/// <summary>
/// 鏡子：讓玩家看到主角自己的樣子。左右眼各畫一次，所以鏡子裡有正確的深度。
/// 只有走近、而且鏡子在畫面裡的時候才會畫，平常不花效能。
/// 整個物件可以直接搬動；鏡面朝向物件的 Z 軸（藍色箭頭）。
/// </summary>
[DefaultExecutionOrder(200)]
public class PlanarMirror : MonoBehaviour
{
    public Renderer glass;
    [Tooltip("鏡面大小（公尺）")]
    public Vector2 size = new Vector2(1f, 1.8f);
    [Tooltip("走到這個距離內，鏡子才開始映出畫面")]
    public float activeDistance = 6f;
    [Tooltip("鏡子裡看得到多遠")]
    public float viewDistance = 16f;
    [Tooltip("每公尺幾個像素")]
    public int pixelsPerMeter = 480;
    [Tooltip("鏡子裡不畫的東西（例如很密的草，省效能）")]
    public Renderer[] skip = new Renderer[0];
    [Tooltip("追逐時鏡子不更新")]
    public ChaseEventManager chase;

    /// <summary>鏡子現在有沒有在映出畫面（測試用）</summary>
    public bool Live { get; private set; }

    private readonly RenderTexture[] targets = new RenderTexture[2];
    private Camera eyeCamera;
    private MaterialPropertyBlock block;
    private float live;

    /// <summary>做出一面有木框的鏡子。position 是鏡子底部中央，facing 是鏡面朝向。</summary>
    public static PlanarMirror Create(Transform parent, Vector3 position, Vector3 facing, Vector2 size, Material glassMaterial, Material frameMaterial)
    {
        GameObject root = new GameObject("Mirror");
        if (parent != null) root.transform.SetParent(parent, false);
        facing.y = 0f;
        root.transform.SetPositionAndRotation(position, Quaternion.LookRotation(facing.normalized, Vector3.up));

        const float edge = 0.07f, depth = 0.06f;
        float mid = edge + size.y * 0.5f;
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad);
        g.name = "Glass";
        Collider gc = g.GetComponent<Collider>();
        if (Application.isPlaying) Destroy(gc); else DestroyImmediate(gc);
        g.transform.SetParent(root.transform, false);
        g.transform.localPosition = new Vector3(0f, mid, 0f);
        g.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        g.transform.localScale = new Vector3(size.x, size.y, 1f);
        Renderer r = g.GetComponent<Renderer>();
        r.sharedMaterial = glassMaterial;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        g.layer = PlayerBodyVR.HeadOnlyLayer; // 鏡子不會映出自己

        Bar(root.transform, "FrameTop", new Vector3(0f, edge * 1.5f + size.y, 0f), new Vector3(size.x + edge * 2f, edge, depth), frameMaterial);
        Bar(root.transform, "FrameBottom", new Vector3(0f, edge * 0.5f, 0f), new Vector3(size.x + edge * 2f, edge, depth), frameMaterial);
        Bar(root.transform, "FrameLeft", new Vector3(-size.x * 0.5f - edge * 0.5f, mid, 0f), new Vector3(edge, size.y, depth), frameMaterial);
        Bar(root.transform, "FrameRight", new Vector3(size.x * 0.5f + edge * 0.5f, mid, 0f), new Vector3(edge, size.y, depth), frameMaterial);
        Bar(root.transform, "Back", new Vector3(0f, mid, -depth * 0.35f), new Vector3(size.x, size.y, depth * 0.3f), frameMaterial);

        PlanarMirror m = root.AddComponent<PlanarMirror>();
        m.glass = r;
        m.size = size;
        return m;
    }

    private static void Bar(Transform parent, string name, Vector3 local, Vector3 scale, Material material)
    {
        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = name;
        b.transform.SetParent(parent, false);
        b.transform.localPosition = local;
        b.transform.localScale = scale;
        if (material != null) b.GetComponent<Renderer>().sharedMaterial = material;
    }

    void LateUpdate()
    {
        if (glass == null) return;
        Camera cam = VRPlayerRig.Instance != null ? VRPlayerRig.Instance.headCamera : Camera.main;
        Live = cam != null && cam.isActiveAndEnabled && CanSee(cam) && (chase == null || !chase.IsChaseRunning);
        live = Mathf.MoveTowards(live, Live ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
        if (Live)
        {
            if (cam.stereoEnabled)
            {
                RenderEye(0, cam.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.GetColumn(3), cam);
                RenderEye(1, cam.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.GetColumn(3), cam);
            }
            else RenderEye(0, cam.transform.position, cam);
        }
        if (block == null) block = new MaterialPropertyBlock();
        if (targets[0] != null)
        {
            block.SetTexture("_LeftTex", targets[0]);
            block.SetTexture("_RightTex", cam != null && cam.stereoEnabled && targets[1] != null ? targets[1] : targets[0]);
        }
        block.SetFloat("_Live", targets[0] != null ? live : 0f);
        glass.SetPropertyBlock(block);
    }

    private bool CanSee(Camera cam)
    {
        Vector3 center = glass.transform.position, eye = cam.transform.position;
        if (Vector3.Distance(center, eye) > activeDistance) return false;
        if (Vector3.Dot(eye - center, transform.forward) < 0.08f) return false;
        // 兩眼的視野比中間的攝影機寬，所以抓寬一點
        Vector3 to = center - eye;
        float half = Mathf.Atan2(size.magnitude * 0.5f, to.magnitude) * Mathf.Rad2Deg;
        return Vector3.Angle(cam.transform.forward, to) < 65f + half;
    }

    // 從鏡子後面對稱的位置，透過鏡面這個「窗口」看進房間，畫面剛好貼滿鏡面
    private void RenderEye(int index, Vector3 eye, Camera source)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(size.x * pixelsPerMeter), 64, 1024), h = Mathf.Clamp(Mathf.RoundToInt(size.y * pixelsPerMeter), 64, 1536);
        if (targets[index] == null)
        {
            targets[index] = new RenderTexture(w, h, 24);
            targets[index].antiAliasing = 2;
            targets[index].hideFlags = HideFlags.DontSave;
        }
        if (eyeCamera == null)
        {
            GameObject go = new GameObject("MirrorCamera") { hideFlags = HideFlags.HideAndDontSave };
            eyeCamera = go.AddComponent<Camera>();
            eyeCamera.enabled = false;
        }

        Vector3 n = transform.forward, up = transform.up, center = glass.transform.position;
        float d = Vector3.Dot(eye - center, n);
        if (d < 0.03f) return;
        Vector3 behind = eye - 2f * d * n;
        Vector3 right = Vector3.Cross(up, n);

        eyeCamera.CopyFrom(source);
        eyeCamera.stereoTargetEye = StereoTargetEyeMask.None;
        eyeCamera.targetTexture = targets[index];
        eyeCamera.useOcclusionCulling = false; // 事先算好的遮擋是給正常視角用的，鏡子後面的位置不適用
        eyeCamera.allowHDR = false;
        eyeCamera.cullingMask = ~PlayerBodyVR.NeverReflect;
        eyeCamera.ResetWorldToCameraMatrix();
        eyeCamera.transform.SetPositionAndRotation(behind, Quaternion.LookRotation(n, up));

        Vector3 c = center - behind;
        float cx = Vector3.Dot(c, right), cy = Vector3.Dot(c, up), near = d + 0.01f, k = near / d;
        eyeCamera.nearClipPlane = near;
        eyeCamera.farClipPlane = near + viewDistance;
        eyeCamera.projectionMatrix = Matrix4x4.Frustum((cx - size.x * 0.5f) * k, (cx + size.x * 0.5f) * k, (cy - size.y * 0.5f) * k, (cy + size.y * 0.5f) * k, near, near + viewDistance);

        ReflectionLighting.Begin();
        foreach (Renderer r in skip) if (r != null) r.forceRenderingOff = true;
        eyeCamera.Render();
        foreach (Renderer r in skip) if (r != null) r.forceRenderingOff = false;
        ReflectionLighting.End();
    }

    void OnDisable()
    {
        for (int i = 0; i < 2; i++) if (targets[i] != null) { targets[i].Release(); Destroy(targets[i]); targets[i] = null; }
        if (eyeCamera != null) Destroy(eyeCamera.gameObject);
        live = 0f;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawRay(transform.position + Vector3.up, transform.forward);
    }
}
