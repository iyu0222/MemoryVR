using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 奶神降臨的聲光效果：金色光柱與聚光、背後的放射光暈、飄落的光點、
/// 越來越亮的金色天空、合唱與抵達時的轟鳴、手把震動。
/// 由 ChaseEventManager 在結局開始時呼叫 Play，到達時呼叫 Arrive。
/// </summary>
public class GodDescent : MonoBehaviour
{
    [Header("場景物件")]
    public Transform god;
    [Tooltip("奶神最後停下的位置")]
    public Transform landing;
    public Camera viewCamera;

    [Header("材質（Custom/GodGlow）")]
    public Material haloMaterial;
    public Material beamMaterial;
    public Material sparkMaterial;

    [Header("聲音")]
    public AudioClip choir;
    [Range(0f, 1f)] public float choirVolume = 0.55f;
    public AudioClip arriveBoom;
    [Range(0f, 1f)] public float boomVolume = 0.8f;

    [Header("天空")]
    [Tooltip("降臨過程中天空慢慢變成的顏色")]
    public Color skyTint = new Color(0.62f, 0.5f, 0.36f, 1f);
    public float skyExposure = 1.35f;
    [Tooltip("天空每秒旋轉幾度（很慢，像雲在流動）")]
    public float skySpin = 1.2f;

    [Header("光")]
    public Color lightColor = new Color(1f, 0.82f, 0.48f);
    public float spotIntensity = 5f;
    public float haloSize = 7f;

    public bool Playing { get; private set; }

    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<Material> skyMaterials = new List<Material>();
    private Material originalSky;
    private Light spot, glow;
    private Transform halo;
    private ParticleSystem sparks;
    private AudioSource choirSource;
    private float duration = 10f, started, arrivedAt = -1f;
    private Vector3 godScale;
    private Image flashImage;

