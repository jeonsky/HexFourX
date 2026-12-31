using System.IO;
using UnityEditor;
using UnityEngine;

namespace HexFourX.EditorTools
{
    /// <summary>포트폴리오용 고해상도 플레이 화면 캡쳐. 게임 뷰 해상도의 2배로 저장한다.</summary>
    public static class ScreenshotTool
    {
        const int SuperSize = 2;   // 1600x900 게임 뷰 -> 3200x1800 PNG

        [MenuItem("HexFourX/스크린샷 저장 _F11")]
        static void Shot()
        {
            if (!EditorApplication.isPlaying)
            {
                Debug.LogWarning("[HexFourX] 플레이 중에만 캡쳐할 수 있습니다.");
                return;
            }

            Directory.CreateDirectory("Screenshots");
            string path = $"Screenshots/hexfourx_{System.DateTime.Now:yyyyMMdd_HHmmss}.png";
            ScreenCapture.CaptureScreenshot(path, SuperSize);
            Debug.Log($"[HexFourX] 저장: {path}");
        }
    }
}
