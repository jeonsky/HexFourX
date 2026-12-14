using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// Play를 누르면 씬 설정 없이 게임을 자동으로 만든다.
    /// 이 폴더는 HexFourX 전용 새 프로젝트에만 넣는다 (다른 프로젝트에서도 Play마다 실행됨).
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (GameObject.Find("HexFourX") != null) return;

            GameObject go = new GameObject("HexFourX");
            go.AddComponent<GameController>();
        }
    }
}
