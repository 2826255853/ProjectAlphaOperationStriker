#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

namespace AlphaStriker.Cinematics
{
    public sealed class AfterThunderPreviewInput : MonoBehaviour
    {
        public AfterThunderView view;
        void Update()
        {
            if (!Application.isFocused || Mouse.current == null) return;
            var mouse = Mouse.current;
            if (Keyboard.current?.escapeKey.wasPressedThisFrame == true)
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
            else if (view.CanLook && mouse.leftButton.wasPressedThisFrame)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            if (Cursor.lockState == CursorLockMode.Locked)
                view.Look(mouse.delta.ReadValue() * .105f);
        }

    }
}
#endif
