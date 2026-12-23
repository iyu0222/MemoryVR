using UnityEngine;
using UnityEngine.Rendering;

/// <summary>追逐時把環境光換成會緩慢脈動的紅光，陽光照不到的房間也會變紅。</summary>
public class ChaseAtmosphere : MonoBehaviour
{
    public ChaseEventManager chase;
    public Color red = new Color(0.72f, 0.085f, 0.06f);
    [Tooltip("每秒脈動幾次（像心跳，保持緩慢）")]
    public float pulsePerSecond = 1.1f;
    [Range(0f, 0.5f)] public float pulseAmount = 0.22f;
    [Tooltip("牆、地板、天花板的紅色亮度不同，才分得出形狀（不花效能）")]
    [Range(0f, 2f)] public float wallBright = 1.1f;
    [Range(0f, 2f)] public float floorBright = 0.62f;
    [Range(0f, 2f)] public float ceilingBright = 0.35f;
    [Tooltip("逃回家後，紅光花幾秒慢慢退掉（0 = 立刻）")]
    public float fadeOutSeconds = 1.6f;

    [Header("頭燈")]
    [Tooltip("追逐時頭上一盞微弱的燈。Quest 上每多一盞即時燈，附近的東西都要多畫一次，所以預設關閉")]
    public bool headLamp = false;
    public Color lampColor = new Color(1f, 0.9f, 0.78f);
    [Range(0f, 2f)] public float lampIntensity = 0.5f;
    public float lampRange = 7f;
    public float lampAngle = 75f;
    private Light lamp;

    private bool on;
    private AmbientMode savedMode;
    private Color savedLight, savedEquator, savedGround;
    private float savedReflection;
    private SphericalHarmonicsL2 savedProbe;
    private float savedIntensity = 1f;
    private bool fadeFromProbe;

    /// <summary>退色的終點（牆的方向），測試用</summary>
    public Color FadeTargetWall { get { return fadeFromProbe ? ProbeTarget()[1] : toEq; } }
    private float fadeT = -1f;
    private Color fadeSky, fadeEq, fadeGround, toSky, toEq, toGround;

    void Update()
    {
        bool want = chase != null && chase.IsRedPhase;
        if (want && fadeT >= 0f) { fadeT = -1f; } // 退色中又變回紅色：直接接著紅
        else if (want && !on)
        {
            savedMode = RenderSettings.ambientMode;
            savedLight = RenderSettings.ambientSkyColor;
            savedEquator = RenderSettings.ambientEquatorColor;
            savedGround = RenderSettings.ambientGroundColor;
            savedReflection = RenderSettings.reflectionIntensity;
            savedProbe = RenderSettings.ambientProbe;
            savedIntensity = RenderSettings.ambientIntensity;
            RenderSettings.reflectionIntensity = 0.15f; // 天空的反光會把地面沖成灰藍色
            RenderSettings.ambientMode = AmbientMode.Trilight;
            on = true;
            if (headLamp) EnsureLamp();
            if (lamp != null) lamp.enabled = true;
        }
        else if (!want && on && fadeT < 0f)
        {
            if (fadeOutSeconds <= 0f) Restore();
            else BeginFade();
        }

        if (fadeT >= 0f)
        {
            fadeT += Time.unscaledDeltaTime / fadeOutSeconds;
            float k = Mathf.SmoothStep(0f, 1f, fadeT);
            if (fadeFromProbe) { Color[] t = ProbeTarget(); toSky = ToSetting(t[0]); toEq = ToSetting(t[1]); toGround = ToSetting(t[2]); }
            RenderSettings.ambientSkyColor = Color.Lerp(fadeSky, toSky, k);
            RenderSettings.ambientEquatorColor = Color.Lerp(fadeEq, toEq, k);
            RenderSettings.ambientGroundColor = Color.Lerp(fadeGround, toGround, k);
            RenderSettings.reflectionIntensity = Mathf.Lerp(0.15f, savedReflection, k);
            if (fadeT >= 1f) { fadeT = -1f; Restore(); }
            return;
        }

        if (on)
        {
            float beat = Mathf.Pow(Mathf.Abs(Mathf.Sin(Time.time * Mathf.PI * pulsePerSecond)), 3f);
            float amount = pulseAmount * ComfortSettings.LightPulseScale;
            Color c = red * (1f - amount + 2f * amount * beat);
            RenderSettings.ambientSkyColor = c * floorBright;      // 朝上的面：地板
            RenderSettings.ambientEquatorColor = c * wallBright;   // 側面：牆
            RenderSettings.ambientGroundColor = c * ceilingBright; // 朝下的面：天花板
            if (lamp != null) lamp.intensity = lampIntensity * (0.92f + 0.08f * Mathf.PerlinNoise(Time.time * 3f, 0.7f));
        }
    }

