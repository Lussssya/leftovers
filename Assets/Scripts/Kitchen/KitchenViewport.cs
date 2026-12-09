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

        public static Vector2 ReadDoorDrag(Vector2 pointerDelta, bool relativeInput, Camera camera)
        {
            // Locked mouse axes report motion independently of the render resolution.
            if (relativeInput)
                return new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;

            // An unlocked pointer reports render pixels. Convert those to preview units.
            return pointerDelta * (ReferenceHeight / (float)Mathf.Max(1, camera.pixelHeight));
        }
    }
}
