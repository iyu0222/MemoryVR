using UnityEngine;
using UnityEngine.UI;

/// <summary>VR 用搖桿移動時縮小視野，減少暈眩。可在主選單關閉，設定會保存。</summary>
public class VRComfortVignette : MonoBehaviour
{
    const string PrefKey = "VRVignette";

    public FPSController controller;
    public Renderer vignette;
    [Tooltip("移動時保留的視野大小（1 = 不縮小）")]
    [Range(0.3f, 1f)] public float movingAperture = 0.84f;
    public float fadeSpeed = 4f;
    [Tooltip("主選單上的開關按鈕，只在 VR 顯示")]
    public Button toggleButton;
    public Text toggleLabel;

    public static bool Enabled
    {
        get { return PlayerPrefs.GetInt(PrefKey, 1) == 1; }
        set { PlayerPrefs.SetInt(PrefKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    public const string OnLabel = "移動時縮小視野：開", OffLabel = "移動時縮小視野：關";
    public const string OnLabelEn = "Darken edges when moving: On", OffLabelEn = "Darken edges when moving: Off";
    /// <summary>把目前的狀態寫到按鈕上（中文、英文）</summary>
    public static void WriteLabel(Text t) { LocalizedText.Set(t, Enabled ? OnLabel : OffLabel, Enabled ? OnLabelEn : OffLabelEn); }

    public float Aperture { get; private set; }

    private MaterialPropertyBlock block;
    private float lastTurned;

    void Start()
    {
        Aperture = 1f;
        block = new MaterialPropertyBlock();
        vignette.enabled = false;
        if (toggleButton == null) return;
        toggleButton.gameObject.SetActive(VRPlayerRig.IsActive);
        toggleButton.onClick.AddListener(Toggle);
        UpdateLabel();
    }

    public void Toggle()
    {
        Enabled = !Enabled;
        UpdateLabel();
    }

    private void UpdateLabel()
    {
        WriteLabel(toggleLabel);
    }

    void LateUpdate()
    {
        if (!VRPlayerRig.IsActive) return;

        float turned = VRPlayerRig.Instance.TurnedDegrees;
        bool turning = Mathf.Abs(turned - lastTurned) > 0.01f;
        lastTurned = turned;
        bool moving = (Enabled || ComfortSettings.On) && controller.enabled && (VRPlayerRig.Instance.Move.sqrMagnitude > 0f || (ComfortSettings.On && turning));
        float target = Mathf.Min(movingAperture, ComfortSettings.ApertureCap);
        Aperture = Mathf.MoveTowards(Aperture, moving ? target : 1f, fadeSpeed * Time.deltaTime);
        vignette.enabled = Aperture < 0.999f;
        block.SetFloat("_ApertureSize", Aperture);
        vignette.SetPropertyBlock(block);
    }
}