    public void Play(float descentSeconds)
    {
        if (Playing) return;
        Playing = true;
        duration = Mathf.Max(1f, descentSeconds);
        started = Time.time;
        arrivedAt = -1f;
        if (god != null) godScale = god.localScale;

        Vector3 ground = landing != null ? landing.position : (god != null ? god.position : transform.position);

        // 從天上打下來的金色聚光
        GameObject s = new GameObject("GodSpot");
        s.transform.position = ground + Vector3.up * 16f;
        s.transform.rotation = Quaternion.LookRotation(Vector3.down);
        spot = s.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = lightColor;
        spot.range = 30f;
        spot.spotAngle = 34f;
        spot.intensity = 0f;
        spot.shadows = LightShadows.None;
        spawned.Add(s);

        // 跟著奶神的暖光
        if (god != null)
        {
            GameObject g = new GameObject("GodGlowLight");
            g.transform.SetParent(god, false);
            glow = g.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = lightColor;
            glow.range = 9f;
            glow.intensity = 0f;
            spawned.Add(g);
        }

        // 光柱
        if (beamMaterial != null)
        {
            GameObject beam = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            beam.name = "GodBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.GetComponent<Renderer>().sharedMaterial = beamMaterial;
            beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            beam.transform.position = ground + Vector3.up * 11.7f; // 底面藏在地板下
            beam.transform.localScale = new Vector3(4.2f, 12f, 4.2f);
            spawned.Add(beam);
        }

        // 背後的放射光暈，永遠面向玩家
        if (haloMaterial != null && god != null)
        {
            GameObject h = GameObject.CreatePrimitive(PrimitiveType.Quad);
            h.name = "GodHalo";
            Destroy(h.GetComponent<Collider>());
            h.GetComponent<Renderer>().sharedMaterial = haloMaterial;
            h.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            halo = h.transform;
            halo.localScale = Vector3.zero;
            spawned.Add(h);
        }

        // 飄落的金色光點
        if (sparkMaterial != null && god != null)
        {
            GameObject p = new GameObject("GodSparks");
            p.transform.SetParent(god, false);
            sparks = p.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = sparks.main;
            main.duration = 5f;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.6f), new Color(1f, 0.75f, 0.35f));
            main.gravityModifier = 0.03f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var emission = sparks.emission;
            emission.rateOverTime = 70f;
            var shape = sparks.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 3f;
            var col = sparks.colorOverLifetime;
            col.enabled = true;
            Gradient grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            ParticleSystemRenderer r = p.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sparkMaterial;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            sparks.Play();
            spawned.Add(p);
        }

        if (choir != null)
        {
            choirSource = gameObject.AddComponent<AudioSource>();
            choirSource.clip = choir;
            choirSource.volume = choirVolume;
            choirSource.spatialBlend = 0f;
            choirSource.Play();
        }

        PrepareSky();
        StartCoroutine(RumbleRoutine());
    }

    /// <summary>奶神落地：轟鳴、白光一閃、強烈震動。</summary>
    public void Arrive()
    {
        if (!Playing || arrivedAt >= 0f) return;
        arrivedAt = Time.time;
        if (arriveBoom != null)
        {
            AudioSource b = gameObject.AddComponent<AudioSource>();
            b.spatialBlend = 0f;
            b.PlayOneShot(arriveBoom, boomVolume);
        }
        if (VRPlayerRig.IsActive) VRPlayerRig.Rumble(1f, 0.6f);
        StartCoroutine(Flash());
    }

    public void Stop()
    {
        if (!Playing) return;
        Playing = false;
        StopAllCoroutines();
        foreach (GameObject g in spawned) if (g != null) Destroy(g);
        spawned.Clear();
        if (god != null) god.localScale = godScale;
        if (choirSource != null) Destroy(choirSource);
        if (flashImage != null) Destroy(flashImage.gameObject);
        RestoreSky();
    }

    void OnDestroy() { RestoreSky(); }

    void Update()
    {
        if (!Playing) return;
        float k = Mathf.Clamp01((Time.time - started) / duration);
        float ease = Mathf.SmoothStep(0f, 1f, k);
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.4f);

        if (spot != null) spot.intensity = spotIntensity * ease * (0.9f + 0.1f * pulse);
        if (glow != null) glow.intensity = 2.5f * ease * (0.8f + 0.2f * pulse);

        if (halo != null && god != null && viewCamera != null)
        {
            Vector3 toCam = viewCamera.transform.position - god.position;
            halo.position = god.position + Vector3.up * 1.6f - toCam.normalized * 1.2f;
            halo.rotation = Quaternion.LookRotation(-toCam.normalized, Vector3.up);
            float size = haloSize * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2f)) * (0.95f + 0.08f * pulse);
            halo.localScale = new Vector3(size, size, size);
        }

        // 奶神緩慢「呼吸」
        if (god != null) god.localScale = godScale * (1f + 0.03f * Mathf.Sin(Time.time * 1.7f));

        AnimateSky(ease);
    }

    private IEnumerator RumbleRoutine()
    {
        // 越靠近地面震得越強，像心跳一樣
        while (Playing && arrivedAt < 0f)
        {
            float k = Mathf.Clamp01((Time.time - started) / duration);
            if (VRPlayerRig.IsActive) VRPlayerRig.Rumble(0.1f + 0.5f * k, 0.12f);
            yield return new WaitForSeconds(Mathf.Lerp(1.4f, 0.5f, k));
        }
    }

    private IEnumerator Flash()
    {
        // VR 用頭盔前的淡出面片閃白光；電腦版用一張全螢幕白圖
        bool vr = VRPlayerRig.IsActive;
        if (vr) VRPlayerRig.Instance.SetFadeColor(new Color(1f, 0.97f, 0.88f));
        else EnsureFlashImage();
        for (float t = 0f; t < 0.9f; t += Time.deltaTime)
        {
            float a = t < 0.08f ? t / 0.08f * 0.85f : 0.85f * (1f - (t - 0.08f) / 0.82f);
            if (vr) VRPlayerRig.Instance.SetFade(a);
            else if (flashImage != null) flashImage.color = new Color(1f, 0.97f, 0.88f, a);
            yield return null;
        }
        if (vr) { VRPlayerRig.Instance.SetFade(0f); VRPlayerRig.Instance.SetFadeColor(Color.black); }
        else if (flashImage != null) flashImage.color = new Color(1f, 1f, 1f, 0f);
    }

    private void EnsureFlashImage()
    {
        if (flashImage != null) return;
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null) return;
        GameObject go = new GameObject("GodFlash", typeof(RectTransform));
        go.transform.SetParent(canvas.transform, false);
        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        flashImage = go.AddComponent<Image>();
        flashImage.raycastTarget = false;
        flashImage.color = new Color(1f, 1f, 1f, 0f);
    }

    // ---------- 天空 ----------

    private Color startTint;
    private float startExposure, startRotation;

    // 天空盒和外面那些「假天空」面板（Custom/CubemapMask）原本亮度與角度不同，會看到接縫；
    // 結局開始時讓它們用同一份設定，之後一起變色、一起旋轉。
    private void PrepareSky()
    {
        if (skyMaterials.Count > 0 || RenderSettings.skybox == null) return;
        originalSky = RenderSettings.skybox;
        Material sky = new Material(originalSky);
        RenderSettings.skybox = sky;
        skyMaterials.Add(sky);
        startTint = sky.HasProperty("_Tint") ? sky.GetColor("_Tint") : Color.gray;
        startExposure = sky.HasProperty("_Exposure") ? sky.GetFloat("_Exposure") : 1f;
        startRotation = sky.HasProperty("_Rotation") ? sky.GetFloat("_Rotation") : 0f;
        Texture cube = sky.HasProperty("_Tex") ? sky.GetTexture("_Tex") : null;

        foreach (Renderer r in FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Material m = r.sharedMaterial;
            if (m == null || m.shader.name != "Custom/CubemapMask" || m.GetTexture("_Tex") != cube || cube == null) continue;
            r.material = new Material(m);
            skyMaterials.Add(r.sharedMaterial);
            maskRenderers.Add(r);
        }
        AnimateSky(0f);
    }

    private readonly List<Renderer> maskRenderers = new List<Renderer>();

    private void AnimateSky(float k)
    {
        if (skyMaterials.Count == 0) return;
        Color tint = Color.Lerp(startTint, skyTint, k);
        float exposure = Mathf.Lerp(startExposure, skyExposure, k);
        float rotation = Mathf.Repeat(startRotation + (Time.time - started) * skySpin, 360f);
        foreach (Material m in skyMaterials)
        {
            if (m == null) continue;
            m.SetColor("_Tint", tint);
            m.SetFloat("_Exposure", exposure);
            m.SetFloat("_Rotation", rotation);
        }
    }

    private void RestoreSky()
    {
        if (originalSky != null) RenderSettings.skybox = originalSky;
        originalSky = null;
        skyMaterials.Clear();
        maskRenderers.Clear();
    }
}
