using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class FPSController : MonoBehaviour
{
    [Header("移動與跳躍設定")]
    public float moveSpeed = 6f;
    [Tooltip("VR 平常的移動速度（較慢，減少暈眩）")]
    public float vrWalkSpeed = 3f;
    [Tooltip("VR 被追逐時的移動速度")]
    public float vrChaseSpeed = 4.5f;
    [Tooltip("用來判斷是否正在被追逐")]
    public ChaseEventManager chaseManager;

    /// <summary>目前的最高移動速度</summary>
    public float CurrentSpeed
    {
        get
        {
            if (!VRPlayerRig.IsActive) return moveSpeed;
            return (chaseManager != null && chaseManager.IsChaseRunning ? vrChaseSpeed : vrWalkSpeed) * ComfortSettings.SpeedScale;
        }
    }

    public float jumpHeight = 1.5f;
    public float gravity = -20f;

    [Header("動畫與防穿模設定")]
    [Tooltip("請將子物件人物模型的 Animator 拖入此欄位（若留空會自動尋找子物件的 Animator）")]
    public Animator characterAnimator;
    [Tooltip("動畫切換的平滑過渡時間")]
    public float animDampTime = 0.1f;
    [Tooltip("攝影機近裁面距離（調小至 0.01~0.03 可防止低頭看身體時破圖穿模）")]
    public float cameraNearClip = 0.02f;

    [Header("樓梯貼地與攝影機平滑設定")]
    [Tooltip("走下樓梯時的向下貼地力道，防止下樓梯一格一格跳動")]
    public float stickToGroundForce = 8f;
    [Tooltip("上下樓梯時攝影機高度的平滑速度（數值越小越平順，建議 12 ~ 20）")]
    public float cameraSmoothSpeed = 15f;

    [Header("物理碰撞推力設定")]
    [Tooltip("推動場景中帶有 Rigidbody 物體的力道")]
    public float pushPower = 3f;

    [Header("滑鼠視角設定")]
    public float mouseSensitivity = 2f;

    [Header("十字準星設定")]
    public bool showCrosshair = true;
    public Color crosshairColor = Color.white;
    public float crosshairSize = 10f;
    public float crosshairThickness = 2f;
    public float crosshairGap = 4f;

    private CharacterController controller;
    private Transform cam;
    private Camera camComponent;
    private float verticalLookRotation = 0f;
    private float verticalVelocity = 0f;
    private float defaultCamLocalY;
    private float currentCamWorldY;
    private float currentBodyY;
    private Texture2D crosshairTexture;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        camComponent = GetComponentInChildren<Camera>();
        cam = camComponent.transform;

        // 自動設定攝影機近裁面，防止低頭看身體穿模
        camComponent.nearClipPlane = cameraNearClip;

        // 若未手動指定 Animator，自動從子物件抓取
        if (characterAnimator == null)
        {
            characterAnimator = GetComponentInChildren<Animator>();
        }

        // 記錄攝影機初始的本地高度與世界高度
        defaultCamLocalY = cam.localPosition.y;
        currentCamWorldY = cam.position.y;
        currentBodyY = transform.position.y;

        // 鎖定並隱藏滑鼠
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        // 建立十字準星純色貼圖
        crosshairTexture = new Texture2D(1, 1);
        crosshairTexture.SetPixel(0, 0, Color.white);
        crosshairTexture.Apply();
    }

    /// <summary>傳送後讓鏡頭高度直接跟上，不要慢慢滑過去。</summary>
    public void SnapCamera()
    {
        currentBodyY = transform.position.y;
        if (cam == null) return;
        currentCamWorldY = transform.position.y + defaultCamLocalY;
    }

    void Update()
    {
        if (PauseMenu.Paused) return;
        bool vr = VRPlayerRig.IsActive;
        Vector3 bodySync = Vector3.zero;

        if (vr)
        {
            // VR：身體跟著頭部朝向與現實走動，視角由頭盔控制
            bodySync = VRPlayerRig.Instance.SyncBody();
        }
        else
        {
            // 1. 滑鼠左右旋轉（旋轉玩家身體）；0.05 是換算成舊版 Input 的靈敏度
            Vector2 mouse = Mouse.current != null ? Mouse.current.delta.ReadValue() * 0.05f * mouseSensitivity : Vector2.zero;
            transform.Rotate(Vector3.up * mouse.x);

            // 2. 滑鼠上下旋轉（只旋轉攝影機）
            verticalLookRotation -= mouse.y;
            verticalLookRotation = Mathf.Clamp(verticalLookRotation, -85f, 85f);
            cam.localEulerAngles = new Vector3(verticalLookRotation, 0f, 0f);
        }

        // 3. 地面貼地與跳躍處理
        if (controller.isGrounded && verticalVelocity < 0f)
        {
            verticalVelocity = -stickToGroundForce;
        }

        if (JumpPressed(vr) && controller.isGrounded)
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
        }

        // 套用重力
        verticalVelocity += gravity * Time.deltaTime;

        // 4. 左搖桿或 WASD 水平移動 + 垂直速度整合
        Vector2 move = vr ? VRPlayerRig.Instance.Move : ReadKeyboardMove();

        Vector3 moveDir = Vector3.ClampMagnitude(transform.right * move.x + transform.forward * move.y, 1f);
        Vector3 finalMove = (moveDir * CurrentSpeed) + (Vector3.up * verticalVelocity);

        controller.Move(finalMove * Time.deltaTime + bodySync);

        // 5. 更新待機與跑步動畫參數（使用平滑過渡，配合 GetAxisRaw 切換更自然）
        if (characterAnimator != null)
        {
            float targetSpeed = moveDir.magnitude; // 靜止為 0，移動為 1
            characterAnimator.SetFloat("Speed", targetSpeed, animDampTime, Time.deltaTime);
        }
    }

    private static bool JumpPressed(bool vr)
    {
        if (vr) return VRPlayerRig.Instance.JumpPressed;
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
    }

    private static Vector2 ReadKeyboardMove()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return Vector2.zero;

        float x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
        float y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
        return new Vector2(x, y);
    }

    void LateUpdate()
    {
        if (VRPlayerRig.IsActive)
        {
            // VR：只平滑樓梯高低差，頭部位置仍由頭盔決定；傳送等大幅移動直接跟上
            float bodyY = transform.position.y;
            if (Mathf.Abs(currentBodyY - bodyY) > 0.5f) currentBodyY = bodyY;
            currentBodyY = Mathf.Lerp(currentBodyY, bodyY, Time.deltaTime * cameraSmoothSpeed);
            VRPlayerRig.Instance.SetStepOffset(currentBodyY - bodyY);
            return;
        }

        // 6. 攝影機垂直平滑跟隨（消除上下樓梯一格一格的瞬間跳動感）
        float targetCamWorldY = transform.position.y + defaultCamLocalY;
        currentCamWorldY = Mathf.Lerp(currentCamWorldY, targetCamWorldY, Time.deltaTime * cameraSmoothSpeed);

        Vector3 camLocalPos = cam.localPosition;
        camLocalPos.y = currentCamWorldY - transform.position.y;
        cam.localPosition = camLocalPos;
    }

    void OnControllerColliderHit(ControllerColliderHit hit)
    {
        Rigidbody body = hit.collider.attachedRigidbody;

        // 若撞到的物體沒有 Rigidbody 或設為 Kinematic，則不處理
        if (body == null || body.isKinematic)
            return;

        // 避免把腳底踩著的物體往下推
        if (hit.moveDirection.y < -0.3f)
            return;

        // 計算水平推動方向並施加推力
        Vector3 pushDir = new Vector3(hit.moveDirection.x, 0f, hit.moveDirection.z);
        body.velocity = pushDir * pushPower;
    }

    void OnGUI()
    {
        if (!showCrosshair || crosshairTexture == null || VRPlayerRig.IsActive) return;

        float centerX = Screen.width / 2f;
        float centerY = Screen.height / 2f;

        Color prevColor = GUI.color;
        GUI.color = crosshairColor;

        // 上下左右四條準星線段
        GUI.DrawTexture(new Rect(centerX - crosshairThickness / 2f, centerY - crosshairGap - crosshairSize, crosshairThickness, crosshairSize), crosshairTexture);
        GUI.DrawTexture(new Rect(centerX - crosshairThickness / 2f, centerY + crosshairGap, crosshairThickness, crosshairSize), crosshairTexture);
        GUI.DrawTexture(new Rect(centerX - crosshairGap - crosshairSize, centerY - crosshairThickness / 2f, crosshairSize, crosshairThickness), crosshairTexture);
        GUI.DrawTexture(new Rect(centerX + crosshairGap, centerY - crosshairThickness / 2f, crosshairSize, crosshairThickness), crosshairTexture);

        GUI.color = prevColor;
    }
}
