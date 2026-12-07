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

        enum Step { Bread, Cheese, Fillings, Finished }

        static readonly Vector2[] cutPositions =
        {
            new Vector2(-1.00f, -0.55f), new Vector2(0.05f, -0.68f), new Vector2(1.09f, -0.40f),
            new Vector2(-1.10f, 0.54f), new Vector2(-0.02f, 0.43f), new Vector2(0.99f, 0.68f)
        };
        Transform bottomBread;
        Transform cheese;
        Transform firstSlice;
        Transform secondSlice;
        Transform ketchup;
        ProductInteractable knife;
        MicrowaveFood food;
        Step step;
        int slicesPlaced;
        float sliceHeight;
        bool ready;
        bool cut;

        public bool IsFinished { get { return step == Step.Finished; } }
        public bool IsPreparing { get { return ready && !IsFinished && isActiveAndEnabled; } }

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
            position.y = assemblySurface.bounds.max.y;
            finishedSandwich.SetParent(null, true);
            finishedSandwich.SetPositionAndRotation(position, layerSlots[0].rotation);
            food = finishedSandwich.GetComponent<MicrowaveFood>();
            food.enabled = false;
            bottomBread = HideLayer("Bottom toast");
            cheese = HideLayer("Cheese");
            firstSlice = HideLayer("First slice");
            secondSlice = HideLayer("Second slice");
            ketchup = HideLayer("Ketchup");
            finishedSandwich.gameObject.SetActive(true);
            Mesh model = knifeMesh;
            if (model == null)
            {
                model = Resources.Load<Mesh>("KitchenKnife");
            }

            if (model != null)
            {
                Material palette = bottomBread.GetComponent<Renderer>().sharedMaterial;
                knife = MakePiece("Kitchen knife", model, palette, Vector3.one * 1.5f, KnifeRest());
            }

            sliceHeight = firstSlice.GetComponent<MeshFilter>().sharedMesh.bounds.size.y * firstSlice.localScale.y;
            ready = true;
        }

        Transform HideLayer(string layerName)
        {
            Transform layer = finishedSandwich.Find(layerName);
            layer.gameObject.SetActive(false);
            return layer;
        }

        Vector3 KnifeRest()
        {
            return finishedSandwich.position + transform.right * 0.4f + transform.forward * 0.16f;
        }

        ProductInteractable LooseLayer(Transform layer, string pieceName, Vector3 position)
        {
            return MakePiece(pieceName, layer.GetComponent<MeshFilter>().sharedMesh,
                layer.GetComponent<Renderer>().sharedMaterial, layer.lossyScale, position);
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
            if (hit.transform.IsChildOf(finishedSandwich)) return true;
            if (hit.collider != assemblySurface) return false;
            Vector3 offset = hit.point - finishedSandwich.position;
            offset.y = 0f;
            return offset.sqrMagnitude < 0.16f * 0.16f;
        }

        public string ActionPrompt(ProductInteractable held, RaycastHit hit)
        {
            if (!IsPreparing || held == null) return null;
            if (held == knife && !cut && AimedTomato(hit) != null) return "[E] Slice tomato";
            if (!AimsAtPlate(hit)) return null;
            if (!FitsNextLayer(held)) return Hint();
            if (held.DisplayName == "Ketchup") return "[E] Add ketchup";
            return "[E] Place on sandwich";
        }

        ProductInteractable AimedTomato(RaycastHit hit)
        {
            if (hit.collider == null) return null;
            ProductInteractable tomato = hit.collider.GetComponentInParent<ProductInteractable>();
            if (tomato == null || tomato.DisplayName != "Tomato" || !tomato.IsOnTable(assemblyTable)) return null;
            return tomato;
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
                    return product.DisplayName == "Tomato slice" || product.DisplayName == "Ketchup";
                default:
                    return false;
            }
        }

        void SliceTomato(ProductInteractable tomato)
        {
            Vector3 center = tomato.transform.position;
            center.y = finishedSandwich.position.y;
            tomato.UseForRecipe();
            Mesh mesh = firstSlice.GetComponent<MeshFilter>().sharedMesh;
            float diameter = mesh.bounds.size.x * firstSlice.lossyScale.x;
            Bounds counter = assemblySurface.bounds;
            center.x = Mathf.Clamp(center.x, counter.min.x + diameter * 1.65f, counter.max.x - diameter * 1.65f);
            center.z = Mathf.Clamp(center.z, counter.min.z + diameter * 1.2f, counter.max.z - diameter * 1.2f);
            for (int i = 0; i < cutPositions.Length; i++)
            {
                Vector2 offset = cutPositions[i] * diameter;
                Vector3 position = center + new Vector3(offset.x, 0f, offset.y);
                ProductInteractable slice = LooseLayer(firstSlice, "Tomato slice", position);
                slice.transform.Rotate(Vector3.up, i * 41f);
            }
            cut = true;
            knife.PutOnCounter(KnifeRest(), finishedSandwich.rotation);
        }

        void PlaceSlice(ProductInteractable slice)
        {
            Transform spot = firstSlice;
            if (slicesPlaced % 2 == 1) spot = secondSlice;
            slice.AttachToLayer(finishedSandwich);
            slice.transform.localScale = spot.localScale;
            int tier = slicesPlaced / 2;
            Quaternion turn = Quaternion.Euler(0f, tier * 63f, 0f);
            slice.transform.localRotation = turn * spot.localRotation;
            slice.transform.localPosition = turn * spot.localPosition + Vector3.up * (tier * sliceHeight);
            slicesPlaced++;
        }

        void AddKetchup(ProductInteractable bottle)
        {
            float fillingHeight = ((slicesPlaced + 1) / 2) * sliceHeight;
            float shift = firstSlice.localPosition.y + fillingHeight - ketchup.localPosition.y;
            ketchup.localPosition += Vector3.up * shift;
            food.steamOrigin += Vector3.up * shift;
            BoxCollider solid = finishedSandwich.Find("Sandwich solid collider").GetComponent<BoxCollider>();
            solid.size += Vector3.up * shift;
            solid.center += Vector3.up * (shift * 0.5f);
            ketchup.gameObject.SetActive(true);
            bottle.PutOnCounter(KnifeRest() - transform.forward * 0.32f, finishedSandwich.rotation);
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
        }

        public bool TryUse(ProductInteractable held, RaycastHit hit, out bool release)
        {
            release = false;
            if (!IsPreparing || held == null || !held.IsHeld) return false;
            if (held == knife && !cut)
            {
                ProductInteractable tomato = AimedTomato(hit);
                if (tomato != null)
                {
                    SliceTomato(tomato);
                    release = true;
                    return true;
                }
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
                step = Step.Fillings;
            }
            else if (step == Step.Fillings)
            {
                if (held.DisplayName == "Ketchup") AddKetchup(held);
                else PlaceSlice(held);
            }
            return true;
        }

        public string Hint()
        {
            switch (step)
            {
                case Step.Bread: return "Place toast on the plate.";
                case Step.Cheese: return "Place cheese on the toast.";
                case Step.Fillings:
                    if (!cut) return "Slice the tomato or add ketchup.";
                    if (slicesPlaced < cutPositions.Length) return "Add a slice or use ketchup to finish.";
                    return "Add ketchup to the sandwich.";
                default: return "";
            }
        }
    }
}
