using UnityEditor;

// 讓 MCP for Unity 使用 stdio 連線（搭配 D:\memroy_VR\.mcp.json），並關閉匿名使用統計。
[InitializeOnLoad]
public static class McpLocalSetup
{
    static McpLocalSetup()
    {
        EditorPrefs.SetBool("MCPForUnity.TelemetryDisabled", true);
        if (!EditorPrefs.HasKey("MCPForUnity.UseHttpTransport"))
            EditorPrefs.SetBool("MCPForUnity.UseHttpTransport", false);
    }
}
