using System.Collections.Generic;
using UnityEngine;

namespace Leftovers
{
    public class SandwichAssembly : MonoBehaviour
    {
        [SerializeField] Transform[] layerSlots;
        [SerializeField] float assemblyReach = 3f;
        [SerializeField] AssemblyTable assemblyTable;
        [SerializeField] KitchenHud kitchenHud;
        [SerializeField] TodoListUI todoList;
        [SerializeField] Transform finishedSandwich;
        [SerializeField] Collider assemblySurface;
        [SerializeField] Mesh knifeMesh;
        [SerializeField] Transform knifeSpawnPoint;
        [SerializeField] KitchenPlateSupply plateSupply;

        enum Step { Bread, Cheese, Fillings, Finished }

        const float plateWidthMultiplier = 1.4f;
        internal const string TomatoSliceName = "Tomato slice";

        static readonly Vector2[] cutPositions =
        {
            new Vector2(-1.00f, -0.55f), new Vector2(0.05f, -0.68f), new Vector2(1.09f, -0.40f),
            new Vector2(-1.10f, 0.54f), new Vector2(-0.02f, 0.43f), new Vector2(0.99f, 0.68f)
        };
        Transform bottomBread;
        Transform cheese;
        Transform firstSlice;
        ProductInteractable knife;
        MicrowaveFood food;
        Step step;
        int slicesPlaced;
        float layerTop;
        readonly List<MeshRenderer> stackLayers = new List<MeshRenderer>();
        readonly List<KetchupCoating> ketchupCoatings = new List<KetchupCoating>();
        BoxCollider stackCollider;
        bool ready;
        bool cut;

        public bool IsFinished { get { return step == Step.Finished; } }
        public bool IsPreparing { get { return ready && !IsFinished && isActiveAndEnabled; } }

        void Awake()
        {
            ResizeRackPlates();
            finishedSandwich.SetParent(null, true);
            ReturnSandwichToTable();
            ProductInteractable rackPlate = plateSupply != null ? plateSupply.FindIntactPlate() : null;
            if (rackPlate != null) SizeSandwichForPlate(rackPlate);
            firstSlice = HideLayer("First slice");
            Mesh model = knifeMesh;
            if (model == null) model = Resources.Load<Mesh>("KitchenKnife");
            Material palette = finishedSandwich.Find("Bottom toast").GetComponent<Renderer>().sharedMaterial;
            knife = MakePiece("Kitchen knife", model, palette, Vector3.one * 2.1f, knifeSpawnPoint.position);
            knife.transform.rotation = knifeSpawnPoint.rotation;
        }

        void ResizeRackPlates()
        {
            if (plateSupply == null) return;

            foreach (ProductInteractable plate in plateSupply.Plates)
            {
                if (plate == null) continue;

                Transform plateTransform = plate.transform;
                Renderer plateRenderer = plate.GetComponent<Renderer>();
                float bottom = plateRenderer.bounds.min.y;
                Vector3 scale = plateTransform.localScale;
                scale.x *= plateWidthMultiplier;
                scale.z *= plateWidthMultiplier;
                plateTransform.localScale = scale;
                plateTransform.position += Vector3.up * (bottom - plateRenderer.bounds.min.y);
            }
        }

        void OnEnable()
        {
            if (food != null) food.DropContact += OnSandwichContact;
            if (kitchenHud == null) return;
            kitchenHud.IngredientsDelivered += OnIngredientsDelivered;
            if (kitchenHud.RoundCompleted) OnIngredientsDelivered();
        }

        void OnDisable()
        {
            if (kitchenHud != null) kitchenHud.IngredientsDelivered -= OnIngredientsDelivered;
            if (food != null) food.DropContact -= OnSandwichContact;
        }

        void OnIngredientsDelivered()
        {
            if (!ready)
            {
                BeginAssembly(null);
                if (!knife.IsHeld) RestKnife();
            }
            if (todoList != null) todoList.TrackAssembly(this, kitchenHud.GetComponent<ProductInteractor>());
        }

