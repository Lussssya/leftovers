using TMPro;
using UnityEngine;

namespace Leftovers
{
    public class FridgeRestartNote : MonoBehaviour
    {
        public int cyclesToReveal = 5;
        public float restartFadeOutSeconds = .65f;
        public float restartBlackHoldSeconds = .15f;
        public float restartFadeInSeconds = 2f;
        public float openAngle = 30f;
        public float closedAngle = 2f;
        Material paperMaterial;
        TMP_FontAsset handwriting;
        GameObject paper;
        FridgeDoor fridgeDoor;
        KitchenGameResult result;
        int completedCycles;
        bool opened;
        float furthestAngle;

        void Start()
        {
            fridgeDoor = GetComponent<FridgeDoor>();
            result = FindObjectOfType<KitchenGameResult>();
        }

        void LateUpdate()
        {
            if (RestartTransition.IsRunning || fridgeDoor == null || result == null || result.Finished || Time.timeScale == 0f) return;
            if (paper != null)
            {
                if (Input.GetKeyDown(KeyCode.R))
                {
                    BedroomSecrets.DreamThoughtPending = true;
                    RestartTransition.Begin(gameObject.scene.name, restartFadeOutSeconds,
                        restartBlackHoldSeconds, restartFadeInSeconds);
                }
                return;
            }
            if (fridgeDoor.Angle >= openAngle) opened = true;
            furthestAngle = Mathf.Max(furthestAngle, fridgeDoor.Angle);
            if (opened && completedCycles >= cyclesToReveal - 1 &&
                fridgeDoor.Angle < furthestAngle - 0.5f)
            {
                Show();
                return;
            }
            if (opened && fridgeDoor.Angle <= closedAngle)
            {
                opened = false;
                furthestAngle = 0f;
                completedCycles++;
            }
        }

        void Show()
        {
            MeshFilter door = GetComponent<MeshFilter>();
            if (door == null || door.sharedMesh == null) return;

            Bounds bounds = door.sharedMesh.bounds;
            Vector3 position = bounds.center;
            position.x = Mathf.Lerp(bounds.min.x, bounds.max.x, 0.35f);
            position.y = Mathf.Lerp(bounds.min.y, bounds.max.y, 0.65f);
            position.z = bounds.max.z;

            GameObject probe = new GameObject("Note placement");
            probe.transform.SetParent(transform, false);
            MeshCollider surface = probe.AddComponent<MeshCollider>();
            surface.sharedMesh = door.sharedMesh;
            Physics.SyncTransforms();
            Vector3 origin = transform.TransformPoint(position) + transform.forward;
            RaycastHit hit;
            if (surface.Raycast(new Ray(origin, -transform.forward), out hit, 3f))
            {
                position = transform.InverseTransformPoint(hit.point);
            }
            surface.enabled = false;
            Destroy(probe);

            GameObject model = Resources.Load<GameObject>("FridgeNote/CurledStickyNote");
            paper = Instantiate(model);
            paper.name = "Yellow fridge note";
            paper.transform.SetParent(transform, false);
            paper.transform.localPosition = position + Vector3.forward * 0.004f;
            paper.transform.localRotation = Quaternion.Euler(0f, 180f, -5f);
            paper.transform.localScale = new Vector3(0.27f, 0.25f, 1f);
            paperMaterial = new Material(Shader.Find("Standard"));
            paperMaterial.color = new Color(1f, 0.84f, 0.19f);
            paperMaterial.SetFloat("_Glossiness", 0.05f);
            foreach (Renderer renderer in paper.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterial = paperMaterial;
            }

            GameObject writing = new GameObject("Note text");
            writing.transform.SetParent(paper.transform, false);
            writing.transform.localPosition = new Vector3(0f, 0.12f, -0.002f);
            TextMeshPro text = writing.AddComponent<TextMeshPro>();
            text.text = "Press R\nto jump!";
            Font font = Resources.Load<Font>("FridgeNote/Kalam-Regular");
            handwriting = TMP_FontAsset.CreateFontAsset(font);
            handwriting.material.SetFloat("_FaceDilate", -0.1f);
            text.font = handwriting;
            text.fontSize = 1.7f;
            text.color = new Color(0f, 0f, 0f);
            text.alignment = TextAlignmentOptions.Center;
            text.rectTransform.sizeDelta = new Vector2(0.9f, 0.62f);
            text.enableWordWrapping = false;

        }

        void OnDestroy()
        {
            if (paperMaterial != null) Destroy(paperMaterial);
            if (handwriting != null)
            {
                foreach (Texture2D atlas in handwriting.atlasTextures) Destroy(atlas);
                Destroy(handwriting.material);
                Destroy(handwriting);
            }
        }
    }
}