    // 從現在的紅色慢慢退回追逐前的環境光（用追逐前的環境光在上、側、下三個方向的顏色當終點）
    private void BeginFade()
    {
        fadeSky = RenderSettings.ambientSkyColor;
        fadeEq = RenderSettings.ambientEquatorColor;
        fadeGround = RenderSettings.ambientGroundColor;
        if (savedMode == AmbientMode.Trilight || savedMode == AmbientMode.Flat)
        {
            toSky = savedLight; toEq = savedMode == AmbientMode.Flat ? savedLight : savedEquator; toGround = savedMode == AmbientMode.Flat ? savedLight : savedGround;
        }
        fadeFromProbe = savedMode != AmbientMode.Trilight && savedMode != AmbientMode.Flat;
        fadeT = 0f;
        if (lamp != null) lamp.enabled = false;
    }

    // 環境光探針裡是線性的數值；RenderSettings 的顏色在線性色彩空間下會先被當成 gamma 顏色換算
    private static Color ToSetting(Color linear)
    {
        Color c = QualitySettings.activeColorSpace == ColorSpace.Linear ? linear.gamma : linear;
        c.a = 1f;
        return c;
    }

    // 天空模式的環境光會乘上環境光強度；回家後強度可能和追逐開始時不同，所以每格依現在的強度換算
    private Color[] ProbeTarget()
    {
        Color[] c = new Color[3];
        savedProbe.Evaluate(new[] { Vector3.up, Vector3.forward, Vector3.down }, c);
        float scale = savedIntensity > 0.01f ? RenderSettings.ambientIntensity / savedIntensity : 1f;
        if (QualitySettings.activeColorSpace == ColorSpace.Linear) scale = Mathf.Pow(scale, 2.2f); // 線性色彩空間下強度是照 gamma 換算的
        for (int i = 0; i < 3; i++) { c[i] *= scale; c[i].a = 1f; }
        return c;
    }

    private void Restore()
    {
        RenderSettings.ambientSkyColor = savedLight;
        RenderSettings.ambientEquatorColor = savedEquator;
        RenderSettings.ambientGroundColor = savedGround;
        RenderSettings.ambientMode = savedMode;
        RenderSettings.reflectionIntensity = savedReflection;
        on = false;
        if (lamp != null) lamp.enabled = false;
    }

    private void EnsureLamp()
    {
        if (lamp != null) return;
        Camera cam = VRPlayerRig.Instance != null ? VRPlayerRig.Instance.headCamera : Camera.main;
        if (cam == null) return;
        GameObject go = new GameObject("ChaseHeadLamp");
        go.transform.SetParent(cam.transform, false);
        go.transform.localPosition = new Vector3(0f, 0.05f, 0.05f);
        go.transform.localRotation = Quaternion.Euler(12f, 0f, 0f);
        lamp = go.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.color = lampColor;
        lamp.range = lampRange;
        lamp.spotAngle = lampAngle;
        lamp.intensity = lampIntensity;
        lamp.shadows = LightShadows.None;
        lamp.renderMode = LightRenderMode.ForcePixel;
    }
}
