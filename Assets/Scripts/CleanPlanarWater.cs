using UnityEngine;

[ExecuteAlways]
public class CleanPlanarWater : MonoBehaviour
{
    public enum ResolutionMode
    {
        FixedSize,      // 固定解析度（例如 1024x1024, 2048x2048，最清晰穩定）
        ScreenScale     // 依照螢幕比例縮放（支援超過 1.0 的超採樣）
    }

    [Header("基本綁定")]
    [Tooltip("把套用 CleanPlanarWater Shader 的材質球拖進這裡")]
    public Material waterMaterial;

    [Tooltip("把玩家角色拖進這裡（用於產生踩水漣漪）")]
    public Transform player;

    [Header("反射解析度控制")]
    [Tooltip("FixedSize = 自訂固定長寬；ScreenScale = 依螢幕比例縮放")]
    public ResolutionMode resolutionMode = ResolutionMode.FixedSize;

    [Tooltip("【固定解析度模式】直接輸入貼圖解析度（建議 512 / 1024 / 2048 / 4096）")]
    [Range(128, 4096)]
    public int customResolution = 1024;

    [Tooltip("【螢幕比例模式】反射畫質倍率（1.0 = 原生螢幕解析度，2.0 = 2倍超採樣）")]
    [Range(0.25f, 2.0f)]
    public float resolutionScale = 1.0f;

    [Tooltip("開啟抗鋸齒 (MSAA)，讓倒影邊緣更平滑（1 = 關閉, 2, 4, 8）")]
    public int antiAliasing = 2;

    [Header("反射與裁切設定")]
    [Tooltip("水面高度會自動取模型的最上緣；倒影和岸邊對不齊時再用這個微調（公尺）")]
    public float surfaceFineTune = 0f;

    [Tooltip("裁切偏移（設為 -0.02 可確保水面交界處不被切掉，同時擋掉水底雜物）")]
    public float clipPlaneOffset = -0.02f;

    [Tooltip("要反射的圖層（請取消勾選 Water 層避免自我反射）")]
    public LayerMask reflectionLayers = -1;

    [Header("VR 設定")]
    [Tooltip("VR 模式的反射貼圖解析度（越低越順）")]
    [Range(128, 2048)]
    public int vrResolution = 1024;
    [Tooltip("VR 反射的抗鋸齒（1 = 關閉, 2, 4）")]
    public int vrAntiAliasing = 2;
    [Tooltip("VR 反射只畫這個距離內的東西")]
    public float vrReflectionFar = 45f;

    private Camera reflectionCamera;
    private RenderTexture reflectionRT;
    private Vector3 lastPlayerPos;
    private float currentStrength = 0f;
    private bool isRendering = false;

    void Start()
    {
        if (player != null) lastPlayerPos = player.position;
    }

    void Update()
    {
        if (waterMaterial == null || player == null || !Application.isPlaying) return;

        float moveSpeed = Vector3.Distance(player.position, lastPlayerPos) / Mathf.Max(Time.deltaTime, 0.0001f);
        lastPlayerPos = player.position;

        if (moveSpeed > 0.1f)
        {
            currentStrength = Mathf.Lerp(currentStrength, 0.8f, Time.deltaTime * 5f);
            waterMaterial.SetVector("_PlayerPos", player.position);
        }
        else
        {
            currentStrength = Mathf.Lerp(currentStrength, 0f, Time.deltaTime * 2f);
        }
        waterMaterial.SetFloat("_RippleStrength", currentStrength);
    }

    void LateUpdate()
    {
        if (!Application.isPlaying || !VRPlayerRig.IsActive || waterMaterial == null) return;
        if (GetComponent<Renderer>().isVisible) RenderVRReflection(VRPlayerRig.Instance.headCamera);
    }

