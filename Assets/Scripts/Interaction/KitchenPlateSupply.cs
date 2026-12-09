using System.Collections.Generic;
using UnityEngine;

namespace Leftovers
{
    public sealed class KitchenPlateSupply : MonoBehaviour
    {
        [SerializeField] ProductInteractable[] rackPlates;
        [SerializeField, Min(0f)] float minBreakSpeed = 3.5f;
        [SerializeField] Mesh brokenPlateMesh;
        KitchenNoise kitchenNoise;
        AudioSource plateAudio;
        AudioClip breakClip;
        AudioClip placeClip;

        readonly HashSet<ProductInteractable> pendingLandings = new HashSet<ProductInteractable>();

        internal ProductInteractable[] Plates => rackPlates;
        internal event System.Action OutOfPlates;

        void OnEnable()
        {
            kitchenNoise = FindObjectOfType<KitchenNoise>();
            EnsureRugSurface();
            if (!TryGetComponent(out plateAudio)) plateAudio = gameObject.AddComponent<AudioSource>();
            plateAudio.playOnAwake = false;
            plateAudio.spatialBlend = 0f;
            breakClip = Resources.Load<AudioClip>("Plate/plate-break");
            placeClip = Resources.Load<AudioClip>("Plate/plate-place");
            if (breakClip == null || placeClip == null) Debug.LogError("Missing plate audio in Resources/Plate.", this);

            foreach (ProductInteractable plate in rackPlates)
            {
                plate.PlateSupply = this;
                plate.DropContact += OnLoosePlateContact;
            }
        }

        static void EnsureRugSurface()
        {
            GameObject rug = GameObject.Find("Rug/Kitchen rug");
            if (rug == null || rug.TryGetComponent<Collider>(out _)) return;

            // Older kitchen scenes have a visible rug and stitching but only the boards stop a fall.
            Bounds bounds = rug.GetComponent<MeshFilter>().sharedMesh.bounds;
            foreach (Renderer part in rug.transform.parent.GetComponentsInChildren<Renderer>())
            {
                float top = rug.transform.InverseTransformPoint(part.bounds.max).y;
                if (top > bounds.max.y) bounds.Encapsulate(new Vector3(bounds.center.x, top, bounds.center.z));
            }
            BoxCollider surface = rug.AddComponent<BoxCollider>();
            surface.center = bounds.center;
            surface.size = bounds.size;
        }

        void OnDisable()
        {
            foreach (ProductInteractable plate in rackPlates)
            {
                if (plate == null) continue;
                plate.DropContact -= OnLoosePlateContact;
                plate.PlateSupply = null;
            }
            pendingLandings.Clear();
        }

        internal void WatchForLanding(ProductInteractable plate) => pendingLandings.Add(plate);

        internal void PlayPlacement(ProductInteractable plate, bool fromDrop = false)
        {
            bool pending = pendingLandings.Remove(plate);
            if ((!fromDrop || pending) && placeClip != null) plateAudio.PlayOneShot(placeClip);
        }

        void OnLoosePlateContact(ProductInteractable plate, Collision collision)
        {
            if (plate.isActiveAndEnabled && plate.TryGetComponent(out Rigidbody body) && !body.isKinematic)
                TryBreak(plate, collision);
        }

        internal bool TryBreak(ProductInteractable plate, Collision collision)
        {
            if (!plate.gameObject.activeSelf || collision.contactCount == 0) return false;
            bool landed = false;
            for (int i = 0; i < collision.contactCount; i++)
            {
                ContactPoint contact = collision.GetContact(i);
                if (contact.normal.y < 0.5f) continue;
                landed = true;
                if (Mathf.Abs(Vector3.Dot(collision.relativeVelocity, contact.normal)) < minBreakSpeed) continue;

                Vector3 position;
                if (!AssemblyTable.TryGetSurfacePoint(contact.otherCollider, plate.transform.position, out position))
                    position = contact.point;
                Quaternion yaw = Quaternion.Euler(0f, plate.transform.eulerAngles.y, 0f);
                GameObject shards = new GameObject("Broken plate");
                shards.transform.SetPositionAndRotation(position + contact.normal * .002f,
                    Quaternion.FromToRotation(Vector3.up, contact.normal) * yaw);
                shards.transform.localScale = plate.transform.lossyScale;
                shards.AddComponent<MeshFilter>().sharedMesh = brokenPlateMesh;
                shards.AddComponent<MeshRenderer>().sharedMaterials = plate.GetComponent<MeshRenderer>().sharedMaterials;
                plate.gameObject.SetActive(false);
                pendingLandings.Remove(plate);
                if (breakClip != null) plateAudio.PlayOneShot(breakClip);
                if (kitchenNoise != null) kitchenNoise.AddPlateBreakNoise();

                if (FindIntactPlate() == null) OutOfPlates?.Invoke();
                return true;
            }
            if (landed) PlayPlacement(plate, fromDrop: true);
            return false;
        }

        internal ProductInteractable FindIntactPlate()
        {
            foreach (ProductInteractable plate in rackPlates)
                if (plate.gameObject.activeSelf) return plate;
            return null;
        }
    }
}
