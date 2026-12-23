using UnityEngine;

public class GlobalGrassInteractor : MonoBehaviour
{
    [Tooltip("把玩家角色物件拖進這裡")]
    public Transform player;

    [Tooltip("花草被壓倒後的回彈平滑速度（越小回彈越慢）")]
    public float recoverSpeed = 6f;

    private Vector3 smoothPlayerPos;

    void Start()
    {
        if (player != null)
            smoothPlayerPos = player.position;
    }

    void Update()
    {
        if (player == null) return;

        // 讓座標帶有微幅延遲平滑，使花草倒下與回彈更自然不生硬
        smoothPlayerPos = Vector3.Lerp(smoothPlayerPos, player.position, Time.deltaTime * recoverSpeed);

        // 全局廣播給所有使用 InteractiveGrassFlower 的材質球
        Shader.SetGlobalVector("_GlobalPlayerPos", smoothPlayerPos);
    }
}
