using UnityEngine;

public class CollectibleItem : MonoBehaviour
{
    private LevelCollectManager manager;
    private int myStageIndex;
    private bool isCollected = false;

    public void Initialize(LevelCollectManager mgr, int stageIdx)
    {
        manager = mgr;
        myStageIndex = stageIdx;
    }

    private void OnTriggerEnter(Collider other)
    {
        // 確認碰到的是玩家
        if (manager != null && other.CompareTag(manager.playerTag)) Collect();
    }

    // 撿起這個收集物（玩家身體碰到，或 VR 的手碰到）；成功撿起時回傳 true
    public bool Collect()
    {
        if (isCollected || manager == null) return false;

        isCollected = true;
        manager.OnItemCollected(myStageIndex, this);
        return true;
    }
}