        void BeginAssembly(ProductInteractable chosenPlate)
        {
            if (chosenPlate != null) finishedSandwich.position = TablePoint(chosenPlate.transform.position);
            food = finishedSandwich.GetComponent<MicrowaveFood>();
            food.DropContact += OnSandwichContact;
            food.enabled = false;
            bottomBread = HideLayer("Bottom toast");
            cheese = HideLayer("Cheese");
            HideLayer("Second slice");
            HideLayer("Ketchup");
            finishedSandwich.gameObject.SetActive(true);
            MountDeliveredPlate(chosenPlate);
            assemblyTable.ServingPlate = finishedSandwich.GetComponent<BoxCollider>();
            stackCollider = finishedSandwich.Find("Sandwich solid collider").GetComponent<BoxCollider>();
            stackCollider.enabled = false;
            ready = true;
        }

        void SizeSandwichForPlate(ProductInteractable plate)
        {
            Transform plateSlot = finishedSandwich.Find("Downloaded ceramic plate");
            float slotWidth = plateSlot.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
            Vector3 plateSize = Vector3.Scale(plate.GetComponent<MeshFilter>().sharedMesh.bounds.size,
                plate.transform.lossyScale);
            float sandwichScale = plateSize.x / (slotWidth * plateWidthMultiplier);
            finishedSandwich.localScale = Vector3.one * sandwichScale;

            BoxCollider plateCollider = finishedSandwich.GetComponent<BoxCollider>();
            Vector3 colliderSize = plateCollider.size;
            colliderSize.x = plateSize.x / sandwichScale;
            colliderSize.z = plateSize.z / sandwichScale;
            plateCollider.size = colliderSize;
        }

        void MountDeliveredPlate(ProductInteractable chosenPlate)
        {
            Transform plateSlot = finishedSandwich.Find("Downloaded ceramic plate");
            Transform plateSurface = plateSlot;

            foreach (ProductInteractable plate in plateSupply.Plates)
            {
                if (!plate.gameObject.activeSelf) continue;
                if (chosenPlate != null ? plate != chosenPlate : !plate.IsOnTable(assemblyTable))
                {
                    plate.enabled = false;
                    continue;
                }

                SizeSandwichForPlate(plate);
                food.ServingPlate = plate;
                plate.AttachToLayer(plateSlot);
                plateSurface = plate.transform;
                plateSlot.GetComponent<Renderer>().enabled = false;
            }

            layerTop = GetPlateCenterHeight(plateSurface);
        }

        void OnSandwichContact(Collision collision)
        {
            ProductInteractable broken = food.ServingPlate;
            if (broken == null || !plateSupply.TryBreak(broken, collision)) return;
            food.ServingPlate = plateSupply.FindIntactPlate();
            if (food.ServingPlate == null) return;

            food.Place();
            ReturnSandwichToTable();
            food.ServingPlate.AttachToLayer(broken.transform.parent);
        }

        void ReturnSandwichToTable()
        {
            Vector3 position = layerSlots[0].position + transform.forward * 0.23f;
            finishedSandwich.SetPositionAndRotation(TablePoint(position), layerSlots[0].rotation);
        }

        float GetPlateCenterHeight(Transform plate)
        {
            MeshCollider surface = plate.gameObject.AddComponent<MeshCollider>();
            surface.sharedMesh = plate.GetComponent<MeshFilter>().sharedMesh;
            Physics.SyncTransforms();
            Vector3 surfacePoint;
            bool foundSurface = AssemblyTable.TryGetSurfacePoint(surface, plate.position, out surfacePoint);
            surface.enabled = false;
            Destroy(surface);
            if (foundSurface) return surfacePoint.y;

            return plate.GetComponent<Renderer>().bounds.min.y;
        }

        Transform HideLayer(string layerName)
        {
            Transform layer = finishedSandwich.Find(layerName);
            layer.gameObject.SetActive(false);
            return layer;
        }

        internal bool IsRackPlate(ProductInteractable product)
        {
            return product != null && plateSupply != null && System.Array.IndexOf(plateSupply.Plates, product) >= 0;
        }

        internal bool IsKnife(ProductInteractable product)
        {
            return product != null && product == knife;
        }

