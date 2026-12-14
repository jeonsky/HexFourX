using UnityEngine;

namespace HexFourX.Game
{
    /// <summary>
    /// 탑다운 기울기 카메라. WASD/방향키 이동, 우클릭(또는 휠 클릭) 드래그 이동, 휠 줌.
    /// </summary>
    public sealed class CameraController : MonoBehaviour
    {
        public float Pitch = 58f;
        public float Distance = 19f;
        public float MinDistance = 5f;
        public float MaxDistance = 28f;
        public float KeyPanSpeed = 0.9f;
        public float DragSpeed = 0.0018f;
        public float ZoomSpeed = 3f;

        Vector3 focus;
        Vector3 focusTarget;
        float distanceTarget = -1f;
        Vector3 boundsMin;
        Vector3 boundsMax;
        Vector2 lastMouse;
        bool dragging;

        public void Setup(Vector3 center, Vector3 min, Vector3 max)
        {
            focus = center;
            focusTarget = center;
            boundsMin = min;
            boundsMax = max;
            if (distanceTarget < 0f) distanceTarget = Distance;
            Apply();
        }

        /// <summary>카메라 초점을 해당 위치로 부드럽게 옮긴다 (zoom > 0이면 거리도 함께).</summary>
        public void FocusOn(Vector3 world, float zoom = -1f)
        {
            focusTarget = new Vector3(world.x, 0f, world.z);
            if (zoom > 0f) distanceTarget = Mathf.Clamp(zoom, MinDistance, MaxDistance);
        }

        /// <summary>줌 버튼용: 양수 = 축소(멀어짐), 음수 = 확대.</summary>
        public void ZoomBy(float amount)
        {
            if (distanceTarget < 0f) distanceTarget = Distance;
            distanceTarget = Mathf.Clamp(distanceTarget + amount, MinDistance, MaxDistance);
        }

        /// <summary>시작 연출: 멀리서 시작해 목표 거리로 줌인.</summary>
        public void IntroZoom(float from)
        {
            if (distanceTarget < 0f) distanceTarget = Distance;
            Distance = Mathf.Max(from, distanceTarget);
            Apply();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;

            Vector2 axis = GameInput.MoveAxis;
            if (distanceTarget < 0f) distanceTarget = Distance;
            if (axis.sqrMagnitude > 0f)
            {
                focusTarget += new Vector3(axis.x, 0f, axis.y) * (KeyPanSpeed * Distance * dt);
            }

            Vector2 mouse = GameInput.MousePosition;
            bool drag = GameInput.RightHeld || GameInput.MiddleHeld;
            if (drag && dragging)
            {
                Vector2 delta = mouse - lastMouse;
                focusTarget -= new Vector3(delta.x, 0f, delta.y) * (Distance * DragSpeed);
                focus = focusTarget;
            }
            dragging = drag;
            lastMouse = mouse;

            // 스크롤(트랙패드 두 손가락 / 휠) = 지도 이동. ⌘·Ctrl·Option + 스크롤 = 줌.
            Vector2 sd = GameInput.ScrollDelta;
            if (sd.sqrMagnitude > 0.000001f)
            {
                if (GameInput.ZoomModifier)
                {
                    float z = Mathf.Clamp(sd.y, -3f, 3f);
                    distanceTarget = Mathf.Clamp(distanceTarget - z * ZoomSpeed * 0.6f, MinDistance, MaxDistance);
                }
                else
                {
                    float sx = Mathf.Clamp(sd.x, -4f, 4f);
                    float sy = Mathf.Clamp(sd.y, -4f, 4f);
                    focusTarget += new Vector3(sx, 0f, sy) * (Distance * 0.035f); // 손가락 방향대로 지도가 따라오게
                }
            }

            // 키보드 줌 (E/= 확대, Q/- 축소)
            float zk = GameInput.ZoomKeys;
            if (Mathf.Abs(zk) > 0f)
            {
                distanceTarget = Mathf.Clamp(distanceTarget - zk * 12f * dt, MinDistance, MaxDistance);
            }

            // 가장자리 칸도 화면 가운데(UI 위)로 올 수 있게 여유를 둔다
            const float margin = 2.5f;
            focusTarget.x = Mathf.Clamp(focusTarget.x, boundsMin.x - margin, boundsMax.x + margin);
            focusTarget.z = Mathf.Clamp(focusTarget.z, boundsMin.z - margin, boundsMax.z + margin);
            float k = 1f - Mathf.Exp(-dt * 7f);
            focus = Vector3.Lerp(focus, focusTarget, k);
            Distance = Mathf.Lerp(Distance, distanceTarget, 1f - Mathf.Exp(-dt * 4f));
            Apply();
        }

        void Apply()
        {
            Quaternion rotation = Quaternion.Euler(Pitch, 0f, 0f);
            transform.rotation = rotation;
            transform.position = focus - rotation * Vector3.forward * Distance;
        }
    }
}
