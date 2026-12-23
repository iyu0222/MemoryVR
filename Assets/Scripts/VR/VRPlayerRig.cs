using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.UI;
using UnityEngine.XR;
using UnityEngine.XR.Management;

/// <summary>
/// Quest 3 的頭部追蹤、手把輸入、重新置中與淡出。
/// 掛在玩家物件上；沒有接頭盔時會自動停用，鍵盤滑鼠操作維持原樣。
/// </summary>
[DefaultExecutionOrder(-100)]
public class VRPlayerRig : MonoBehaviour
{
    public static VRPlayerRig Instance { get; private set; }
    public static bool IsActive { get { return Instance != null && Instance.vrActive; } }

    /// <summary>自動測試用：沒有頭盔也強制進入 VR 模式。</summary>
    public static bool ForceVR = false;

    /// <summary>使用 XR Device Simulator 的手把（它沒有指向姿態，改讀裝置姿態）。</summary>
    public static bool SimulatedControllers = false;

    [Header("物件綁定")]
    [Tooltip("主攝影機的父物件（頭部追蹤的原點）")]
    public Transform cameraOffset;
    public Camera headCamera;
    public TrackedPoseDriver headDriver;
    [Tooltip("左右手物件，只在 VR 模式顯示")]
    public GameObject[] hands;
    [Tooltip("貼在鏡頭前的黑色面片，用來淡出")]
    public Renderer fadeRenderer;
    [Tooltip("原本的黑屏 Image，VR 模式會讀取它的透明度")]
    public Image blackoutImage;

    [Header("轉向設定（右搖桿）")]
    [Tooltip("一次轉的角度")]
    public float snapTurnAngle = 30f;
    [Tooltip("搖桿按住不放時，每隔幾秒再轉一次")]
    public float snapRepeatSeconds = 0.42f;

    [Header("過場淡出")]
    public float cutFadeDuration = 0.25f;

    public bool IsCalibrated { get { return calibrated; } }
    /// <summary>眼睛的位置（相對玩家）</summary>
    public Vector3 EyeLocal { get { return eyeLocal; } }

    private bool vrActive;
    private bool calibrated;
    private bool snapReady = true;
    private float snapRepeatAt;
    private Color fadeColor = Color.black;
    private Vector3 eyeLocal;          // 原本設計的眼睛位置（相對玩家）
    private float standingHeadY;       // 校正當下的頭部高度（世界單位，玩家縮放 0.6 已包含在內）
    private float stepOffset;
    private float fade;
    private MaterialPropertyBlock fadeBlock;

    private InputAction moveAction, turnAction, jumpAction, menuAction, headPosAction, headStateAction;
    private readonly List<XRInputSubsystem> subsystems = new List<XRInputSubsystem>();

    void Awake()
    {
        Instance = this;
        eyeLocal = headCamera.transform.localPosition;

        XRGeneralSettings xr = XRGeneralSettings.Instance;
        vrActive = ForceVR || (xr != null && xr.Manager != null && xr.Manager.activeLoader != null);

        // 頭盔或手把可能在場景載入後才連上；預設行為會一直當成沒有追蹤，所以改為忽略追蹤狀態
        headDriver.ignoreTrackingState = true;
        foreach (GameObject hand in hands) if (hand != null) hand.GetComponent<TrackedPoseDriver>().ignoreTrackingState = true;

        headDriver.enabled = vrActive;
        if (vrActive && SimulatedControllers) UseDevicePose();
        foreach (GameObject hand in hands) if (hand != null) hand.SetActive(vrActive);
        fadeRenderer.gameObject.SetActive(vrActive);
        if (!vrActive) return;

        fadeBlock = new MaterialPropertyBlock();
        if (blackoutImage != null) blackoutImage.canvasRenderer.cull = true;

        moveAction = new InputAction("VR Move", InputActionType.Value, "<XRController>{LeftHand}/{Primary2DAxis}");
        turnAction = new InputAction("VR Turn", InputActionType.Value, "<XRController>{RightHand}/{Primary2DAxis}");
        jumpAction = new InputAction("VR Jump", InputActionType.Button, "<XRController>{RightHand}/{PrimaryButton}");
        // 左手把的 ☰ 鍵（右手把的 Meta 鍵由系統保留）
        menuAction = new InputAction("VR Menu", InputActionType.Button, "<XRController>{LeftHand}/{MenuButton}");
        menuAction.AddBinding("<XRController>{LeftHand}/menu");
        headPosAction = new InputAction("VR Head", InputActionType.Value, "<XRHMD>/centerEyePosition");
        headStateAction = new InputAction("VR Head State", InputActionType.Value, "<XRHMD>/trackingState");
        moveAction.Enable(); turnAction.Enable(); jumpAction.Enable(); menuAction.Enable(); headPosAction.Enable(); headStateAction.Enable();

        SubsystemManager.GetSubsystems(subsystems);
        foreach (XRInputSubsystem s in subsystems) s.trackingOriginUpdated += OnRecentered;
    }