        internal void RestKnife()
        {
            Vector3 position = layerSlots[0].position + transform.right * 0.85f + transform.forward * 0.19f;
            knife.PutOnCounter(TablePoint(position), layerSlots[0].rotation);
        }

        Vector3 TablePoint(Vector3 position)
        {
            position.y = assemblySurface.bounds.max.y;
            Vector3 surfacePoint;
            AssemblyTable.TryGetSurfacePoint(assemblySurface, position, out surfacePoint);
            return surfacePoint;
        }

        ProductInteractable LooseLayer(Transform layer, string pieceName, Vector3 position)
        {
            return MakePiece(pieceName, layer.GetComponent<MeshFilter>().sharedMesh,
                layer.GetComponent<Renderer>().sharedMaterial, layer.lossyScale, TablePoint(position));
        }

        ProductInteractable MakePiece(string pieceName, Mesh mesh, Material material, Vector3 scale, Vector3 position)
        {
            GameObject piece = new GameObject(pieceName);
            piece.transform.rotation = layerSlots[0].rotation;
            piece.transform.localScale = scale;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterial = material;
            BoxCollider collider = piece.AddComponent<BoxCollider>();
            collider.center = mesh.bounds.center;
            collider.size = mesh.bounds.size;
            piece.transform.position = position - Vector3.up * mesh.bounds.min.y * scale.y;
            ProductInteractable product = piece.AddComponent<ProductInteractable>();
            product.NamePiece(pieceName);
            return product;
        }

        public bool IsInRange(Vector3 position)
        {
            position.y = transform.position.y;
            return Vector3.Distance(position, transform.position) <= assemblyReach;
        }

        bool AimsAtPlate(RaycastHit hit)
        {
            if (hit.transform == null) return false;
            if (IsPlateSurface(hit.collider)) return true;
            if (hit.collider != assemblySurface) return false;
            Vector3 offset = hit.point - finishedSandwich.position;
            offset.y = 0f;
            float plateRadius = 0.16f * plateWidthMultiplier;
            return offset.sqrMagnitude < plateRadius * plateRadius;
        }

        internal bool IsPlateSurface(Collider surface)
        {
            return surface != null && surface.transform.IsChildOf(finishedSandwich);
        }

        bool CanApplyKetchup(ProductInteractable held, RaycastHit hit)
        {
            return held.DisplayName == "Ketchup" && CanAddToppings() && AimsAtPlate(hit);
        }

        public string ActionPrompt(ProductInteractable held, RaycastHit hit, Ray aim)
        {
            if (held == null) return null;
            if (PlateForEarlyToast(held, hit) != null) return "[E] Place toast on plate";
            if (CanApplyKetchup(held, hit)) return "[E] Add ketchup";
            if (held.DisplayName == TomatoSliceName && CanAddToppings())
            {
                Vector3 point;
                if (IsPlateSurface(hit.collider) && TryGetSlicePoint(aim, out point)) return "[E] Place on sandwich";
                return null;
            }
            if (IsKnife(held))
            {
                if (AimedTomato(hit) != null) return "[E] Slice tomato";
                return null;
            }
            if (!IsPreparing) return null;
            if (!AimsAtPlate(hit)) return null;
            if (!FitsNextLayer(held)) return Instruction(held).action;
            return "[E] Place on sandwich";
        }

        ProductInteractable AimedTomato(RaycastHit hit)
        {
            if (!isActiveAndEnabled || cut || hit.collider == null) return null;
            ProductInteractable tomato = hit.collider.GetComponentInParent<ProductInteractable>();
            if (tomato == null || tomato.DisplayName != "Tomato" || tomato.IsHeld) return null;
            return IsRestingOnTable(tomato) ? tomato : null;
        }

        ProductInteractable PlateForEarlyToast(ProductInteractable held, RaycastHit hit)
        {
            if (!isActiveAndEnabled || ready || held.DisplayName != "Toast" ||
                hit.collider == null) return null;
            ProductInteractable plate = hit.collider.GetComponentInParent<ProductInteractable>();
            return IsRackPlate(plate) && !plate.IsHeld && IsRestingOnTable(plate) ? plate : null;
        }

