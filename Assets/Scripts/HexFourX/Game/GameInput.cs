using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace HexFourX.Game
{
    /// <summary>
    /// 입력 래퍼. 프로젝트가 새 Input System이든 기존 Input Manager든 같은 코드로 동작한다.
    /// </summary>
    public static class GameInput
    {
#if ENABLE_INPUT_SYSTEM
        public static Vector2 MousePosition
        {
            get
            {
                Mouse m = Mouse.current;
                return m != null ? m.position.ReadValue() : Vector2.zero;
            }
        }

        public static bool LeftClicked
        {
            get
            {
                Mouse m = Mouse.current;
                return m != null && m.leftButton.wasPressedThisFrame;
            }
        }

        public static bool RightHeld
        {
            get
            {
                Mouse m = Mouse.current;
                return m != null && m.rightButton.isPressed;
            }
        }

        public static bool MiddleHeld
        {
            get
            {
                Mouse m = Mouse.current;
                return m != null && m.middleButton.isPressed;
            }
        }

        /// <summary>휠 입력. 한 칸이 대략 1 정도가 되도록 정규화한다.</summary>
        public static float Scroll
        {
            get
            {
                Mouse m = Mouse.current;
                if (m == null) return 0f;
                float y = m.scroll.ReadValue().y;
                if (Mathf.Abs(y) < 0.01f) return 0f;
                return Mathf.Sign(y) * Mathf.Clamp(Mathf.Abs(y) / 120f, 0.1f, 2f);
            }
        }

        /// <summary>스크롤 원본값(트랙패드 두 손가락 / 휠). 플랫폼별 단위 차이를 대략 맞춘다.</summary>
        public static Vector2 ScrollDelta
        {
            get
            {
                Mouse m = Mouse.current;
                if (m == null) return Vector2.zero;
                Vector2 v = m.scroll.ReadValue();
                if (Mathf.Abs(v.x) > 20f || Mathf.Abs(v.y) > 20f) v /= 120f; // 윈도우식 휠(한 칸=120)
                return v;
            }
        }

        /// <summary>⌘ / Ctrl / Option을 누른 채 스크롤하면 줌.</summary>
        public static bool ZoomModifier
        {
            get
            {
                Keyboard k = Keyboard.current;
                return k != null && (k.leftMetaKey.isPressed || k.rightMetaKey.isPressed || k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed || k.leftAltKey.isPressed || k.rightAltKey.isPressed);
            }
        }

        /// <summary>키보드 줌: +1 확대(E, =), -1 축소(Q, -).</summary>
        public static float ZoomKeys
        {
            get
            {
                Keyboard k = Keyboard.current;
                if (k == null) return 0f;
                float z = 0f;
                if (k.eKey.isPressed || k.equalsKey.isPressed) z += 1f;
                if (k.qKey.isPressed || k.minusKey.isPressed) z -= 1f;
                return z;
            }
        }

        public static Vector2 MoveAxis
        {
            get
            {
                Keyboard k = Keyboard.current;
                if (k == null) return Vector2.zero;
                float x = 0f;
                float y = 0f;
                if (k.dKey.isPressed || k.rightArrowKey.isPressed) x += 1f;
                if (k.aKey.isPressed || k.leftArrowKey.isPressed) x -= 1f;
                if (k.wKey.isPressed || k.upArrowKey.isPressed) y += 1f;
                if (k.sKey.isPressed || k.downArrowKey.isPressed) y -= 1f;
                return new Vector2(x, y);
            }
        }

        public static bool RestartPressed
        {
            get
            {
                Keyboard k = Keyboard.current;
                return k != null && k.rKey.wasPressedThisFrame;
            }
        }
        public static bool EndTurnPressed
        {
            get
            {
                Keyboard k = Keyboard.current;
                return k != null && (k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
            }
        }

        public static bool CancelPressed
        {
            get
            {
                Keyboard k = Keyboard.current;
                return k != null && k.escapeKey.wasPressedThisFrame;
            }
        }

        public static bool FoundCityPressed
        {
            get
            {
                Keyboard k = Keyboard.current;
                return k != null && k.fKey.wasPressedThisFrame;
            }
        }

        public static bool NextUnitPressed
        {
            get
            {
                Keyboard k = Keyboard.current;
                return k != null && k.nKey.wasPressedThisFrame;
            }
        }

        public static bool MenuPressed
        {
            get
            {
                Keyboard k = Keyboard.current;
                return k != null && k.mKey.wasPressedThisFrame;
            }
        }
#else
        public static Vector2 MousePosition
        {
            get { return Input.mousePosition; }
        }

        public static bool LeftClicked
        {
            get { return Input.GetMouseButtonDown(0); }
        }

        public static bool RightHeld
        {
            get { return Input.GetMouseButton(1); }
        }

        public static bool MiddleHeld
        {
            get { return Input.GetMouseButton(2); }
        }

        public static float Scroll
        {
            get { return Input.mouseScrollDelta.y; }
        }

        public static Vector2 ScrollDelta
        {
            get { return Input.mouseScrollDelta; }
        }

        public static bool ZoomModifier
        {
            get
            {
                return Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand) || Input.GetKey(KeyCode.LeftControl)
                    || Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            }
        }

        public static float ZoomKeys
        {
            get
            {
                float z = 0f;
                if (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.Equals)) z += 1f;
                if (Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.Minus)) z -= 1f;
                return z;
            }
        }

        public static Vector2 MoveAxis
        {
            get
            {
                float x = 0f;
                float y = 0f;
                if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
                if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
                if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
                if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
                return new Vector2(x, y);
            }
        }

        public static bool RestartPressed
        {
            get { return Input.GetKeyDown(KeyCode.R); }
        }
        public static bool EndTurnPressed
        {
            get { return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return); }
        }

        public static bool CancelPressed
        {
            get { return Input.GetKeyDown(KeyCode.Escape); }
        }

        public static bool FoundCityPressed
        {
            get { return Input.GetKeyDown(KeyCode.F); }
        }

        public static bool NextUnitPressed
        {
            get { return Input.GetKeyDown(KeyCode.N); }
        }

        public static bool MenuPressed
        {
            get { return Input.GetKeyDown(KeyCode.M); }
        }
#endif
    }
}