    void OnDestroy()
    {
        foreach (XRInputSubsystem s in subsystems) s.trackingOriginUpdated -= OnRecentered;
        if (moveAction != null)
        {
            moveAction.Dispose(); turnAction.Dispose(); jumpAction.Dispose(); menuAction.Dispose(); headPosAction.Dispose(); headStateAction.Dispose();
        }
        if (Instance == this) Instance = null;
    }

    private void UseDevicePose()
    {
        string[] sides = { "{LeftHand}", "{RightHand}" };
        for (int i = 0; i < hands.Length && i < 2; i++)
        {
            TrackedPoseDriver driver = hands[i].GetComponent<TrackedPoseDriver>();
            string device = "<XRController>" + sides[i];
            driver.positionInput = new InputActionProperty(new InputAction("Position", InputActionType.Value, device + "/devicePosition"));
            driver.rotationInput = new InputActionProperty(new InputAction("Rotation", InputActionType.Value, device + "/deviceRotation"));
        }
    }

    private bool HeadTracked
    {
        get
        {
            Vector3 p = headPosAction.ReadValue<Vector3>();
            bool tracked = p != Vector3.zero || (headStateAction.ReadValue<int>() & 1) != 0;
            // 起始姿勢剛好在原點時（例如模擬器），Input System 不會通知追蹤元件，所以自己套用一次
            if (tracked && p == Vector3.zero) headCamera.transform.localPosition = p;
            // 等追蹤位置真的套用到攝影機後才校正
            return tracked && (headCamera.transform.localPosition - p).sqrMagnitude < 0.01f;
        }
    }

    private void OnRecentered(XRInputSubsystem s) { calibrated = false; }

    // ---------- 輸入 ----------

    public Vector2 Move
    {
        get
        {
            Vector2 v = moveAction.ReadValue<Vector2>();
            return v.magnitude < 0.15f ? Vector2.zero : Vector2.ClampMagnitude(v, 1f);
        }
    }

    public bool JumpPressed { get { return jumpAction.WasPressedThisFrame(); } }

    /// <summary>左手把 ☰ 鍵這一幀被按下（暫停用）。</summary>
    public bool MenuPressed { get { return menuAction != null && menuAction.WasPressedThisFrame(); } }

    /// <summary>右搖桿目前的值（教學用）。</summary>
    public Vector2 TurnStick { get { return turnAction != null ? turnAction.ReadValue<Vector2>() : Vector2.zero; } }

    /// <summary>累計轉過的角度（教學用）。</summary>
    public float TurnedDegrees { get; private set; }

    public static void Rumble(float amplitude, float seconds)
    {
        foreach (UnityEngine.InputSystem.InputDevice d in InputSystem.devices)
        {
            XRControllerWithRumble c = d as XRControllerWithRumble;
            if (c != null) c.SendImpulse(amplitude, seconds);
        }
    }

    // ---------- 頭部與身體 ----------

    /// <summary>頭部水平朝向；低頭或仰頭到接近垂直時改用頭頂方向，避免突然翻轉。</summary>
    public float HeadYaw
    {
        get
        {
            Transform t = headCamera.transform;
            Vector3 f = t.forward;
            if (f.y < -0.95f) f = t.up;
            else if (f.y > 0.95f) f = -t.up;
            return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
        }
    }

