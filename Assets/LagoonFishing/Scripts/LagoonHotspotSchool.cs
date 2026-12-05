using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace LagoonFishing
{
    internal sealed class LagoonHotspotSchool : IDisposable
    {
        private const int FishCount = 5;
        private const string LitShader = "Universal Render Pipeline/Lit";
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int LegacyColor = Shader.PropertyToID("_Color");
        private static readonly int Smoothness = Shader.PropertyToID("_Smoothness");

        // The school is a visual guide to the mix, independent of the actual catch roll.
        private static readonly int[] ShallowMix = { 0, 0, 0, 1, 0 };
        private static readonly int[] OffshoreMix = { 0, 1, 0, 2, 1 };
        private static readonly int[] DeepMix = { 1, 2, 0, 1, 2 };
        private static readonly int[] ReefMix = { 0, 1, 0, 0, 1 };
        private static readonly float[] ModelLengths = { 0.70f, 1.02f, 1.42f };
        private static readonly Color[] FishColors =
        {
            new Color(0.98f, 0.46f, 0.22f), // Coral
            new Color(0.29f, 0.89f, 0.61f), // Mint
            new Color(0.62f, 0.49f, 0.96f), // Violet
            new Color(0.99f, 0.76f, 0.21f), // Gold
            new Color(0.95f, 0.40f, 0.67f)  // Rose
        };

        private readonly Transform root;
        private readonly Transform reefRoot;
        private readonly FishModel[] models;
        private readonly bool ownsModels;
        private readonly FishVisual[] fish;
        private readonly FishVisual[] reefFish;
        private float elapsed;
        private float radius;
        private float orbitSpeed;
        private int colorOffset;
        private bool disposed;

        internal LagoonHotspotSchool(Transform school, GameObject[] prefabs, Material markerMaterial,
            Transform reefSchool, LagoonHotspotSchool modelSource)
        {
            fish = BindFish(school);
            if (fish == null)
                return;

            ownsModels = modelSource?.models == null;
            models = ownsModels ? CreateModels(prefabs, markerMaterial) : modelSource.models;
            if (models == null)
                return;

            root = school;
            reefFish = BindFish(reefSchool);

            if (reefFish != null)
            {
                reefRoot = reefSchool;
                SetFishModels(reefFish, ReefMix, 2, 0.85f);
                reefRoot.gameObject.SetActive(true);
            }
        }

        private static FishModel[] CreateModels(GameObject[] prefabs, Material markerMaterial)
        {
            if (prefabs == null || prefabs.Length != ModelLengths.Length)
                return null;

            Shader shader = markerMaterial != null ? markerMaterial.shader : null;
            if (shader == null || shader.name != LitShader)
                shader = Shader.Find(LitShader);
            if (shader == null)
                return null;

            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null || !prefab.TryGetComponent(out MeshFilter filter) ||
                    filter.sharedMesh == null || filter.sharedMesh.bounds.size.z <= 0f ||
                    !prefab.TryGetComponent(out MeshRenderer _))
                    return null;
            }

            var models = new FishModel[prefabs.Length];
            for (int i = 0; i < models.Length; i++)
            {
                Mesh mesh = prefabs[i].GetComponent<MeshFilter>().sharedMesh;
                Material[] imported = prefabs[i].GetComponent<MeshRenderer>().sharedMaterials;
                Material[] materials = CreateOpaqueMaterials(imported, shader, out Color?[] bodyColors);
                models[i] = new FishModel(mesh, materials, bodyColors, ModelLengths[i]);
            }

            return models;
        }

        internal void SetHotspot(Vector3 center, float hotspotRadius, LagoonHotspotTier tier)
        {
            if (root == null || disposed)
                return;

            int[] mix = tier switch
            {
                LagoonHotspotTier.Offshore => OffshoreMix,
                LagoonHotspotTier.Deep => DeepMix,
                _ => ShallowMix
            };

            root.SetPositionAndRotation(center, Quaternion.identity);
            radius = Mathf.Max(0.1f, hotspotRadius);
            orbitSpeed = tier == LagoonHotspotTier.Deep ? 0.63f : 0.80f;

            SetFishModels(fish, mix, colorOffset, 1f);
            colorOffset = (colorOffset + 1) % FishColors.Length;
            root.gameObject.SetActive(true);

            Update(0f);
        }

        internal void Update(float deltaTime)
        {
            if (root == null || disposed)
                return;

            elapsed += deltaTime;
            Swim(fish, new Vector2(radius, radius), 0.63f, orbitSpeed, Mathf.PI * 2f / FishCount);
            if (reefRoot != null)
                Swim(reefFish, new Vector2(8.25f, 2.4f), 0f, 0.34f, 0.31f);
        }

        private static FishVisual[] BindFish(Transform parent)
        {
            if (parent == null || parent.childCount != FishCount)
                return null;

            var school = new FishVisual[FishCount];
            for (int i = 0; i < school.Length; i++)
            {
                Transform fish = parent.GetChild(i);
                if (!fish.TryGetComponent(out MeshFilter filter) ||
                    !fish.TryGetComponent(out MeshRenderer renderer))
                    return null;

                school[i] = new FishVisual(filter, renderer);
            }

            return school;
        }

        private void SetFishModels(FishVisual[] school, int[] mix, int paletteOffset, float scale)
        {
            for (int i = 0; i < school.Length; i++)
            {
                Color color = FishColors[(paletteOffset + i) % FishColors.Length];
                school[i].SetModel(models[mix[i]], scale * (1f + 0.045f * (i - 2)), color);
            }
        }

        private void Swim(FishVisual[] school, Vector2 orbitRadius, float depth, float speed, float spacing)
        {
            for (int i = 0; i < school.Length; i++)
            {
                float angle = elapsed * speed + i * spacing;
                float sway = elapsed * 2.2f + i * 1.8f;
                float swimRadiusX = orbitRadius.x * (0.57f + 0.06f * (i % 3));
                float swimRadiusZ = orbitRadius.y * (0.43f + 0.05f * (i % 2));
                float x = Mathf.Cos(angle);
                float z = Mathf.Sin(angle);
                Vector3 position = new Vector3(
                    x * swimRadiusX,
                    -depth - 0.05f * i + Mathf.Sin(sway) * 0.045f,
                    z * swimRadiusZ);
                Vector3 heading = new Vector3(-z * swimRadiusX, 0f, x * swimRadiusZ);
                // The imported fish meshes face local -Z.
                Quaternion rotation = Quaternion.LookRotation(heading) *
                    Quaternion.Euler(0f, 180f + Mathf.Sin(sway * 2f) * 7f, Mathf.Sin(sway) * 5f);
                school[i].Pivot.SetLocalPositionAndRotation(position, rotation);
            }
        }

        public void Dispose()
        {
            if (disposed)
                return;

            disposed = true;
            if (root != null)
                root.gameObject.SetActive(false);
            if (reefRoot != null)
                reefRoot.gameObject.SetActive(false);
            if (!ownsModels || models == null)
                return;

            foreach (FishModel model in models)
            {
                foreach (Material material in model.Materials)
                    Object.Destroy(material);
            }
        }

        private static Material[] CreateOpaqueMaterials(Material[] imported, Shader shader, out Color?[] bodyColors)
        {
            var materials = new Material[imported.Length];
            bodyColors = new Color?[imported.Length];
            for (int i = 0; i < materials.Length; i++)
            {
                Material source = imported[i];
                Color color = Color.gray;
                bool isEye = false;
                if (source != null)
                {
                    if (source.HasProperty(BaseColor))
                        color = source.GetColor(BaseColor);
                    else if (source.HasProperty(LegacyColor))
                        color = source.GetColor(LegacyColor);

                    isEye = source.name.StartsWith("eyes", StringComparison.OrdinalIgnoreCase);
                }

                color.a = 1f;
                // The imported fish use pale undersides and darker body and fin materials.
                if (!isEye && color.maxColorComponent < 0.8f)
                    bodyColors[i] = color;

                var material = new Material(shader) { name = "Hotspot Fish " + (source != null ? source.name : i.ToString()) };
                material.SetColor(BaseColor, color);
                material.SetFloat(Smoothness, 0.18f);
                materials[i] = material;
            }
            return materials;
        }

        private sealed class FishModel
        {
            internal readonly Mesh Mesh;
            internal readonly Material[] Materials;
            internal readonly Color?[] BodyColors;
            internal readonly float Length;

            internal FishModel(Mesh mesh, Material[] materials, Color?[] bodyColors, float length)
            {
                Mesh = mesh;
                Materials = materials;
                BodyColors = bodyColors;
                Length = length;
            }
        }

        private sealed class FishVisual
        {
            internal readonly Transform Pivot;
            private readonly MeshFilter filter;
            private readonly MeshRenderer renderer;
            private readonly MaterialPropertyBlock colorBlock = new MaterialPropertyBlock();

            internal FishVisual(MeshFilter filter, MeshRenderer renderer)
            {
                Pivot = filter.transform;
                this.filter = filter;
                this.renderer = renderer;
            }

            internal void SetModel(FishModel model, float variation, Color tint)
            {
                filter.sharedMesh = model.Mesh;
                renderer.sharedMaterials = model.Materials;
                for (int i = 0; i < model.BodyColors.Length; i++)
                {
                    if (model.BodyColors[i] is Color baseColor)
                    {
                        // Carry the original light/dark markings into the new color.
                        float tone = Mathf.InverseLerp(0.22f, 0.45f, baseColor.maxColorComponent);
                        Color color = Color.Lerp(baseColor, tint * Mathf.Lerp(0.7f, 1f, tone), 0.78f);
                        color.a = 1f;
                        colorBlock.SetColor(BaseColor, color);
                        renderer.SetPropertyBlock(colorBlock, i);
                    }
                    else
                    {
                        renderer.SetPropertyBlock(null, i);
                    }
                }

                Pivot.localScale = Vector3.one * (model.Length * variation / model.Mesh.bounds.size.z);
            }
        }
    }
}
