using UnityEngine;

namespace Leftovers
{
    [DefaultExecutionOrder(10)]
    public class MouseFoodInteractor : MonoBehaviour
    {
        public Camera interactionCamera;
        public bool useCenterAim;
        Vector3 Pointer
        {
            get
            {
                if (useCenterAim) return interactionCamera.pixelRect.center;
                return Input.mousePosition;
            }
        }
        public MouseDoorInteractor doorInteractor;
        public Microwave microwave;
        public Transform foodRest;
        public float reach = 40f;

        public MicrowaveFood Held { get; private set; }

        public int InteractionFrame { get; private set; } = -1;
        Collider[] heldColliders;
        bool[] colliderStates;
        ProductInteractor ingredients;
        KitchenNoise kitchenNoise;
        Collider servingTable;

        void Start()
        {
            ingredients = GetComponent<ProductInteractor>();
            kitchenNoise = FindObjectOfType<KitchenNoise>();
            GameObject table = GameObject.Find("Dining tabletop");
            if (table != null) servingTable = table.GetComponent<Collider>();
        }

        void LateUpdate()
        {
            if (Time.timeScale == 0f || Input.GetKeyDown(KeyCode.Escape))
            {
                ReleaseOnPause();
                return;
            }

            if (Held != null)
            {
                if (Input.GetKeyDown(KeyCode.E))
                {
                    InteractionFrame = Time.frameCount;
                    Release(true);
                }
                return;
            }

            if (!Input.GetKeyDown(KeyCode.E) || !HandsFreeForPickup)
            {
                return;
            }

            PickUpTargetedFood();
        }

        bool HandsFreeForPickup => (doorInteractor == null || doorInteractor.Held == null) &&
            (ingredients == null || !ingredients.IsCarryingIngredient);

        bool TryGetAimHit(out RaycastHit hit)
        {
            Physics.SyncTransforms();
            Ray ray = interactionCamera.ScreenPointToRay(Pointer);
            return Physics.Raycast(ray, out hit, reach, ~0, QueryTriggerInteraction.Ignore);
        }

        MicrowaveFood TargetedFood()
        {
            if (!TryGetAimHit(out RaycastHit hit)) return null;
            MicrowaveFood food = hit.collider.GetComponentInParent<MicrowaveFood>();
            return food != null && food.isActiveAndEnabled ? food : null;
        }

        internal string SandwichPrompt()
        {
            if (!isActiveAndEnabled || Time.timeScale == 0f || interactionCamera == null) return null;
            if (Held != null)
            {
                if (!TryGetAimHit(out RaycastHit hit)) return null;
                if (hit.collider == servingTable) return "Put sandwich on table";
                return microwave != null && microwave.CanPutFood(Held) && microwave.IsInteriorHit(hit)
                    ? "Put sandwich in microwave" : null;
            }

            if (!HandsFreeForPickup) return null;
            MicrowaveFood target = TargetedFood();
            if (target == null) return null;
            if (microwave != null && microwave.food == target)
                return microwave.CanTakeFood(target) ? "Take sandwich out" : null;
            return "Pick up sandwich";
        }

        void PickUpTargetedFood()
        {
            MicrowaveFood food = TargetedFood();
            if (food == null) return;
            if (microwave != null && microwave.food == food && !microwave.TakeFood(food))
            {
                return;
            }

            food.transform.SetParent(null, true);
            Held = food;
            Held.Hold();
            InteractionFrame = Time.frameCount;
            heldColliders = Held.GetComponentsInChildren<Collider>();
            colliderStates = new bool[heldColliders.Length];
            for (int i = 0; i < heldColliders.Length; i++)
            {
                colliderStates[i] = heldColliders[i].enabled;
                heldColliders[i].enabled = false;
            }
            Transform hand = interactionCamera.transform;
            if (ingredients != null && ingredients.HoldPoint != null) hand = ingredients.HoldPoint;
            Held.transform.SetParent(hand, true);
            Held.transform.localPosition = Vector3.zero;
            Held.transform.localRotation = Quaternion.identity;
        }

        void Release(bool place)
        {
            if (Held == null)
            {
                return;
            }

            RaycastHit hit = new RaycastHit();
            bool hitSurface = place && TryGetAimHit(out hit);
            bool overMicrowave = hitSurface && microwave != null && hit.collider.transform.IsChildOf(microwave.transform);

            if (overMicrowave)
            {
                if (!microwave.IsInteriorHit(hit) || !microwave.PutFood(Held)) return;
                RestoreHeldColliders();
                Held = null;
                return;
            }

            Held.transform.SetParent(null, true);
            RestoreHeldColliders();
            if (hitSurface && hit.collider == servingTable)
            {
                Held.Place();
                Held.transform.rotation = Quaternion.identity;
                Bounds surface = servingTable.bounds;
                Held.transform.position = new Vector3(surface.center.x, surface.max.y, surface.center.z);
                Physics.SyncTransforms();
                float bottom = float.MaxValue;
                foreach (Collider part in heldColliders)
                {
                    if (part.enabled && !part.isTrigger)
                        bottom = Mathf.Min(bottom, part.bounds.min.y);
                }
                if (bottom < float.MaxValue)
                    Held.transform.position += Vector3.up * (surface.max.y - bottom + .003f);
                MicrowaveFood served = Held;
                Held = null;
                Physics.SyncTransforms();
                if (served.ServingPlate != null) served.ServingPlate.PlateSupply?.PlayPlacement(served.ServingPlate);
                KitchenGameResult result = FindObjectOfType<KitchenGameResult>();
                if (result != null) result.ServeFood(served);
                return;
            }
            Held.Drop();
            if (place && kitchenNoise != null)
            {
                kitchenNoise.AddItemDropNoise();
            }
            Held = null;
        }

        void RestoreHeldColliders()
        {
            for (int i = 0; i < heldColliders.Length; i++)
            {
                if (heldColliders[i] != null) heldColliders[i].enabled = colliderStates[i];
            }
        }

        void OnDisable()
        {
            Release(false);
        }

        void OnApplicationFocus(bool focused)
        {
            if (!focused) ReleaseOnPause();
        }

        void ReleaseOnPause()
        {
            if (Held != null && Held.ServingPlate == null) Release(false);
        }
    }
}
