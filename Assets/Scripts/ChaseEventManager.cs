using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ChaseEventManager : MonoBehaviour
{
	[System.Serializable]
	public class ObjectToggleItem
	{
		[Header("1. 基本開關與順序計時")]
		[Tooltip("要控制的場景物件")]
		public GameObject targetObject;
		[Tooltip("打勾 = 開啟 (Active true)，不打勾 = 關閉 (Active false)")]
		public bool setActive = true;
		[Tooltip("輪到此項目時，延遲幾秒才執行（0 = 立刻執行）")]
		public float delaySeconds = 0f;
		[Tooltip("持續幾秒後自動切換回相反狀態（0 = 永久保持，不會自動消失/恢復）")]
		public float autoRevertAfterSeconds = 0f;
		[Tooltip("打勾 = 必須等這個項目的延遲與持續秒數全部跑完，才執行清單下一個項目")]
		public bool waitUntilFinished = true;

		[Header("2. 燈光控制 (若物件有 Light 元件)")]
		public bool changeLight = false;
		public Color lightColor = Color.white;
		public float lightIntensity = 1.0f;

		[Header("3. 舊版文字控制 (若物件有 Text Legacy 元件)")]
		public bool changeText = false;
		public Color textColor = Color.white;
		[TextArea(2, 4)]
		public string newTextContent = "";
		[Tooltip("英文（空的就用上面那句）")]
		[TextArea(2, 4)]
		public string newTextContentEn = "";

		[Header("4. 音訊控制（執行此項目的 Set Active 時播放）")]
		[Tooltip("要播放的音訊（留空 = 不播放）")]
		public AudioClip audioClip;
		[Range(0f, 1f)]
		public float audioVolume = 1.0f;
		[Tooltip("0 = 2D（全場音量一致），1 = 3D（從目標物件位置發出）")]
		[Range(0f, 1f)]
		public float spatialBlend = 0f;
		[Tooltip("循環播放（自動恢復時或抵達終點時停止）")]
		public bool loopAudio = false;
		[Tooltip("自動恢復物件狀態時，一併停止音訊")]
		public bool stopAudioOnRevert = false;
		[Tooltip("需同時勾選 Wait Until Finished：等音訊播完才執行下一項（循環音訊無效）")]
		public bool waitForAudio = false;

		[Header("5. 實體牆（目標物件需有 Collider）")]
		[Tooltip("打勾 = 移除 Is Trigger，讓物件變成實體")]
		public bool makeSolid = false;
		[Tooltip("打勾 = 等玩家穿過去之後才變實體；不打勾 = 立刻變實體")]
		public bool solidAfterPlayerPasses = true;
	}

	[System.Serializable]
	public class CameraLookStep
	{
		[Tooltip("鏡頭要看向的目標點（例如鬼出現的位置或特定空物件）")]
		public Transform lookAtTarget;
		[Tooltip("轉頭看向這個目標點需要花費幾秒")]
		public float duration = 1.5f;
		[Tooltip("盯著這個目標點停留幾秒再轉向下一個")]
		public float holdDuration = 0.5f;
	}

	[System.Serializable]
	public class StageSetting
	{
		[Tooltip("Environment Lighting > Intensity Multiplier 數值")]
		public float intensityMultiplier = 1.0f;
		[Tooltip("這個階段要依序控制的物件清單")]
		public List<ObjectToggleItem> objectToggles = new List<ObjectToggleItem>();
	}

	[Header("核心角色與系統引用")]
	public Transform player;
	public Camera mainCamera;
	public NextbotHybridChase nextbotGhost;
	[Tooltip("過場動畫或黑屏轉場期間，要暫時關閉的玩家控制腳本")]
	public List<MonoBehaviour> playerControlScripts = new List<MonoBehaviour>();

	[Header("記錄點 Cube 設定")]
	[Tooltip("拖入場景中當作記錄點的 Cube（建議關閉 Cube 的 Mesh Renderer 或設為 Trigger）")]
	public Transform checkpointCube;
	[Tooltip("鏡頭動畫時，相機相對於記錄點的高度偏移（模擬玩家眼睛高度，預設 1.6）")]
	public float cameraEyeHeightOffset = 1.6f;

	[Header("被抓到時的黑屏轉場設定")]
	[Tooltip("黑屏前先播放的貼臉驚嚇（留空 = 直接黑屏）")]
	public Jumpscare jumpscare;
	[Tooltip("拖入一個全螢幕的 UI Image（顏色設為黑色）")]
	public Image blackoutImage;
	[Tooltip("畫面變黑的速度（秒）")]
	public float fadeOutDuration = 0.5f;
	[Tooltip("全黑狀態停留幾秒（傳送玩家與重置鬼的緩衝時間）")]
	public float blackHoldDuration = 0.5f;
	[Tooltip("畫面重新亮起的速度（秒）")]
	public float fadeInDuration = 0.8f;

	[Header("【階段一】起點觸發瞬間（依序執行清單）")]
	public StageSetting onStartTriggerSetting;

	[Header("【階段二】主鏡頭從記錄點看向指定點清單")]
	public List<CameraLookStep> cameraLookSequence = new List<CameraLookStep>();

	[Header("【階段三】鏡頭動畫結束後（依序執行清單並開始追逐）")]
	public StageSetting afterCameraMoveSetting;
	[Tooltip("階段三清單全部執行完畢後，是否自動啟動鬼開始追人")]
	public bool startGhostChaseHere = true;
	[Tooltip("階段三清單執行完畢後，再延遲幾秒鬼才開始追人（0 = 立刻追）")]
	[Min(0f)]
	public float ghostChaseDelaySeconds = 0f;

	[Header("【逃跑提示】鬼開始追之前")]
	[Tooltip("先讓玩家看到鬼、知道要逃，再給幾秒轉身逃跑")]
	public bool fleeWarning = true;
	[Tooltip("鏡頭轉向鬼、停住讓玩家看清楚的秒數")]
	public float fleeLookSeconds = 2.2f;
	[Tooltip("視角回到玩家後，鬼再等幾秒才開始追")]
	public float fleeGraceSeconds = 1.8f;
	[Tooltip("被抓回記錄點後，鬼再等幾秒才開始追")]
	public float respawnGraceSeconds = 1.2f;
	[Tooltip("鬼被東西擋住時，移到擋住的東西前面多少公尺")]
	public float fleeRevealGap = 0.9f;
	[Tooltip("鬼現身時離玩家至少幾公尺")]
	public float fleeMinRevealDistance = 4f;
	[Tooltip("鬼現身時的音效")]
	public AudioClip fleeSting;
	[Tooltip("更多鬼現身音效，隨機挑一個（空的就用上面那個）")]
	public AudioClip[] fleeStings;
	private int lastFleeSting = -1;
	[Range(0f, 1f)] public float fleeStingVolume = 0.9f;
	/// <summary>鬼現身、提示玩家逃跑的那一刻</summary>
	public event System.Action FleeWarningStarted;

	[Header("【追逐中途記錄點】被抓到時不用每次都從頭逃")]
	public bool chaseCheckpoints = true;
	[Tooltip("離終點的直線距離縮短到一開始的幾成時，各記錄一次")]
	public float[] checkpointFractions = { 0.66f, 0.33f };
	[Tooltip("從中途記錄點重來時，鬼放在玩家剛走過的路上往回幾公尺")]
	public float ghostRespawnBehind = 11f;
	[Tooltip("鬼離玩家太近時不記錄（不然重來馬上又被抓）")]
	public float checkpointMinGhostDistance = 6f;
	[Tooltip("這個範圍裡不記錄（泳池會冒出更多鬼）")]
	public ChaseExtraGhosts avoidZoneOf;

	[Header("【轉場】")]
	[Tooltip("清單裡整片純色的全螢幕圖片（黑或白），改成整個視野淡出淡入；VR 裡才不會變成一塊浮在眼前的方形介面")]
	public bool fullScreenCardsAsFade = true;
	[Tooltip("觸發追逐時，畫面先變黑花幾秒")]
	public float startFadeSeconds = 0.35f;
	[Tooltip("逃到終點後，先進到純白房間，再回到玩具房（留空 = 直接回去）")]
	public WhiteRoom whiteRoom;

	[Header("【階段四】抵達終點觸發後（依序執行清單）")]
	public StageSetting onEndTriggerSetting;
	[Tooltip("抵達終點後，是否讓鬼停止追逐並消失")]
	public bool stopAndHideGhostAtEnd = true;

	[Header("【階段五】結局（穿過結局觸發器後）")]
	[Tooltip("結局開始時同步執行的清單（物件開關、燈光、音訊）")]
	public StageSetting onEndingSetting;
	[Tooltip("結局中要移動的物件")]
	public Transform endingObject;
	[Tooltip("目標位置（放一個空物件，不要做成移動物件的子物件）")]
	public Transform endingTarget;
	[Tooltip("從目前位置線性移動到目標位置花費幾秒")]
	public float endingMoveDuration = 5f;
	[Tooltip("鏡頭站立位置（留空 = 結局觸發器的水平位置 + 目前眼睛高度）")]
	public Transform endingViewPoint;
	[Tooltip("鏡頭看向物件時的偏移（例如往上看一點）")]
	public Vector3 endingLookOffset = Vector3.zero;
	[Tooltip("鏡頭一開始轉向物件花費幾秒")]
	public float endingLookDuration = 1.5f;
	[Tooltip("物件到達終點後，鏡頭停留幾秒")]
	public float endingHoldDuration = 2f;
	[Tooltip("停留結束後是否淡出黑屏（使用上面的 Blackout Image）")]
	public bool fadeToBlackAfterEnding = true;
	[Tooltip("結局演完後直接顯示結束畫面")]
	public GameFlowManager gameOverAfterEnding;
	[Tooltip("過場時要隱藏的玩家身體，避免擋住鏡頭")]
	public Renderer playerBody;
	[Tooltip("VR 裡把身體藏起來：身體的手不會跟著手把動，低頭會看到兩雙手")]
	public bool hideBodyInVR = true;
	[Tooltip("奶神降臨的聲光效果（留空 = 沒有）")]
	public GodDescent godEffects;
	[Tooltip("結局最後畫面被白光吞沒，再浮現結束畫面")]
	public bool whiteOutEnding = true;
	[Tooltip("結局最後畫面淡成白色的秒數")]
	public float endingWhiteFadeSeconds = 2.2f;
	[Tooltip("全白停留幾秒，再顯示結束畫面")]
	public float endingWhiteHoldSeconds = 0.8f;

	[Header("Debug Mode（僅 Editor / Development Build 有效）")]
	[Tooltip("打勾後可按 F1~F5 或畫面按鈕跳到各階段，F6 重新開始")]
	public bool debugMode = false;
	[Tooltip("按下 Play 直接從第幾階段開始（0 = 正常遊玩）")]
	[Range(0, 5)]
	public int debugStartStage = 0;
	private bool DebugEnabled { get { return debugMode && Debug.isDebugBuild; } }
	private readonly List<System.Action> restoreActions = new List<System.Action>();
	private readonly List<AudioSource> activeSources = new List<AudioSource>();

	/// <summary>起點事件已觸發（包含過場、追逐、終點和結局）</summary>
	public bool ChaseStarted { get { return isStartTriggered; } }
	/// <summary>正在被追逐（鬼出現到抵達終點之間）</summary>
	public bool IsChaseRunning { get { return isStartTriggered && !isEndTriggered && !isEndingTriggered; } }

	/// <summary>燈光轉紅到抵達終點之間</summary>
	public bool IsRedPhase { get { return redPhase && !isEndTriggered && !isEndingTriggered; } }
	private bool redPhase = false;

	/// <summary>已經逃到終點（追逐結束）</summary>
	public bool EndReached { get { return isEndTriggered; } }
	/// <summary>結局已經開始</summary>
	public bool EndingStarted { get { return isEndingTriggered; } }
	/// <summary>結局觸發區的中心（逃回家之後要走去的地方）</summary>
	public Vector3 EndingPosition { get { return FindEndingPosition(); } }

	/// <summary>被任何一隻鬼抓到時通知（額外的鬼要一起重置）</summary>
	public event System.Action PlayerCaught;
	/// <summary>抵達終點、追逐結束時通知</summary>
	public event System.Action ChaseEnded;
	/// <summary>真的回到玩具房（白色房間結束之後）</summary>
	public event System.Action ReturnedHome;
	/// <summary>已經回到玩具房</summary>
	public bool BackHome { get; private set; }
	/// <summary>追逐中途記錄點存好的那一刻</summary>
	public event System.Action CheckpointSaved;

	private bool isEndingTriggered = false;
	private Vector3 savedPlayerPos;
	private Quaternion savedPlayerRot;
	private bool hasSavedCheckpoint = false;
	private bool isStartTriggered = false;
	private bool isEndTriggered = false;
	private bool isRespawning = false;
	private bool isChaseDelayed = false;
	private bool hasChaseEnd;
	private Vector3 chaseEndPos;
	private float chaseStartDist;
	private int nextCheckpoint;
	private bool midCheckpoint;
	private Vector3 ghostRespawnPos;
	private readonly List<Vector3> ghostTrail = new List<Vector3>();
	private readonly List<Vector3> chasePath = new List<Vector3>();
	/// <summary>追逐開始後，玩家走過的路</summary>
	public List<Vector3> ChasePath { get { return chasePath; } }
	private Vector3 ghostStartPos;
	private float screenFade;
	private bool skipFullScreenCards;
	/// <summary>終點觸發區的位置（追逐要逃到的地方）</summary>
	public bool HasChaseEnd { get { return hasChaseEnd; } }
	public Vector3 ChaseEndPosition { get { return chaseEndPos; } }
	/// <summary>目前已經記到第幾個中途記錄點（0 = 還在起點）</summary>
	public int CheckpointsReached { get { return nextCheckpoint; } }
	private readonly List<AudioSource> loopingSources = new List<AudioSource>();

	void Start()
	{
		if (blackoutImage != null)
		{
			Color c = blackoutImage.color;
			c.a = 0f;
			blackoutImage.color = c;
			blackoutImage.raycastTarget = false;
			blackoutImage.gameObject.SetActive(false);
		}

		CaptureInitialState();
		foreach (EventTriggerZone z in FindObjectsByType<EventTriggerZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (z.eventManager == this && z.triggerType == EventTriggerZone.TriggerType.EndPoint)
			{
				chaseEndPos = z.transform.position;
				hasChaseEnd = true;
			}
		}
		if (DebugEnabled && debugStartStage > 0) DebugJump(debugStartStage);
	}

	public void TriggerStartEvent()
	{
		if (isStartTriggered) return;
		isStartTriggered = true;
		ResetChaseCheckpoints();

		StartCoroutine(StartEventRoutine(1));
	}

	private IEnumerator StartEventRoutine(int fromStage)
	{
		// 0. 整個視野先變黑，才移動玩家，看不到瞬間換位置
		if (fromStage <= 1 && fullScreenCardsAsFade)
		{
			SetPlayerControls(false);
			yield return StartCoroutine(FadeScreen(Color.black, 1f, startFadeSeconds));
		}

		// 1. 記錄點定位並將玩家移至記錄點 Cube
		SavePlayerCheckpoint();
		TeleportPlayerToCheckpoint();

		// 2. 依序執行階段一設定（等清單全部按順序跑完才會往下走）
		if (fromStage <= 1)
		{
			yield return StartCoroutine(ApplyStageSettingRoutine(onStartTriggerSetting));
		}
		bool looks = fromStage <= 2 && cameraLookSequence.Count > 0 && (VRPlayerRig.IsActive || mainCamera != null);
		if (screenFade > 0f)
		{
			// VR 的鏡頭段落自己會從全黑淡入；電腦版在鏡頭開始轉動時淡入
			if (looks && VRPlayerRig.IsActive) screenFade = 0f;
			else StartCoroutine(FadeScreen(Color.black, 0f, 0.7f));
		}
		if (!looks) SetPlayerControls(true);

		// 3. 執行階段二：鏡頭從記錄點位置看向指定點
		if (fromStage <= 2 && cameraLookSequence.Count > 0 && VRPlayerRig.IsActive)
		{
			yield return StartCoroutine(PlayLookSequenceVR());
		}
		else if (fromStage <= 2 && cameraLookSequence.Count > 0 && mainCamera != null)
		{
			SetPlayerControls(false);
			SetBodyVisible(false);

			Transform originalParent = mainCamera.transform.parent;
			Vector3 originalLocalPos = mainCamera.transform.localPosition;
			Quaternion originalLocalRot = mainCamera.transform.localRotation;

			mainCamera.transform.SetParent(null);

			Vector3 anchorCamPos = savedPlayerPos + Vector3.up * cameraEyeHeightOffset;
			mainCamera.transform.position = anchorCamPos;

			foreach (var step in cameraLookSequence)
			{
				if (step.lookAtTarget == null) continue;

				Quaternion startRot = mainCamera.transform.rotation;
				Vector3 lookDir = step.lookAtTarget.position - anchorCamPos;
				Quaternion targetRot = lookDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(lookDir) : startRot;

				float elapsed = 0f;
				while (elapsed < step.duration)
				{
					elapsed += Time.deltaTime;
					float t = Mathf.Clamp01(elapsed / step.duration);
					float smoothT = Mathf.SmoothStep(0f, 1f, t);

					mainCamera.transform.position = anchorCamPos;
					mainCamera.transform.rotation = Quaternion.Slerp(startRot, targetRot, smoothT);
					yield return null;
				}

				mainCamera.transform.rotation = targetRot;

				if (step.holdDuration > 0f)
				{
					yield return new WaitForSeconds(step.holdDuration);
				}
			}

			mainCamera.transform.SetParent(originalParent);
			mainCamera.transform.localPosition = originalLocalPos;
			mainCamera.transform.localRotation = originalLocalRot;
			SetBodyVisible(true);
			SetPlayerControls(true);
		}

		// 4. 依序執行階段三設定（等清單全部按順序跑完才會啟動鬼）
		redPhase = true;
		yield return StartCoroutine(ApplyStageSettingRoutine(afterCameraMoveSetting));

		// 5. 鬼現身（先不動）→ 讓玩家看到鬼、知道要逃 → 給幾秒轉身 → 開始追
		if (startGhostChaseHere && nextbotGhost != null)
		{
			isChaseDelayed = true;
			nextbotGhost.gameObject.SetActive(true);
			PlaceGhostInView(savedPlayerPos + Vector3.up * cameraEyeHeightOffset);
			ghostStartPos = nextbotGhost.transform.position;
			if (fleeWarning && fromStage <= 3) yield return StartCoroutine(FleeWarningRoutine());
			// 玩家可以開始跑了：從這一刻起記下走過的路，鬼開始追時沿著同一條路
			nextbotGhost.BeginTrail(player.position);

			float wait = fleeWarning ? Mathf.Max(ghostChaseDelaySeconds, fleeGraceSeconds) : ghostChaseDelaySeconds;
			if (wait > 0f) yield return new WaitForSeconds(wait);
			isChaseDelayed = false;
			// 延遲期間如果已經抵達終點或結局，就不再啟動鬼
			if (isEndTriggered || isEndingTriggered) yield break;

			nextbotGhost.StartChasing();
		}
	}

	// 鬼現身：視角轉向鬼停一下（VR 用淡出淡入，電腦版快速回頭），再回到玩家面向出口
	private IEnumerator FleeWarningRoutine()
	{
		Vector3 eye = savedPlayerPos + Vector3.up * cameraEyeHeightOffset;
		Vector3 look = nextbotGhost.transform.position + Vector3.up * 0.4f;
		if (FleeWarningStarted != null) FleeWarningStarted();
		AudioClip stingClip = SfxPool.Pick(fleeStings, fleeSting, ref lastFleeSting);
		if (stingClip != null)
		{
			GameObject go = new GameObject("FleeSting");
			AudioSource src = go.AddComponent<AudioSource>();
			src.clip = stingClip;
			src.volume = fleeStingVolume;
			src.spatialBlend = 0f;
			src.Play();
			Destroy(go, stingClip.length + 0.2f);
		}
		VRPlayerRig.Rumble(0.7f, 0.35f);

		// 鬼身上打一盞燈，紅色的房間裡才看得清楚它
		GameObject lightGo = new GameObject("FleeRevealLight");
		Light reveal = lightGo.AddComponent<Light>();
		reveal.type = LightType.Point;
		reveal.color = new Color(1f, 0.85f, 0.6f);
		reveal.range = 3.8f;
		reveal.intensity = 1.7f;
		reveal.shadows = LightShadows.None;
		Vector3 toEye = eye - nextbotGhost.transform.position; toEye.y = 0f;
		lightGo.transform.position = nextbotGhost.transform.position + toEye.normalized * 1.2f + Vector3.up * 0.6f;
		StartCoroutine(FadeRevealLight(reveal, fleeLookSeconds + 1.2f, 1.5f));

		SetPlayerControls(false);
		if (VRPlayerRig.IsActive)
		{
			VRPlayerRig rig = VRPlayerRig.Instance;
			SetBodyVisible(false);
			yield return StartCoroutine(rig.CutTo(eye, look));
			yield return new WaitForSeconds(fleeLookSeconds);
			yield return StartCoroutine(rig.CutToPlayer());
			SetBodyVisible(true);
		}
		else if (mainCamera != null)
		{
			SetBodyVisible(false);
			Transform originalParent = mainCamera.transform.parent;
			Vector3 originalLocalPos = mainCamera.transform.localPosition;
			Quaternion originalLocalRot = mainCamera.transform.localRotation;
			mainCamera.transform.SetParent(null);
			mainCamera.transform.position = eye;
			Quaternion from = mainCamera.transform.rotation;
			Vector3 d = look - eye;
			Quaternion to = d.sqrMagnitude > 0.001f ? Quaternion.LookRotation(d) : from;
			for (float t = 0f; t < 0.45f; t += Time.deltaTime)
			{
				mainCamera.transform.rotation = Quaternion.Slerp(from, to, Mathf.SmoothStep(0f, 1f, t / 0.45f));
				yield return null;
			}
			mainCamera.transform.rotation = to;
			yield return new WaitForSeconds(fleeLookSeconds);
			for (float t = 0f; t < 0.45f; t += Time.deltaTime)
			{
				mainCamera.transform.rotation = Quaternion.Slerp(to, from, Mathf.SmoothStep(0f, 1f, t / 0.45f));
				yield return null;
			}
			mainCamera.transform.SetParent(originalParent);
			mainCamera.transform.localPosition = originalLocalPos;
			mainCamera.transform.localRotation = originalLocalRot;
			SetBodyVisible(true);
		}
		SetPlayerControls(true);
	}

	private IEnumerator FadeRevealLight(Light l, float hold, float fade)
	{
		float start = l.intensity;
		for (float t = 0f; t < hold && l != null; t += Time.deltaTime)
		{
			// 微微閃爍
			l.intensity = start * (0.85f + 0.15f * Mathf.PerlinNoise(t * 9f, 0.3f));
			yield return null;
		}
		for (float t = 0f; t < fade && l != null; t += Time.deltaTime)
		{
			l.intensity = start * (1f - t / fade);
			yield return null;
		}
		if (l != null) Destroy(l.gameObject);
	}

	private void ResetChaseCheckpoints()
	{
		midCheckpoint = false;
		nextCheckpoint = 0;
		chaseStartDist = 0f;
		chasePath.Clear();
	}

	// 追逐中：記錄玩家走過的路，跑到一定進度就把記錄點往前移
	void Update()
	{
		if (playerBody != null && hideBodyInVR && !PlayerBodyVR.Active && playerBody.enabled && VRPlayerRig.IsActive) playerBody.enabled = false;
		if (player == null || nextbotGhost == null || !IsChaseRunning) return;

		Vector3 pos = player.position;
		if ((nextbotGhost.IsChasing || nextbotGhost.RecordingTrail) && (chasePath.Count == 0 || (pos - chasePath[chasePath.Count - 1]).sqrMagnitude > 0.25f)) chasePath.Add(pos);
		if (!chaseCheckpoints || !hasChaseEnd || isRespawning || isChaseDelayed || !nextbotGhost.IsChasing) return;
		if (chaseStartDist <= 0f) chaseStartDist = FlatDistance(savedPlayerPos, chaseEndPos);
		if (checkpointFractions == null || nextCheckpoint >= checkpointFractions.Length) return;
		if (FlatDistance(pos, chaseEndPos) > chaseStartDist * checkpointFractions[nextCheckpoint]) return;

		// 條件不好就等下一幀再試：要站在地上、不在泳池裡、鬼不能太近
		CharacterController cc = player.GetComponent<CharacterController>();
		if (cc != null && !cc.isGrounded) return;
		if (avoidZoneOf != null && new Bounds(avoidZoneOf.zoneCenter, avoidZoneOf.zoneSize).Contains(pos)) return;
		if (Vector3.Distance(nextbotGhost.transform.position, pos) < checkpointMinGhostDistance) return;
		if (chasePath.Count < 4) return;

		// 面向前進的方向，鬼放在走過的路上往回一段
		Vector3 back = PathPointBehind(3f);
		Vector3 dir = pos - back; dir.y = 0f;
		savedPlayerPos = pos;
		savedPlayerRot = dir.sqrMagnitude > 0.01f ? Quaternion.LookRotation(dir) : player.rotation;
		ghostRespawnPos = PathPointBehind(ghostRespawnBehind);
		CollectTrailBehind(ghostRespawnBehind);
		midCheckpoint = true;
		hasSavedCheckpoint = true;
		nextCheckpoint++;
		if (CheckpointSaved != null) CheckpointSaved();
	}

	// 從往回 meters 公尺的地方，沿著走過的路排到現在的位置（順向）
	private void CollectTrailBehind(float meters)
	{
		ghostTrail.Clear();
		float left = meters;
		ghostTrail.Add(chasePath[chasePath.Count - 1]);
		for (int i = chasePath.Count - 1; i > 0 && left > 0f; i--)
		{
			left -= Vector3.Distance(chasePath[i], chasePath[i - 1]);
			ghostTrail.Add(chasePath[i - 1]);
		}
		ghostTrail.Reverse();
	}

	private Vector3 PathPointBehind(float meters)
	{
		float left = meters;
		for (int i = chasePath.Count - 1; i > 0; i--)
		{
			float seg = Vector3.Distance(chasePath[i], chasePath[i - 1]);
			if (seg >= left) return Vector3.Lerp(chasePath[i], chasePath[i - 1], left / seg);
			left -= seg;
		}
		return chasePath.Count > 0 ? chasePath[0] : player.position;
	}

	private static float FlatDistance(Vector3 a, Vector3 b)
	{
		a.y = 0f; b.y = 0f;
		return Vector3.Distance(a, b);
	}

	// 鬼的出生點如果被東西擋住（例如房子後面），就把它移到擋住的東西前面，讓玩家看得到，
	// 而且從那裡到玩家之間整條路都是空的，鬼開始追時不會穿過任何東西
	private void PlaceGhostInView(Vector3 eye)
	{
		Transform g = nextbotGhost.transform;
		Vector3 flat = g.position - savedPlayerPos;
		float low = savedPlayerPos.y + 0.6f, high = Mathf.Max(low + 0.3f, Mathf.Max(eye.y, g.position.y + 0.4f));
		flat.y = 0f;
		float len = flat.magnitude;
		if (len < 0.1f) return;
		// 先試原本的方向，不夠遠就往兩旁找
		float[] angles = { 0f, 12f, -12f, 24f, -24f, 40f, -40f, 60f, -60f };
		float best = 0f; Vector3 bestDir = flat / len;
		foreach (float a in angles)
		{
			Vector3 dir = Quaternion.Euler(0f, a, 0f) * (flat / len);
			float free = len + fleeRevealGap;
			foreach (RaycastHit h in Physics.CapsuleCastAll(new Vector3(savedPlayerPos.x, low, savedPlayerPos.z), new Vector3(savedPlayerPos.x, high, savedPlayerPos.z), nextbotGhost.bodyRadius, dir, free, nextbotGhost.obstacleMask, QueryTriggerInteraction.Ignore))
			{
				if (h.transform == g || h.transform.IsChildOf(g) || h.transform == player || h.transform.IsChildOf(player) || h.distance <= 0f) continue;
				free = Mathf.Min(free, h.distance);
			}
			float dist = Mathf.Min(len, free - fleeRevealGap + nextbotGhost.bodyRadius);
			if (dist > best + 0.05f) { best = dist; bestDir = dir; }
			if (best >= Mathf.Min(len, fleeMinRevealDistance)) break;
		}
		Vector3 p = savedPlayerPos + bestDir * Mathf.Max(best, 1.5f);
		p.y = g.position.y;
		g.position = p;
		Vector3 face = eye - g.position; face.y = 0f;
		if (face.sqrMagnitude > 0.01f) g.rotation = Quaternion.LookRotation(face);
	}

	// VR 版階段二：不強制轉動鏡頭，改成淡出後直接面向目標，頭仍可自由轉動
	private IEnumerator PlayLookSequenceVR()
	{
		VRPlayerRig rig = VRPlayerRig.Instance;
		Vector3 eyePos = savedPlayerPos + Vector3.up * cameraEyeHeightOffset;

		SetPlayerControls(false);
		SetBodyVisible(false);
		foreach (var step in cameraLookSequence)
		{
			float seconds = step.duration + step.holdDuration;
			if (step.lookAtTarget == null || seconds <= 0f) continue;

			yield return StartCoroutine(rig.CutTo(eyePos, step.lookAtTarget.position));
			yield return new WaitForSeconds(seconds);
		}
		yield return StartCoroutine(rig.CutToPlayer());
		SetBodyVisible(true);
		SetPlayerControls(true);
	}

	public void SavePlayerCheckpoint()
	{
		if (checkpointCube != null)
		{
			savedPlayerPos = checkpointCube.position;
			savedPlayerRot = checkpointCube.rotation;
			hasSavedCheckpoint = true;
		}
		else if (player != null)
		{
			savedPlayerPos = player.position;
			savedPlayerRot = player.rotation;
			hasSavedCheckpoint = true;
		}
	}

	public void OnPlayerCaught()
	{
		if (!hasSavedCheckpoint || player == null || isRespawning) return;

		StartCoroutine(CaughtFadeRoutine());
	}

	private IEnumerator CaughtFadeRoutine()
	{
		isRespawning = true;

		SetPlayerControls(false);
		if (nextbotGhost != null) nextbotGhost.StopChasing();
		if (PlayerCaught != null) PlayerCaught();

		if (jumpscare != null) yield return StartCoroutine(jumpscare.Play());

		if (blackoutImage != null)
		{
			blackoutImage.gameObject.SetActive(true);
			// 已經有貼臉畫面時，黑屏收得更快
			yield return StartCoroutine(FadeBlackout(0f, 1f, jumpscare != null ? 0.12f : fadeOutDuration));
		}
		if (jumpscare != null) jumpscare.Hide();

		TeleportPlayerToCheckpoint();
		if (nextbotGhost != null)
		{
			nextbotGhost.ResetGhost(false);
			// 路徑從記錄點之後重新記
			chasePath.Clear();
			if (midCheckpoint)
			{
				nextbotGhost.transform.position = ghostRespawnPos;
				chasePath.AddRange(ghostTrail);
			}
			else nextbotGhost.transform.position = ghostStartPos; // 現身的位置，和玩家之間沒有東西擋住
			nextbotGhost.EaseAfterCatch();
		}

		if (blackHoldDuration > 0f)
		{
			yield return new WaitForSeconds(blackHoldDuration);
		}

		if (blackoutImage != null)
		{
			yield return StartCoroutine(FadeBlackout(1f, 0f, fadeInDuration));
			blackoutImage.gameObject.SetActive(false);
		}

		SetPlayerControls(true);
		if (nextbotGhost != null)
		{
			if (midCheckpoint) nextbotGhost.BeginTrail(ghostTrail);
			else nextbotGhost.BeginTrail(player.position);
		}
		if (respawnGraceSeconds > 0f) yield return new WaitForSeconds(respawnGraceSeconds);
		if (nextbotGhost != null && !isEndTriggered && !isEndingTriggered && !isChaseDelayed) nextbotGhost.StartChasing();

		isRespawning = false;
	}

	private IEnumerator FadeBlackout(float startAlpha, float endAlpha, float duration)
	{
		if (duration <= 0f)
		{
			Color c = blackoutImage.color;
			c.a = endAlpha;
			blackoutImage.color = c;
			yield break;
		}

		float elapsed = 0f;
		Color color = blackoutImage.color;

		while (elapsed < duration)
		{
			elapsed += Time.deltaTime;
			color.a = Mathf.Lerp(startAlpha, endAlpha, Mathf.Clamp01(elapsed / duration));
			blackoutImage.color = color;
			yield return null;
		}

		color.a = endAlpha;
		blackoutImage.color = color;
	}

	// 整個視野淡成一個顏色：VR 用貼在眼前的面片，電腦版用全螢幕圖片
	private IEnumerator FadeScreen(Color color, float to, float seconds)
	{
		float from = screenFade;
		for (float t = 0f; t < seconds; t += Time.deltaTime)
		{
			ApplyScreenFade(color, Mathf.SmoothStep(from, to, t / seconds));
			yield return null;
		}
		ApplyScreenFade(color, to);
		if (to <= 0f) ApplyScreenFade(Color.black, 0f);
	}

	private void ApplyScreenFade(Color color, float a)
	{
		screenFade = a;
		if (VRPlayerRig.IsActive)
		{
			VRPlayerRig.Instance.SetFadeColor(color);
			VRPlayerRig.Instance.SetFade(a);
		}
		else if (blackoutImage != null)
		{
			color.a = a;
			blackoutImage.color = color;
			if (blackoutImage.gameObject.activeSelf != a > 0f) blackoutImage.gameObject.SetActive(a > 0f);
		}
	}

	/// <summary>畫面現在被淡出的程度（0~1，測試用）</summary>
	public float ScreenFade { get { return screenFade; } }

	// 清單裡「亮幾秒就關掉的整片純色圖片」
	private bool IsFullScreenCard(ObjectToggleItem item)
	{
		if (!fullScreenCardsAsFade || !item.setActive || item.autoRevertAfterSeconds <= 0f || item.targetObject == null) return false;
		Image image = item.targetObject.GetComponent<Image>();
		return image != null && image.sprite == null && image.color.a > 0.9f && image.rectTransform.rect.width >= 1600f && image.transform.childCount == 0;
	}

	private IEnumerator FullScreenCardRoutine(ObjectToggleItem item)
	{
		Color color = item.targetObject.GetComponent<Image>().color;
		bool already = screenFade > 0.99f;
		AudioSource source = PlayItemAudio(item);
		if (!already) yield return StartCoroutine(FadeScreen(color, 1f, startFadeSeconds));
		yield return new WaitForSeconds(item.autoRevertAfterSeconds);
		if (source != null && (item.loopAudio || item.stopAudioOnRevert))
		{
			loopingSources.Remove(source);
			Destroy(source.gameObject);
		}
		if (!already) yield return StartCoroutine(FadeScreen(color, 0f, 0.7f));
	}

	private void TeleportPlayerToCheckpoint()
	{
		if (player == null) return;

		if (checkpointCube != null && !midCheckpoint)
		{
			savedPlayerPos = checkpointCube.position;
			savedPlayerRot = checkpointCube.rotation;
		}
		MovePlayerTo(savedPlayerPos, savedPlayerRot);
	}

	private void MovePlayerTo(Vector3 position, Quaternion rotation)
	{
		CharacterController cc = player.GetComponent<CharacterController>();
		if (cc != null) cc.enabled = false;

		Rigidbody rb = player.GetComponent<Rigidbody>();
		if (rb != null)
		{
			rb.velocity = Vector3.zero;
			rb.angularVelocity = Vector3.zero;
		}

		player.position = position;
		player.rotation = rotation;

		if (cc != null) cc.enabled = true;
		FPSController fps = player.GetComponent<FPSController>();
		if (fps != null) fps.SnapCamera();
		if (VRPlayerRig.IsActive) VRPlayerRig.Instance.AlignToPlayer();
	}

	public void TriggerEndEvent()
	{
		if (!isStartTriggered || isEndTriggered) return;
		isEndTriggered = true;

		StartCoroutine(EndEventRoutine());
	}

	private IEnumerator EndEventRoutine()
	{
		if (stopAndHideGhostAtEnd && nextbotGhost != null)
		{
			nextbotGhost.StopChasing();
			nextbotGhost.gameObject.SetActive(false);
		}

		// 先停掉前面階段的循環音訊，再執行終點清單
		StopLoopingAudio();
		if (ChaseEnded != null) ChaseEnded();

		if (whiteRoom != null && whiteRoom.isActiveAndEnabled && player != null) yield return StartCoroutine(WhiteRoomRoutine());
		else yield return StartCoroutine(ApplyStageSettingRoutine(onEndTriggerSetting));

		BackHome = true;
		if (ReturnedHome != null) ReturnedHome();
	}

	// 逃到終點：視野變白 → 出現在安靜的純白房間，可以轉頭走動 → 再被白光吞沒 → 回到玩具房
	private IEnumerator WhiteRoomRoutine()
	{
		Vector3 home = HomeSpot();
		Vector3 toRoom = FindEndingPosition() - home; toRoom.y = 0f;
		Quaternion homeRot = toRoom.sqrMagnitude > 0.01f ? Quaternion.LookRotation(toRoom) : player.rotation;

		yield return StartCoroutine(FadeScreen(Color.white, 1f, whiteRoom.enterFade));
		SetPlayerControls(false);
		whiteRoom.Show();
		MovePlayerTo(whiteRoom.Spawn, Quaternion.identity);
		// 玩具房在這段時間換回原本的樣子；清單裡的全螢幕白圖不用再出現
		skipFullScreenCards = true;
		StartCoroutine(ApplyStageSettingRoutine(onEndTriggerSetting));
		yield return null;
		yield return null;
		SetPlayerControls(true);
		yield return StartCoroutine(FadeScreen(Color.white, 0f, whiteRoom.revealFade));
		yield return new WaitForSeconds(whiteRoom.stay);

		yield return StartCoroutine(FadeScreen(Color.white, 1f, whiteRoom.leaveFade));
		SetPlayerControls(false);
		MovePlayerTo(home, homeRot);
		whiteRoom.Hide();
		skipFullScreenCards = false;
		yield return null;
		yield return null;
		SetPlayerControls(true);
		yield return StartCoroutine(FadeScreen(Color.white, 0f, whiteRoom.homeFade));
	}

	// 回到玩具房時站的位置：碰到終點的地方，再往房間裡一步（那裡有東西就留在原地）
	private Vector3 HomeSpot()
	{
		Vector3 here = player.position, dir = FindEndingPosition() - here; dir.y = 0f;
		CharacterController cc = player.GetComponent<CharacterController>();
		if (cc == null || dir.sqrMagnitude < 0.01f) return here;
		float s = player.lossyScale.y, r = cc.radius * s;
		Vector3 to = here + dir.normalized * 1f;
		Vector3 top = Vector3.up * (cc.height * 0.5f * s - r), low = Vector3.up * 0.12f;
		foreach (RaycastHit h in Physics.CapsuleCastAll(here + low, here + top, r, dir.normalized, 1f, ~(1 << player.gameObject.layer), QueryTriggerInteraction.Ignore))
			if (!h.transform.IsChildOf(player)) return here;
		return to;
	}

	public void TriggerEndingEvent(Vector3 triggerPosition)
	{
		if (isEndingTriggered) return;
		isStartTriggered = true;
		isEndingTriggered = true;

		StartCoroutine(EndingRoutine(triggerPosition));
	}

	private IEnumerator EndingRoutine(Vector3 triggerPosition)
	{
		SetPlayerControls(false);
		SetBodyVisible(false);

		if (player != null)
		{
			Rigidbody rb = player.GetComponent<Rigidbody>();
			if (rb != null && !rb.isKinematic)
			{
				rb.velocity = Vector3.zero;
				rb.angularVelocity = Vector3.zero;
			}
		}

		StopLoopingAudio();
		// 不等待清單，讓音效、燈光和物件移動同時進行
		StartCoroutine(ApplyStageSettingRoutine(onEndingSetting));

		Vector3 anchorCamPos = transform.position;
		Quaternion startRot = Quaternion.identity;
		// 記住鏡頭原本的父物件與位置，結局演完後要還原
		Transform originalParent = null;
		Vector3 originalLocalPos = Vector3.zero;
		Quaternion originalLocalRot = Quaternion.identity;
		bool vr = VRPlayerRig.IsActive;
		if (vr)
		{
			// VR：淡出後移到觀看位置並面向結局物件，之後頭可以自由轉動
			Vector3 eyePos = endingViewPoint != null
				? endingViewPoint.position
				: new Vector3(triggerPosition.x, mainCamera.transform.position.y, triggerPosition.z);
			Vector3 lookAt = endingObject != null ? endingObject.position + endingLookOffset : eyePos + player.forward;
			yield return StartCoroutine(VRPlayerRig.Instance.CutTo(eyePos, lookAt));
		}
		else if (mainCamera != null)
		{
			Transform cam = mainCamera.transform;
			originalParent = cam.parent;
			originalLocalPos = cam.localPosition;
			originalLocalRot = cam.localRotation;
			anchorCamPos = endingViewPoint != null
				? endingViewPoint.position
				: new Vector3(triggerPosition.x, cam.position.y, triggerPosition.z);
			startRot = cam.rotation;
			cam.SetParent(null);
			cam.position = anchorCamPos;
		}

		if (endingObject == null || endingTarget == null)
		{
			Debug.LogWarning("結局：請指定 Ending Object 和 Ending Target！");
		}
		else
		{
			endingObject.gameObject.SetActive(true);
		}

		bool canMove = endingObject != null && endingTarget != null;
		Vector3 startPos = canMove ? endingObject.position : Vector3.zero;
		Vector3 endPos = canMove ? endingTarget.position : Vector3.zero;
		if (godEffects != null) godEffects.Play(endingMoveDuration);
		bool arrived = false;

		// 物件移動和鏡頭轉向同時進行
		float totalTime = Mathf.Max(canMove ? endingMoveDuration : 0f, endingLookDuration);
		float elapsed = 0f;
		do
		{
			elapsed += Time.deltaTime;

			if (canMove)
			{
				float moveT = endingMoveDuration > 0f ? Mathf.Clamp01(elapsed / endingMoveDuration) : 1f;
				endingObject.position = Vector3.Lerp(startPos, endPos, moveT);
			}

			LookAtEndingObject(anchorCamPos, startRot, elapsed);
			if (!arrived && canMove && elapsed >= endingMoveDuration) { arrived = true; if (godEffects != null) godEffects.Arrive(); }
			yield return null;
		}
		while (elapsed < totalTime);
		if (!arrived && godEffects != null) godEffects.Arrive();

		float held = 0f;
		while (held < endingHoldDuration)
		{
			held += Time.deltaTime;
			elapsed += Time.deltaTime;
			LookAtEndingObject(anchorCamPos, startRot, elapsed);
			yield return null;
		}

		// 通關轉場：畫面慢慢被光吞沒變成全白，結束畫面再從白光中浮現
		if (whiteOutEnding && gameOverAfterEnding != null)
		{
			Color white = new Color(1f, 0.97f, 0.9f, 0f);
			if (vr) VRPlayerRig.Instance.SetFadeColor(white);
			if (blackoutImage != null) { blackoutImage.color = white; blackoutImage.gameObject.SetActive(true); }
			for (float t = 0f; t < endingWhiteFadeSeconds; t += Time.deltaTime) { SetEndingFade(Mathf.SmoothStep(0f, 1f, t / endingWhiteFadeSeconds), vr); yield return null; }
			SetEndingFade(1f, vr);
			yield return new WaitForSeconds(endingWhiteHoldSeconds);

			if (vr) VRPlayerRig.Instance.AlignToPlayer();
			else if (mainCamera != null)
			{
				mainCamera.transform.SetParent(originalParent);
				mainCamera.transform.localPosition = originalLocalPos;
				mainCamera.transform.localRotation = originalLocalRot;
			}
			SetBodyVisible(true);
			if (godEffects != null) godEffects.Stop();

			// 結束畫面開啟後遊戲時間會暫停，所以用不受暫停影響的時間淡出白光
			gameOverAfterEnding.TriggerEnding();
			for (float t = 0f; t < 1.8f; t += Time.unscaledDeltaTime) { SetEndingFade(1f - t / 1.8f, vr); yield return null; }
			SetEndingFade(0f, vr);
			if (blackoutImage != null) { blackoutImage.gameObject.SetActive(false); blackoutImage.color = Color.black; }
			if (vr) VRPlayerRig.Instance.SetFadeColor(Color.black);
			yield break;
		}

		bool fade = fadeToBlackAfterEnding && blackoutImage != null;
		if (fade)
		{
			blackoutImage.gameObject.SetActive(true);
			yield return StartCoroutine(FadeBlackout(0f, 1f, fadeOutDuration));
		}

		// 把鏡頭裝回玩家身上
		if (vr)
		{
			if (fade) VRPlayerRig.Instance.AlignToPlayer();
			else yield return StartCoroutine(VRPlayerRig.Instance.CutToPlayer());
		}
		else if (mainCamera != null)
		{
			mainCamera.transform.SetParent(originalParent);
			mainCamera.transform.localPosition = originalLocalPos;
			mainCamera.transform.localRotation = originalLocalRot;
		}

		if (fade)
		{
			yield return StartCoroutine(FadeBlackout(1f, 0f, fadeInDuration));
			blackoutImage.gameObject.SetActive(false);
		}

		SetBodyVisible(true);
		if (godEffects != null) godEffects.Stop();
		if (gameOverAfterEnding != null)
		{
			gameOverAfterEnding.TriggerEnding();
			yield break;
		}

		// 恢復玩家操作
		SetPlayerControls(true);
	}

	private void SetEndingFade(float a, bool vr)
	{
		if (blackoutImage != null) { Color c = blackoutImage.color; c.a = a; blackoutImage.color = c; }
		if (vr) VRPlayerRig.Instance.SetFade(a);
	}

	// 跟階段二相同：固定鏡頭位置，用 SmoothStep + Slerp 轉向目標
	private void LookAtEndingObject(Vector3 anchorCamPos, Quaternion startRot, float elapsed)
	{
		if (mainCamera == null || endingObject == null || VRPlayerRig.IsActive) return;

		mainCamera.transform.position = anchorCamPos;

		Vector3 lookDir = endingObject.position + endingLookOffset - anchorCamPos;
		if (lookDir.sqrMagnitude < 0.001f) return;

		float t = endingLookDuration > 0f ? Mathf.Clamp01(elapsed / endingLookDuration) : 1f;
		float smoothT = Mathf.SmoothStep(0f, 1f, t);
		mainCamera.transform.rotation = Quaternion.Slerp(startRot, Quaternion.LookRotation(lookDir), smoothT);
	}

	// ---------- Debug Mode ----------

	// 記住所有清單物件的初始狀態，跳關前還原
	private void CaptureInitialState()
	{
		float ambient = RenderSettings.ambientIntensity;
		restoreActions.Add(() => RenderSettings.ambientIntensity = ambient);

		StageSetting[] stages = { onStartTriggerSetting, afterCameraMoveSetting, onEndTriggerSetting, onEndingSetting };
		foreach (var setting in stages)
		{
			foreach (var item in setting.objectToggles)
			{
				GameObject target = item.targetObject;
				if (target == null) continue;

				bool active = target.activeSelf;
				restoreActions.Add(() => target.SetActive(active));

				Light light = target.GetComponentInChildren<Light>(true);
				if (light != null)
				{
					Color color = light.color;
					float intensity = light.intensity;
					restoreActions.Add(() => { light.color = color; light.intensity = intensity; });
				}
				Text text = target.GetComponentInChildren<Text>(true);
				if (text != null)
				{
					Color color = text.color;
					string content = text.text;
					restoreActions.Add(() => { text.color = color; text.text = content; });
				}
				Collider col = target.GetComponentInChildren<Collider>(true);
				if (col != null)
				{
					bool isTrigger = col.isTrigger;
					restoreActions.Add(() => col.isTrigger = isTrigger);
				}
			}
		}

		if (mainCamera != null && !VRPlayerRig.IsActive)
		{
			Transform cam = mainCamera.transform;
			Transform parent = cam.parent;
			Vector3 pos = cam.localPosition;
			Quaternion rot = cam.localRotation;
			restoreActions.Add(() => { cam.SetParent(parent); cam.localPosition = pos; cam.localRotation = rot; });
		}
		if (endingObject != null)
		{
			Vector3 pos = endingObject.position;
			Quaternion rot = endingObject.rotation;
			bool active = endingObject.gameObject.activeSelf;
			restoreActions.Add(() => { endingObject.SetPositionAndRotation(pos, rot); endingObject.gameObject.SetActive(active); });
		}
		if (nextbotGhost != null)
		{
			bool active = nextbotGhost.gameObject.activeSelf;
			restoreActions.Add(() => nextbotGhost.gameObject.SetActive(active));
		}
	}

	private void ResetAll()
	{
		StopAllCoroutines();

		foreach (var source in activeSources)
		{
			if (source != null) Destroy(source.gameObject);
		}
		activeSources.Clear();
		loopingSources.Clear();

		if (nextbotGhost != null && nextbotGhost.gameObject.activeSelf)
		{
			nextbotGhost.StopChasing();
			nextbotGhost.ResetGhost(false);
		}

		foreach (var restore in restoreActions) restore();

		if (blackoutImage != null)
		{
			blackoutImage.color = new Color(0f, 0f, 0f, 0f);
			blackoutImage.gameObject.SetActive(false);
		}
		ApplyScreenFade(Color.black, 0f);
		skipFullScreenCards = false;
		BackHome = false;
		if (whiteRoom != null) whiteRoom.Hide();

		if (VRPlayerRig.IsActive)
		{
			VRPlayerRig.Instance.SetFade(0f);
			VRPlayerRig.Instance.AlignToPlayer();
		}

		isStartTriggered = false;
		isEndTriggered = false;
		isEndingTriggered = false;
		isRespawning = false;
		isChaseDelayed = false;
		ResetChaseCheckpoints();
		redPhase = false;
		if (jumpscare != null) jumpscare.Hide();
		SetBodyVisible(true);
		SetPlayerControls(true);
	}

	// stage 0 = 回到遊戲開始的狀態
	private void DebugJump(int stage)
	{
		ResetAll();
		StartCoroutine(DebugJumpRoutine(stage));
	}

	private IEnumerator DebugJumpRoutine(int stage)
	{
		// 等一幀，讓物件開關生效
		yield return null;

		SavePlayerCheckpoint();
		TeleportPlayerToCheckpoint();
		if (stage <= 0) yield break;

		isStartTriggered = true;

		// 前面階段：照清單順序直接套用結果
		if (stage > 1) ApplyStageInstantly(onStartTriggerSetting);
		if (stage > 3) ApplyStageInstantly(afterCameraMoveSetting);
		redPhase = stage > 3;
		if (stage > 4)
		{
			isEndTriggered = true;
			if (stopAndHideGhostAtEnd && nextbotGhost != null) nextbotGhost.gameObject.SetActive(false);
			StopLoopingAudio();
			ApplyStageInstantly(onEndTriggerSetting);
		}

		// 目前階段：照清單順序、延遲秒數正常執行
		if (stage <= 3)
		{
			StartCoroutine(StartEventRoutine(stage));
		}
		else if (stage == 4)
		{
			MovePlayerToZone(EventTriggerZone.TriggerType.EndPoint);
			TriggerEndEvent();
		}
		else
		{
			MovePlayerToZone(EventTriggerZone.TriggerType.Ending);
			TriggerEndingEvent(FindEndingPosition());
		}
	}

	private EventTriggerZone FindZone(EventTriggerZone.TriggerType type)
	{
		foreach (var zone in FindObjectsByType<EventTriggerZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
		{
			if (zone.triggerType == type) return zone;
		}
		return null;
	}

	private void MovePlayerToZone(EventTriggerZone.TriggerType type)
	{
		EventTriggerZone zone = FindZone(type);
		if (player == null || zone == null) return;

		CharacterController cc = player.GetComponent<CharacterController>();
		if (cc != null) cc.enabled = false;
		player.position = zone.transform.position;
		if (cc != null) cc.enabled = true;
	}

	private Vector3 FindEndingPosition()
	{
		EventTriggerZone zone = FindZone(EventTriggerZone.TriggerType.Ending);
		if (zone == null) return player != null ? player.position : transform.position;
		Collider col = zone.GetComponent<Collider>();
		return col != null ? col.bounds.center : zone.transform.position;
	}

	private void ApplyStageInstantly(StageSetting setting)
	{
		RenderSettings.ambientIntensity = setting.intensityMultiplier;

		foreach (var item in setting.objectToggles)
		{
			if (item.targetObject == null) continue;
			ApplyVisuals(item);
			// 有自動恢復的項目，直接套用恢復後的狀態
			bool reverts = item.autoRevertAfterSeconds > 0f;
			item.targetObject.SetActive(reverts ? !item.setActive : item.setActive);

			if (item.makeSolid)
			{
				Collider wall = item.targetObject.GetComponentInChildren<Collider>(true);
				if (wall != null) wall.isTrigger = false;
			}
			if (item.loopAudio && !reverts) PlayItemAudio(item);
		}
	}

	void OnGUI()
	{
		if (!DebugEnabled) return;

		Event e = Event.current;
		if (e.type == EventType.KeyDown)
		{
			if (e.keyCode >= KeyCode.F1 && e.keyCode <= KeyCode.F5) DebugJump(e.keyCode - KeyCode.F1 + 1);
			else if (e.keyCode == KeyCode.F6) DebugJump(0);
		}

		string[] names = { "F1 起點", "F2 鏡頭動畫", "F3 追逐", "F4 終點", "F5 結局" };
		for (int i = 0; i < names.Length; i++)
		{
			if (GUI.Button(new Rect(10, 10 + i * 35, 140, 30), names[i])) DebugJump(i + 1);
		}
		if (GUI.Button(new Rect(10, 185, 140, 30), "F6 重新開始")) DebugJump(0);
	}

	// 依序執行清單的協程
	private IEnumerator ApplyStageSettingRoutine(StageSetting setting)
	{
		RenderSettings.ambientIntensity = setting.intensityMultiplier;

		foreach (var item in setting.objectToggles)
		{
			if (item.targetObject == null) continue;
			if (item.waitUntilFinished)
			{
				// 等待這個項目完整執行完畢（包含延遲與自動恢復秒數），才進入下一個
				yield return StartCoroutine(ProcessObjectToggle(item));
			}
			else
			{
				// 不等待，直接背景執行並立刻跳下一列
				StartCoroutine(ProcessObjectToggle(item));
			}
		}
	}
	private IEnumerator ProcessObjectToggle(ObjectToggleItem item)
	{
		if (item.delaySeconds > 0f)
		{
			yield return new WaitForSeconds(item.delaySeconds);
		}
		if (item.targetObject == null) yield break;
		if (IsFullScreenCard(item))
		{
			if (!skipFullScreenCards) yield return StartCoroutine(FullScreenCardRoutine(item));
			else PlayItemAudio(item);
			yield break;
		}
		ApplyVisuals(item);
		item.targetObject.SetActive(item.setActive);
		if (item.makeSolid)
		{
			// 獨立執行，等玩家穿過時不會卡住清單
			StartCoroutine(MakeSolidRoutine(item));
		}
		AudioSource source = PlayItemAudio(item);
		float audioStartTime = Time.time;

		if (item.autoRevertAfterSeconds > 0f)
		{
			yield return new WaitForSeconds(item.autoRevertAfterSeconds);
			if (item.targetObject != null)
			{
				item.targetObject.SetActive(!item.setActive);
			}
			if (source != null && (item.loopAudio || item.stopAudioOnRevert))
			{
				loopingSources.Remove(source);
				Destroy(source.gameObject);
				yield break;
			}
		}

		if (item.waitForAudio && item.waitUntilFinished && !item.loopAudio && item.audioClip != null)
		{
			float remaining = item.audioClip.length - (Time.time - audioStartTime);
			if (remaining > 0f)
			{
				yield return new WaitForSeconds(remaining);
			}
		}
	}

	private IEnumerator MakeSolidRoutine(ObjectToggleItem item)
	{
		Collider wall = item.targetObject.GetComponentInChildren<Collider>(true);
		if (wall == null) yield break;

		if (item.solidAfterPlayerPasses && player != null)
		{
			Collider body = player.GetComponent<CharacterController>();
			if (body == null) body = player.GetComponentInChildren<Collider>();

			if (body != null)
			{
				wall.isTrigger = true;
				bool wasInside = false;
				float enterSide = 0f;

				while (wall != null)
				{
					Vector3 direction;
					float distance;
					bool inside = Physics.ComputePenetration(
						body, body.transform.position, body.transform.rotation,
						wall, wall.transform.position, wall.transform.rotation,
						out direction, out distance);

					// 以牆的藍色 Z 軸判斷玩家在哪一側
					float side = Vector3.Dot(body.bounds.center - wall.bounds.center, wall.transform.forward);

					if (inside && !wasInside) enterSide = side;
					// 從另一側離開才算穿過
					if (!inside && wasInside && enterSide * side < 0f) break;

					wasInside = inside;
					yield return new WaitForFixedUpdate();
				}
			}
		}

		if (wall != null) wall.isTrigger = false;
	}

	// 用獨立的暫時物件播放，目標物件被關閉時聲音才不會中斷
	private AudioSource PlayItemAudio(ObjectToggleItem item)
	{
		if (item.audioClip == null) return null;

		GameObject audioObject = new GameObject("ToggleAudio_" + item.audioClip.name);
		audioObject.transform.position = item.targetObject.transform.position;

		AudioSource source = audioObject.AddComponent<AudioSource>();
		source.clip = item.audioClip;
		source.volume = item.audioVolume;
		source.spatialBlend = item.spatialBlend;
		source.loop = item.loopAudio;
		source.Play();
		activeSources.Add(source);

		if (item.loopAudio)
		{
			loopingSources.Add(source);
		}
		else
		{
			Destroy(audioObject, item.audioClip.length + 0.1f);
		}
		return source;
	}

	private void StopLoopingAudio()
	{
		foreach (var source in loopingSources)
		{
			if (source != null) Destroy(source.gameObject);
		}
		loopingSources.Clear();
	}
	private void ApplyVisuals(ObjectToggleItem item)
	{
		if (item.changeLight)
		{
			Light lightComp = item.targetObject.GetComponentInChildren<Light>(true);
			if (lightComp != null)
			{
				lightComp.color = item.lightColor;
				lightComp.intensity = item.lightIntensity;
			}
		}
		if (item.changeText)
		{
			Text textComp = item.targetObject.GetComponentInChildren<Text>(true);
			if (textComp != null)
			{
				textComp.color = item.textColor;
				LocalizedText.Set(textComp, item.newTextContent, item.newTextContentEn);
			}
		}
	}

	private void SetBodyVisible(bool visible)
	{
		if (playerBody == null) return;
		// VR 的身體在自己的圖層，頭盔本來就看不到，只留給倒影和鏡子
		if (VRPlayerRig.IsActive && PlayerBodyVR.Active) { playerBody.enabled = true; return; }
		playerBody.enabled = visible && !(hideBodyInVR && VRPlayerRig.IsActive);
	}

	private void SetPlayerControls(bool enable)
	{
		foreach (var script in playerControlScripts)
		{
			if (script != null)
			{
				script.enabled = enable;
			}
		}
	}
}