        bool IsRestingOnTable(ProductInteractable product)
        {
            if (product.IsOnTable(assemblyTable)) return true;
            Bounds bounds = product.GetComponent<Renderer>().bounds;
            Vector3 surfacePoint;
            return AssemblyTable.TryGetSurfacePoint(assemblySurface, bounds.center, out surfacePoint) &&
                Mathf.Abs(bounds.min.y - surfacePoint.y) < 0.02f;
        }

        bool FitsNextLayer(ProductInteractable product)
        {
            switch (step)
            {
                case Step.Bread:
                    return product.DisplayName == "Toast";
                case Step.Cheese:
                    return product.DisplayName == "Cheese";
                default:
                    return false;
            }
        }

        void SliceTomato(ProductInteractable tomato)
        {
            Vector3 center = tomato.GetTargetPoint();
            tomato.UseForRecipe();
            Mesh mesh = firstSlice.GetComponent<MeshFilter>().sharedMesh;
            float diameter = mesh.bounds.size.x * firstSlice.lossyScale.x;
            RestKnife();
            center = FindCutCenter(center, diameter);
            for (int i = 0; i < cutPositions.Length; i++)
            {
                Vector2 offset = cutPositions[i] * diameter;
                Vector3 position = center + new Vector3(offset.x, 0f, offset.y);
                ProductInteractable slice = LooseLayer(firstSlice, TomatoSliceName, position);
                slice.transform.Rotate(Vector3.up, i * 41f);
                slice.DropContact += OnSliceDropContact;
            }
            cut = true;
            if (kitchenHud != null)
            {
                kitchenHud.NotifyRequestedProductPlaced(tomato);
                kitchenHud.NotifyRequestedProductPlaced(knife);
            }
        }

        Vector3 FindCutCenter(Vector3 center, float diameter)
        {
            float halfWidth = diameter * 1.85f;
            float halfDepth = diameter * 1.45f;
            Bounds table = assemblySurface.bounds;
            float left = table.min.x + halfWidth;
            float right = table.max.x - halfWidth;
            center.x = Mathf.Clamp(center.x, left, right);
            center.z = Mathf.Clamp(center.z, table.min.z + halfDepth, table.max.z - halfDepth);

            BoxCollider plate = finishedSandwich.GetComponent<BoxCollider>();
            // Reserve the plate's spot even while ingredient gathering keeps its collider inactive.
            Bounds occupied = ready ? plate.bounds : new Bounds(finishedSandwich.TransformPoint(plate.center),
                Vector3.Scale(plate.size, finishedSandwich.lossyScale));
            occupied.Encapsulate(knife.GetComponent<Renderer>().bounds);
            if (center.x + halfWidth > occupied.min.x && center.x - halfWidth < occupied.max.x &&
                center.z + halfDepth > occupied.min.z && center.z - halfDepth < occupied.max.z)
            {
                if (center.x < finishedSandwich.position.x)
                {
                    center.x = Mathf.Max(left, occupied.min.x - halfWidth);
                }
                else
                {
                    center.x = Mathf.Min(right, occupied.max.x + halfWidth);
                }
            }

            return center;
        }

        bool CanAddToppings()
        {
            if (!ready || !isActiveAndEnabled) return false;
            if (step == Step.Fillings) return true;
            if (step != Step.Finished || food.IsCooked || food.IsHeld || finishedSandwich.parent != null) return false;

            Vector3 tablePoint;
            return AssemblyTable.TryGetSurfacePoint(assemblySurface, finishedSandwich.position, out tablePoint) &&
                Mathf.Abs(finishedSandwich.position.y - tablePoint.y) < 0.02f;
        }

        bool TryGetSlicePoint(Ray aim, out Vector3 point)
        {
            point = Vector3.zero;
            float closest = float.PositiveInfinity;
            foreach (MeshRenderer layer in stackLayers)
            {
                float distance;
                if (layer.bounds.IntersectRay(aim, out distance) && distance < closest)
                {
                    closest = distance;
                }
            }

            if (float.IsPositiveInfinity(closest)) return false;
            point = aim.GetPoint(closest);
            return true;
        }

