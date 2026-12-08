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
        [SerializeField] ProductInteractable[] rackPlates;

        enum Step { Bread, Cheese, Fillings, Finished }

        const float plateWidthMultiplier = 1.4f;
        const string tomatoSliceName = "Tomato slice";

        static readonly Vector2[] cutPositions =
        {
            new Vector2(-1.00f, -0.55f), new Vector2(0.05f, -0.68f), new Vector2(1.09f, -0.40f),
            new Vector2(-1.10f, 0.54f), new Vector2(-0.02f, 0.43f), new Vector2(0.99f, 0.68f)
        };
        Transform bottomBread;
        Transform cheese;
        Transform firstSlice;
        Transform ketchup;
        ProductInteractable knife;
        MicrowaveFood food;
        Step step;
        int slicesPlaced;
        float layerTop;
        readonly List<MeshRenderer> stackLayers = new List<MeshRenderer>();
        Renderer topSlice;
        BoxCollider stackCollider;
        bool ready;
        bool cut;

        public bool IsFinished { get { return step == Step.Finished; } }
        public bool IsPreparing { get { return ready && !IsFinished && isActiveAndEnabled; } }

        void Awake()
        {
            ResizeRackPlates();
            Mesh model = knifeMesh;
            if (model == null) model = Resources.Load<Mesh>("KitchenKnife");
            Material palette = finishedSandwich.Find("Bottom toast").GetComponent<Renderer>().sharedMaterial;
            knife = MakePiece("Kitchen knife", model, palette, Vector3.one * 2.1f, knifeSpawnPoint.position);
            knife.transform.rotation = knifeSpawnPoint.rotation;
        }

        void ResizeRackPlates()
        {
            if (rackPlates == null) return;

            foreach (ProductInteractable plate in rackPlates)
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
            if (kitchenHud == null) return;
            kitchenHud.IngredientsDelivered += BeginAssembly;
            if (kitchenHud.RoundCompleted) BeginAssembly();
        }

        void OnDisable()
        {
            if (kitchenHud != null) kitchenHud.IngredientsDelivered -= BeginAssembly;
        }

        void BeginAssembly()
        {
            if (ready) return;
            Vector3 position = layerSlots[0].position + transform.forward * 0.23f;
            position = TablePoint(position);
            finishedSandwich.SetParent(null, true);
            finishedSandwich.SetPositionAndRotation(position, layerSlots[0].rotation);
            food = finishedSandwich.GetComponent<MicrowaveFood>();
            food.enabled = false;
            bottomBread = HideLayer("Bottom toast");
            cheese = HideLayer("Cheese");
            firstSlice = HideLayer("First slice");
            HideLayer("Second slice");
            ketchup = HideLayer("Ketchup");
            finishedSandwich.gameObject.SetActive(true);
            MountDeliveredPlate();
            RestKnife();
            stackCollider = finishedSandwich.Find("Sandwich solid collider").GetComponent<BoxCollider>();
            stackCollider.enabled = false;
            ready = true;
            if (todoList != null) todoList.TrackAssembly(this);
        }

        void MountDeliveredPlate()
        {
            Transform plateSlot = finishedSandwich.Find("Downloaded ceramic plate");
            float slotWidth = plateSlot.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
            Transform plateSurface = plateSlot;

            foreach (ProductInteractable plate in rackPlates)
            {
                if (!plate.IsOnTable(assemblyTable))
                {
                    plate.enabled = false;
                    continue;
                }

                Vector3 plateScale = plate.transform.lossyScale;
                Vector3 plateSize = Vector3.Scale(plate.GetComponent<MeshFilter>().sharedMesh.bounds.size, plateScale);
                float sandwichScale = plateSize.x / (slotWidth * plateWidthMultiplier);
                finishedSandwich.localScale = Vector3.one * sandwichScale;
                plate.AttachToLayer(plateSlot);
                plateSurface = plate.transform;
                plateSlot.GetComponent<Renderer>().enabled = false;

                BoxCollider plateCollider = finishedSandwich.GetComponent<BoxCollider>();
                Vector3 colliderSize = plateCollider.size;
                colliderSize.x = plateSize.x / sandwichScale;
                colliderSize.z = plateSize.z / sandwichScale;
                plateCollider.size = colliderSize;
            }

            layerTop = GetPlateCenterHeight(plateSurface);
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
            piece.transform.rotation = finishedSandwich.rotation;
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

        public string ActionPrompt(ProductInteractable held, RaycastHit hit, Ray aim)
        {
            if (held == null) return null;
            if (held.DisplayName == tomatoSliceName && CanReceiveSlices())
            {
                Vector3 point;
                if (IsPlateSurface(hit.collider) && TryGetSlicePoint(aim, out point)) return "[E] Place on sandwich";
                return null;
            }
            if (!IsPreparing) return null;
            if (IsKnife(held))
            {
                if (!cut && AimedTomato(hit) != null) return "[E] Slice tomato";
                return null;
            }
            if (!AimsAtPlate(hit)) return null;
            if (!FitsNextLayer(held)) return Hint();
            if (held.DisplayName == "Ketchup") return "[E] Add ketchup";
            return "[E] Place on sandwich";
        }

        ProductInteractable AimedTomato(RaycastHit hit)
        {
            if (hit.collider == null) return null;
            ProductInteractable tomato = hit.collider.GetComponentInParent<ProductInteractable>();
            if (tomato == null || tomato.DisplayName != "Tomato" || tomato.IsHeld) return null;
            if (tomato.IsOnTable(assemblyTable)) return tomato;

            Bounds bounds = tomato.GetComponent<Renderer>().bounds;
            Vector3 surfacePoint;
            if (AssemblyTable.TryGetSurfacePoint(assemblySurface, bounds.center, out surfacePoint) &&
                Mathf.Abs(bounds.min.y - surfacePoint.y) < 0.02f)
            {
                return tomato;
            }

            return null;
        }

        bool FitsNextLayer(ProductInteractable product)
        {
            switch (step)
            {
                case Step.Bread:
                    return product.DisplayName == "Toast";
                case Step.Cheese:
                    return product.DisplayName == "Cheese";
                case Step.Fillings:
                    return product.DisplayName == "Ketchup";
                default:
                    return false;
            }
        }

        void SliceTomato(ProductInteractable tomato)
        {
            Vector3 center = tomato.GetTargetPoint();
            center.y = finishedSandwich.position.y;
            tomato.UseForRecipe();
            Mesh mesh = firstSlice.GetComponent<MeshFilter>().sharedMesh;
            float diameter = mesh.bounds.size.x * firstSlice.lossyScale.x;
            RestKnife();
            center = FindCutCenter(center, diameter);
            for (int i = 0; i < cutPositions.Length; i++)
            {
                Vector2 offset = cutPositions[i] * diameter;
                Vector3 position = center + new Vector3(offset.x, 0f, offset.y);
                ProductInteractable slice = LooseLayer(firstSlice, tomatoSliceName, position);
                slice.transform.Rotate(Vector3.up, i * 41f);
                slice.DropContact += OnSliceDropContact;
            }
            cut = true;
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

            Bounds occupied = finishedSandwich.GetComponent<BoxCollider>().bounds;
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

        bool CanReceiveSlices()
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
                !CanReceiveSlices()) return;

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
            if (topSlice == null || sliceTop >= topSlice.bounds.max.y) topSlice = model;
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

        void AddKetchup(ProductInteractable bottle)
        {
            ketchup.gameObject.SetActive(true);
            float originalHeight = ketchup.localPosition.y;
            MeshRenderer sauce = ketchup.GetComponent<MeshRenderer>();
            float supportHeight = layerTop;
            if (topSlice != null)
            {
                Bounds support = topSlice.bounds;
                Bounds sauceBounds = sauce.bounds;
                float fit = Mathf.Min(1f, Mathf.Min(support.size.x / sauceBounds.size.x, support.size.z / sauceBounds.size.z));
                ketchup.localScale *= fit;
                Vector3 offset = support.center - sauce.bounds.center;
                offset.y = 0f;
                ketchup.position += offset;
                supportHeight = support.max.y;
            }
            RestOnStack(sauce, supportHeight);
            food.steamOrigin.y += ketchup.localPosition.y - originalHeight;
            Vector3 bottleRest = finishedSandwich.position + transform.right * 0.4f - transform.forward * 0.16f;
            bottle.PutOnCounter(TablePoint(bottleRest), finishedSandwich.rotation);
            step = Step.Finished;
            food.enabled = true;
            food.Place();
            if (todoList != null)
            {
                todoList.TrackSandwich(food);
                todoList.CompleteTask(SandwichTask.Assemble);
            }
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

            if (held.DisplayName == tomatoSliceName && CanReceiveSlices())
            {
                Vector3 point;
                if (!IsPlateSurface(hit.collider) || !TryGetSlicePoint(aim, out point)) return false;
                PlaceSlice(held, point);
                release = true;
                return true;
            }

            if (!IsPreparing) return false;
            if (IsKnife(held))
            {
                if (cut) return false;

                ProductInteractable tomato = AimedTomato(hit);
                if (tomato != null)
                {
                    SliceTomato(tomato);
                    release = true;
                    return true;
                }

                return false;
            }
            if (!AimsAtPlate(hit)) return false;
            if (!FitsNextLayer(held)) return true;
            release = true;
            if (step == Step.Bread)
            {
                PlaceLayer(held, bottomBread);
                food.bread = held.GetComponent<Renderer>();
                step = Step.Cheese;
            }
            else if (step == Step.Cheese)
            {
                PlaceLayer(held, cheese);
                food.cheeseMesh = held.GetComponent<MeshFilter>();
                step = Step.Fillings;
            }
            else if (step == Step.Fillings)
            {
                AddKetchup(held);
            }
            return true;
        }

        public string Hint()
        {
            if (!cut && knife.IsHeld) return "Aim at the tomato and press E";
            switch (step)
            {
                case Step.Bread: return "Place the toast on the plate";
                case Step.Cheese: return "Put the cheese on the toast";
                case Step.Fillings:
                    if (!cut) return "Pick up the knife to cut the tomato";
                    if (slicesPlaced == 0) return "Add a tomato slice";
                    if (slicesPlaced < cutPositions.Length) return "Add more slices or finish with ketchup";
                    return "Add ketchup to finish";
                default: return "";
            }
        }
    }
}