    // VR：從兩眼中間拍一張倒影，每幀只多畫一次場景。
    // 左右眼在 Shader 裡各自算出「從這隻眼睛看過去，光反射到哪裡」，再到這張圖找顏色，所以倒影有深度，不會像貼紙。
    private void RenderVRReflection(Camera cam)
    {
        // 視野涵蓋兩隻眼睛，再多留一點給波紋
        float x, y;
        if (cam.stereoEnabled)
        {
            Matrix4x4 l = cam.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left), r = cam.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right);
            x = Mathf.Max(HalfWidth(l), HalfWidth(r));
            y = Mathf.Max(HalfHeight(l), HalfHeight(r));
        }
        else { x = HalfWidth(cam.projectionMatrix); y = HalfHeight(cam.projectionMatrix); }
        x *= 1.12f; y *= 1.12f;

        int width = x >= y ? vrResolution : Mathf.RoundToInt(vrResolution * x / y), height = x >= y ? Mathf.RoundToInt(vrResolution * y / x) : vrResolution;
        EnsureTargets(Mathf.Max(64, width), Mathf.Max(64, height), vrAntiAliasing == 4 || vrAntiAliasing == 2 ? vrAntiAliasing : 1);

        reflectionCamera.CopyFrom(cam);
        reflectionCamera.stereoTargetEye = StereoTargetEyeMask.None;
        float n = Mathf.Max(0.05f, cam.nearClipPlane);
        Matrix4x4 proj = Matrix4x4.Frustum(-x * n, x * n, -y * n, y * n, n, vrReflectionFar);
        Matrix4x4 view = Matrix4x4.TRS(cam.transform.position, cam.transform.rotation, new Vector3(1f, 1f, -1f)).inverse;

        ReflectionLighting.Begin();
        RenderReflection(cam, view, proj);
        ReflectionLighting.End();
    }

    private static float HalfWidth(Matrix4x4 p) { return (1f + Mathf.Abs(p.m02)) / p.m00; }
    private static float HalfHeight(Matrix4x4 p) { return (1f + Mathf.Abs(p.m12)) / p.m11; }

    // 從水面下對稱的位置拍一張
    private void RenderReflection(Camera cam, Matrix4x4 view, Matrix4x4 proj)
    {
        reflectionCamera.targetTexture = reflectionRT;
        reflectionCamera.allowHDR = false;
        reflectionCamera.allowMSAA = reflectionRT.antiAliasing > 1;
        // 事先算好的遮擋資料是給站在地上的視角用的，水面下的位置不適用，會讓東西忽然不見
        reflectionCamera.useOcclusionCulling = false;
        // 不畫：水自己、介面文字、手、淡出面片和縮小視野的黑圈；要畫：主角的身體
        reflectionCamera.cullingMask = (reflectionLayers.value & ~PlayerBodyVR.NeverReflect) | (1 << PlayerBodyVR.BodyLayer);

        Vector3 waterPos, normal;
        Matrix4x4 reflection = GetReflection(out waterPos, out normal);
        reflectionCamera.worldToCameraMatrix = view * reflection;
        reflectionCamera.projectionMatrix = proj;
        reflectionCamera.transform.position = reflection.MultiplyPoint(cam.transform.position);
        Vector3 euler = cam.transform.eulerAngles;
        reflectionCamera.transform.eulerAngles = new Vector3(-euler.x, euler.y, euler.z);

        // 只畫水面以上的東西
        reflectionCamera.projectionMatrix = reflectionCamera.CalculateObliqueMatrix(CameraSpacePlane(reflectionCamera, waterPos, normal, 1.0f));

        bool oldCulling = GL.invertCulling;
        GL.invertCulling = !oldCulling;
        reflectionCamera.Render();
        GL.invertCulling = oldCulling;

        waterMaterial.SetTexture("_ReflectionTex", reflectionRT);
        Shader.SetGlobalMatrix("_WaterReflectionVP", proj * view * reflection);
    }

    void OnWillRenderObject()
    {
        if (!enabled || waterMaterial == null || isRendering) return;
        if (Application.isPlaying && VRPlayerRig.IsActive) return;

        Camera cam = Camera.current;
        if (cam == null || cam == reflectionCamera) return;

        isRendering = true;

        // 1. 根據選擇的模式計算反射貼圖長寬
        int width, height;
        if (resolutionMode == ResolutionMode.FixedSize)
        {
            // 依照攝影機長寬比維持比例，並以 customResolution 為長邊上限
            float aspect = (float)cam.pixelWidth / Mathf.Max(cam.pixelHeight, 1);
            if (aspect >= 1f)
            {
                width = customResolution;
                height = Mathf.Max(64, Mathf.RoundToInt(customResolution / aspect));
            }
            else
            {
                height = customResolution;
                width = Mathf.Max(64, Mathf.RoundToInt(customResolution * aspect));
            }
        }
        else
        {
            width = Mathf.Max(64, Mathf.RoundToInt(cam.pixelWidth * resolutionScale));
            height = Mathf.Max(64, Mathf.RoundToInt(cam.pixelHeight * resolutionScale));
        }

        int validAA = (antiAliasing == 2 || antiAliasing == 4 || antiAliasing == 8) ? antiAliasing : 1;

        EnsureTargets(width, height, validAA);

        // 2. 從水面下對稱的位置拍一張
        reflectionCamera.CopyFrom(cam);
        RenderReflection(cam, cam.worldToCameraMatrix, cam.projectionMatrix);
        isRendering = false;
    }

    private void EnsureTargets(int width, int height, int validAA)
    {
        // 當解析度或抗鋸齒設定改變時，自動重建 RenderTexture
        if (reflectionRT == null || reflectionRT.width != width || reflectionRT.height != height || reflectionRT.antiAliasing != validAA)
        {
            if (reflectionRT != null) reflectionRT.Release();
            reflectionRT = new RenderTexture(width, height, 16);
            reflectionRT.antiAliasing = validAA;
            reflectionRT.filterMode = FilterMode.Bilinear;
            reflectionRT.wrapMode = TextureWrapMode.Clamp;
            reflectionRT.hideFlags = HideFlags.DontSave;
        }

        if (reflectionCamera == null)
        {
            GameObject go = new GameObject("CleanWater_ReflectionCam", typeof(Camera));
            reflectionCamera = go.GetComponent<Camera>();
            reflectionCamera.enabled = false;
            go.hideFlags = HideFlags.HideAndDontSave;
        }
    }

    /// <summary>水面的高度（測試用）</summary>
    public float SurfaceHeight
    {
        get
        {
            Renderer rend = GetComponent<Renderer>();
            return (rend != null ? rend.bounds.max.y : transform.position.y) + surfaceFineTune;
        }
    }
    /// <summary>目前的倒影畫面（測試用）</summary>
    public RenderTexture ReflectionTexture { get { return reflectionRT; } }

    private Matrix4x4 GetReflection(out Vector3 waterPos, out Vector3 normal)
    {
        float waterY = SurfaceHeight;
        waterPos = new Vector3(transform.position.x, waterY, transform.position.z);
        normal = Vector3.up;

        float d = -Vector3.Dot(normal, waterPos);
        Vector4 reflectionPlane = new Vector4(normal.x, normal.y, normal.z, d);

        return CalculateReflectionMatrix(reflectionPlane);
    }

    private Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
    {
        Vector3 offsetPos = pos + normal * clipPlaneOffset;
        Matrix4x4 m = cam.worldToCameraMatrix;
        Vector3 cpos = m.MultiplyPoint(offsetPos);
        Vector3 cnormal = m.MultiplyVector(normal).normalized * sideSign;
        return new Vector4(cnormal.x, cnormal.y, cnormal.z, -Vector3.Dot(cpos, cnormal));
    }

    private static Matrix4x4 CalculateReflectionMatrix(Vector4 plane)
    {
        Matrix4x4 m = Matrix4x4.identity;
        m.m00 = 1F - 2F * plane[0] * plane[0];
        m.m01 = -2F * plane[0] * plane[1];
        m.m02 = -2F * plane[0] * plane[2];
        m.m03 = -2F * plane[3] * plane[0];

        m.m10 = -2F * plane[1] * plane[0];
        m.m11 = 1F - 2F * plane[1] * plane[1];
        m.m12 = -2F * plane[1] * plane[2];
        m.m13 = -2F * plane[3] * plane[1];

        m.m20 = -2F * plane[2] * plane[0];
        m.m21 = -2F * plane[2] * plane[1];
        m.m22 = 1F - 2F * plane[2] * plane[2];
        m.m23 = -2F * plane[3] * plane[2];
        return m;
    }

    void OnDisable()
    {
        if (reflectionRT != null) { reflectionRT.Release(); reflectionRT = null; }
        if (reflectionCamera != null) { DestroyImmediate(reflectionCamera.gameObject); reflectionCamera = null; }
    }
}
