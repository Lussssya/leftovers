using UnityEngine;

namespace Leftovers
{
    internal static class KitchenViewport
    {
        // The Game view used to tune the kitchen HUD and door travel.
        public const int ReferenceWidth = 1728;
        public const int ReferenceHeight = 882;

        public static float UiScale => Mathf.Min(
            Mathf.Max(1, Screen.width) / (float)ReferenceWidth,
            Mathf.Max(1, Screen.height) / (float)ReferenceHeight);

        public static float Width => Screen.width / UiScale;
        public static float Height => Screen.height / UiScale;

        public static Vector2 ReadDoorDrag(Vector2 pointerDelta, bool relativeInput, Camera camera, FirstPersonController player)
        {
            // Locked mouse axes report motion independently of the render resolution.
            Vector2 movement = relativeInput
                ? new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f
                : pointerDelta * (ReferenceHeight / (float)Mathf.Max(1, camera.pixelHeight));
            float scale = player != null ? player.mouseSensitivity / FirstPersonController.DefaultMouseSensitivity : 1f;
            return movement * scale;
        }
    }
}