        void OnSliceDropContact(ProductInteractable slice, Collision collision)
        {
            if (slice.IsHeld || slice.IsOnTable(assemblyTable) || !IsPlateSurface(collision.collider) ||
                !CanAddToppings()) return;

            Vector3 center = slice.GetComponent<MeshRenderer>().bounds.center;
            Ray down = new Ray(new Vector3(center.x, stackCollider.bounds.max.y + 0.1f, center.z), Vector3.down);
            Vector3 point;
            if (!TryGetSlicePoint(down, out point)) return;

            for (int i = 0; i < collision.contactCount; i++)
            {
                if (collision.GetContact(i).normal.y > 0.5f)
                {
                    PlaceSlice(slice, point);
                    return;
                }
            }
        }

        void PlaceSlice(ProductInteractable slice, Vector3 point)
        {
            slice.DropContact -= OnSliceDropContact;
            slice.AttachToLayer(finishedSandwich);
            slice.transform.position = point;
            MeshRenderer model = slice.GetComponent<MeshRenderer>();

            float previousTop = stackCollider.bounds.max.y;
            float sliceTop = RestOnStack(model, SliceSupportHeight(model.bounds));
            if (IsFinished && sliceTop > previousTop)
            {
                food.steamOrigin.y += (sliceTop - previousTop) / finishedSandwich.lossyScale.y;
            }
            slicesPlaced++;
        }

        float SliceSupportHeight(Bounds slice)
        {
            float height = food.bread.bounds.max.y;
            foreach (MeshRenderer layer in stackLayers)
            {
                Bounds bounds = layer.bounds;
                Vector3 closest = bounds.ClosestPoint(slice.center);
                float offsetX = (closest.x - slice.center.x) / slice.extents.x;
                float offsetZ = (closest.z - slice.center.z) / slice.extents.z;
                if (offsetX * offsetX + offsetZ * offsetZ < 1f)
                {
                    height = Mathf.Max(height, bounds.max.y);
                }
            }
            return height;
        }

        void ApplyKetchup(Vector3 aimPoint)
        {
            // A new tomato slice starts with a clean surface, even after earlier squeezes.
            while (ketchupCoatings.Count < stackLayers.Count)
            {
                MeshRenderer layer = stackLayers[ketchupCoatings.Count];
                ketchupCoatings.Add(new KetchupCoating(layer, finishedSandwich));
            }

            Vector3 localAim = finishedSandwich.InverseTransformPoint(aimPoint);
            Vector2 aim = new Vector2(localAim.x, localAim.z);
            Vector2 center = aim;
            float closest = float.PositiveInfinity;
            foreach (KetchupCoating coating in ketchupCoatings)
                coating.FindNearestDryPoint(aim, ref closest, ref center);

            if (float.IsPositiveInfinity(closest)) return;
            float radius = food.bread.bounds.size.x * 0.17f / finishedSandwich.lossyScale.x;
            foreach (KetchupCoating coating in ketchupCoatings) coating.Paint(center, radius);
        }

        void OnDestroy()
        {
            foreach (KetchupCoating coating in ketchupCoatings) coating.Dispose();
        }

        void FinishSandwich()
        {
            const float steamClearance = 0.012f;
            food.steamOrigin.y = finishedSandwich.InverseTransformPoint(stackCollider.bounds.max).y + steamClearance;
            step = Step.Finished;
            food.enabled = true;
            food.Place();
            if (todoList != null)
            {
                todoList.TrackSandwich(food);
                todoList.CompleteTask(SandwichTask.Assemble);
            }
        }

        void PlaceBread(ProductInteractable toast)
        {
            PlaceLayer(toast, bottomBread);
            food.bread = toast.GetComponent<Renderer>();
            step = Step.Cheese;
        }

        void PlaceLayer(ProductInteractable held, Transform layer)
        {
            layer.GetComponent<Renderer>().enabled = false;
            held.AttachToLayer(layer);
            layer.gameObject.SetActive(true);
            layerTop = RestOnStack(held.GetComponent<MeshRenderer>(), layerTop);
        }