    /// <summary>
    /// 讓身體跟著頭部朝向與現實走動。回傳這一幀身體要補上的水平位移，
    /// 由 FPSController 併入 CharacterController.Move，頭就不會穿牆。
    /// </summary>
    public Vector3 SyncBody()
    {
        if (!calibrated) return Vector3.zero;

        float turn = ReadTurn(turnAction.ReadValue<Vector2>());
        if (turn != 0f)
        {
            cameraOffset.RotateAround(headCamera.transform.position, Vector3.up, turn);
            TurnedDegrees += Mathf.Abs(turn);
        }

        Vector3 pos = cameraOffset.position;
        Quaternion rot = cameraOffset.rotation;
        transform.rotation = Quaternion.Euler(0f, HeadYaw, 0f);
        cameraOffset.SetPositionAndRotation(pos, rot);

        Vector3 delta = headCamera.transform.position - transform.TransformPoint(eyeLocal);
        delta.y = 0f;
        cameraOffset.position -= delta;
        return delta;
    }

    // 只有分段轉向：往左右推到底轉一次，按住會隔一下再轉；往前後扳不會轉。
    private float ReadTurn(Vector2 stick)
    {
        float x = stick.x, y = stick.y;
        bool sideways = Mathf.Abs(x) >= Mathf.Abs(y);

        if (!sideways || Mathf.Abs(x) < 0.4f) { snapReady = true; return 0f; }
        if (Mathf.Abs(x) < 0.7f) return 0f;
        if (snapReady || Time.unscaledTime >= snapRepeatAt)
        {
            snapRepeatAt = Time.unscaledTime + (snapReady ? snapRepeatSeconds + 0.15f : snapRepeatSeconds);
            snapReady = false;
            return Mathf.Sign(x) * snapTurnAngle;
        }
        return 0f;
    }

    /// <summary>上下樓梯時的鏡頭平滑。</summary>
    public void SetStepOffset(float offset)
    {
        cameraOffset.position += Vector3.up * (offset - stepOffset);
        stepOffset = offset;
    }

    /// <summary>把頭移到指定位置並面向指定水平角度；頭仍可自由轉動。</summary>
    public void AlignHead(Vector3 worldPos, float yaw)
    {
        Transform head = headCamera.transform;
        cameraOffset.RotateAround(head.position, Vector3.up, Mathf.DeltaAngle(HeadYaw, yaw));
        Vector3 move = worldPos - head.position;
        move.y = worldPos.y - standingHeadY - cameraOffset.position.y;
        cameraOffset.position += move;
        stepOffset = 0f;
    }

    /// <summary>視角回到玩家身上，面向玩家物件的前方。</summary>
    public void AlignToPlayer()
    {
        if (vrActive && calibrated) AlignHead(transform.TransformPoint(eyeLocal), transform.eulerAngles.y);
    }

    void LateUpdate()
    {
        if (!vrActive) return;

        // 第一次取得追蹤（或使用者按下重新置中）時校正身高與方向，站著坐著都能玩
        if (!calibrated && HeadTracked)
        {
            standingHeadY = headCamera.transform.position.y - cameraOffset.position.y;
            calibrated = true;
            AlignToPlayer();
        }

        float a = fade;
        if (blackoutImage != null && blackoutImage.isActiveAndEnabled)
        {
            blackoutImage.canvasRenderer.cull = true;
            a = Mathf.Max(a, blackoutImage.color.a);
        }
        fadeRenderer.enabled = a > 0.001f;
        fadeBlock.SetColor("_Color", new Color(fadeColor.r, fadeColor.g, fadeColor.b, a));
        fadeRenderer.SetPropertyBlock(fadeBlock);
    }

    // ---------- 過場 ----------

    public void SetFade(float alpha) { fade = alpha; }
    public float Fade { get { return fade; } }

    /// <summary>淡出時的顏色（預設黑色；結局可以改成白色）。</summary>
    public void SetFadeColor(Color c) { fadeColor = c; }

    private IEnumerator FadeTo(float target)
    {
        float start = fade;
        for (float t = 0f; t < cutFadeDuration; t += Time.deltaTime)
        {
            fade = Mathf.Lerp(start, target, t / cutFadeDuration);
            yield return null;
        }
        fade = target;
    }

    /// <summary>淡出、移到觀看位置並面向目標、淡入。</summary>
    public IEnumerator CutTo(Vector3 eyePos, Vector3 lookAt)
    {
        yield return FadeTo(1f);
        Vector3 d = lookAt - eyePos;
        AlignHead(eyePos, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        yield return null;
        yield return FadeTo(0f);
    }

    /// <summary>淡出、視角回到玩家身上、淡入。</summary>
    public IEnumerator CutToPlayer()
    {
        yield return FadeTo(1f);
        AlignToPlayer();
        yield return null;
        yield return FadeTo(0f);
    }
}
