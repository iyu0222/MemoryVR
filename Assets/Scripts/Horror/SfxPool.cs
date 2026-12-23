using UnityEngine;

/// <summary>
/// 從一組音效裡隨機挑一個，不會連續兩次挑到同一個，避免同一個聲音一直重複。
/// </summary>
public static class SfxPool
{
    /// <param name="pool">候選音效（可以是空的）</param>
    /// <param name="fallback">候選音效是空的時候用這個</param>
    /// <param name="last">上一次挑到的索引，呼叫端自己保存</param>
    public static AudioClip Pick(AudioClip[] pool, AudioClip fallback, ref int last)
    {
        int count = 0;
        if (pool != null) foreach (AudioClip c in pool) if (c != null) count++;
        if (count == 0) return fallback;
        if (count == 1) { foreach (AudioClip c in pool) if (c != null) return c; }

        for (int tries = 0; tries < 8; tries++)
        {
            int i = Random.Range(0, pool.Length);
            if (pool[i] == null || i == last) continue;
            last = i;
            return pool[i];
        }
        foreach (AudioClip c in pool) if (c != null) return c;
        return fallback;
    }
}