        float RestOnStack(MeshRenderer item, float height)
        {
            item.transform.position += Vector3.up * (height - item.bounds.min.y);
            Mesh mesh = item.GetComponent<MeshFilter>().sharedMesh;
            Matrix4x4 toCollider = stackCollider.transform.worldToLocalMatrix * item.localToWorldMatrix;
            Bounds itemBounds = GeometryUtility.CalculateBounds(mesh.vertices, toCollider);
            if (step != Step.Bread)
            {
                itemBounds.Encapsulate(new Bounds(stackCollider.center, stackCollider.size));
            }
            stackCollider.center = itemBounds.center;
            stackCollider.size = itemBounds.size;
            stackCollider.enabled = true;
            stackLayers.Add(item);
            return item.bounds.max.y;
        }

        public bool TryUse(ProductInteractable held, RaycastHit hit, Ray aim, out bool release)
        {
            release = false;
            if (held == null || !held.IsHeld) return false;

            if (CanApplyKetchup(held, hit))
            {
                ApplyKetchup(hit.point);
                if (!IsFinished) FinishSandwich();
                if (kitchenHud != null) kitchenHud.NotifyRequestedProductPlaced(held);
                return true;
            }

            if (held.DisplayName == TomatoSliceName && CanAddToppings())
            {
                Vector3 point;
                if (!IsPlateSurface(hit.collider) || !TryGetSlicePoint(aim, out point)) return false;
                PlaceSlice(held, point);
                release = true;
                return true;
            }

            if (IsKnife(held))
            {
                ProductInteractable tomato = AimedTomato(hit);
                if (tomato != null)
                {
                    SliceTomato(tomato);
                    release = true;
                    return true;
                }

                return false;
            }

            ProductInteractable plate = PlateForEarlyToast(held, hit);
            if (plate != null) BeginAssembly(plate);
            else if (!IsPreparing || !AimsAtPlate(hit)) return false;
            if (!FitsNextLayer(held)) return true;
            release = true;
            if (step == Step.Bread)
            {
                PlaceBread(held);
            }
            else if (step == Step.Cheese)
            {
                PlaceLayer(held, cheese);
                food.cheeseMesh = held.GetComponent<MeshFilter>();
                step = Step.Fillings;
            }
            if (kitchenHud != null)
            {
                if (plate != null) kitchenHud.NotifyRequestedProductPlaced(plate);
                kitchenHud.NotifyRequestedProductPlaced(held);
            }
            return true;
        }

        public (string action, string detail) Instruction(ProductInteractable held)
        {
            const string pickup = "Aim at the item and press E.";
            if (!cut && IsKnife(held))
                return ("Cut the tomato", "Aim at the tomato and press E.");

            string item = held != null && !held.IsExtraFood ? held.DisplayName : null;
            if (step == Step.Bread && item == "Toast")
                return ("Place the toast on the plate", "Aim at the plate and press E.");
            if (step == Step.Cheese && item == "Cheese")
                return ("Place the cheese on the toast", "Aim at the toast and press E.");
            if (step == Step.Fillings && item == TomatoSliceName)
                return ("Place the slice on the sandwich", "Aim at the sandwich and press E.");
            if (step == Step.Fillings && item == "Ketchup")
                return ("Aim the ketchup at the sandwich", slicesPlaced == 0
                    ? "Press E to finish without tomato."
                    : "Press E to add ketchup and finish.");

            string next;
            string detail = pickup;
            switch (step)
            {
                case Step.Bread:
                    next = "Pick up the toast";
                    break;
                case Step.Cheese:
                    next = "Pick up the cheese";
                    break;
                case Step.Fillings:
                    if (!cut)
                        next = "Pick up the knife";
                    else if (slicesPlaced == 0)
                        next = "Pick up a tomato slice";
                    else
                    {
                        next = "Pick up the ketchup";
                        if (slicesPlaced < cutPositions.Length)
                            detail = "You can add more tomato slices first.";
                    }
                    break;
                default:
                    return ("", "");
            }

            if (held != null)
                return ("Put the item down", next);
            return (next, detail);
        }
    }
}
