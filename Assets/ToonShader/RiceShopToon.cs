using System.Collections.Generic;
using Oisiku.Boxes;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Oisiku
{
    // 추가: 공용 URP 설정을 바꾸지 않고 쌀가게 카메라에만 외곽선 패스를 등록한다.
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class RiceShopToon : MonoBehaviour
    {
        [Header("Scene Lighting")]
        [Tooltip("1이면 아래 공통 설정을 적용합니다. 0이면 개별 머티리얼 설정을 사용합니다.")]
        [SerializeField, Range(0, 1)] private float lightingOverride = 1f;
        [SerializeField] private Color lightTint = new Color(1f, 0.985f, 0.96f);
        [SerializeField] private Color shadowTint = new Color(0.68f, 0.74f, 0.91f);
        [SerializeField, Range(0, 1)] private float shadowStrength = 0.88f;
        [Tooltip("그림자에 주변광의 색이 섞이는 정도를 줄입니다.")]
        [SerializeField, Range(0, 1)] private float ignoreIndirect = 0.6f;
        [SerializeField, Range(0, 2)] private float brightness = 1f;
        [SerializeField, Range(0, 2)] private float contrast = 1f;

        [Header("Wrapped Shading")]
        [SerializeField, Range(0, 2)] private float lightWrap = 0.35f;
        [SerializeField, Range(0, 1)] private float wrapNormalization = 0.22f;
        [Tooltip("두 경계 사이가 좁을수록 그림자가 선명해집니다.")]
        [SerializeField, Range(0, 0.999f)] private float gradientStart = 0.31f;
        [SerializeField, Range(0.001f, 1)] private float gradientEnd = 0.64f;

        [Header("Surface Highlights")]
        [SerializeField, Range(0, 1)] private float highlightStrength = 0.12f;
        [SerializeField] private Color rimColor = new Color(0.96f, 0.95f, 1f);
        [SerializeField, Range(0, 1)] private float rimStrength = 0.09f;
        [SerializeField, Range(1, 8)] private float rimPower = 3.5f;

        private static readonly int WeightId = Shader.PropertyToID("_YummyLightingWeight");
        private static readonly int ShadowId = Shader.PropertyToID("_YummyShadowTint");
        private static readonly int LightId = Shader.PropertyToID("_YummyLightTint");
        private static readonly int RimId = Shader.PropertyToID("_YummyRimColor");
        private static readonly int BandId = Shader.PropertyToID("_YummyBand");
        private static readonly int ToneId = Shader.PropertyToID("_YummyTone");
        private static readonly int ShineId = Shader.PropertyToID("_YummyShine");

        private void OnValidate()
        {
            gradientEnd = Mathf.Max(gradientStart + 0.001f, gradientEnd);
        }

        // 전역 벡터는 머티리얼의 Color 속성과 달리 작업 색 공간으로 직접 변환한다.
        private static Vector4 WorkingColor(Color color) =>
            QualitySettings.activeColorSpace == ColorSpace.Linear ? color.linear : color;

        private void ApplyLighting()
        {
            Shader.SetGlobalFloat(WeightId, lightingOverride);
            Shader.SetGlobalVector(ShadowId, WorkingColor(shadowTint));
            Shader.SetGlobalVector(LightId, WorkingColor(lightTint));
            Shader.SetGlobalVector(RimId, WorkingColor(rimColor));
            Shader.SetGlobalVector(BandId, new Vector4(lightWrap, wrapNormalization, gradientStart, gradientEnd));
            Shader.SetGlobalVector(ToneId, new Vector4(shadowStrength, ignoreIndirect, brightness, contrast));
            Shader.SetGlobalVector(ShineId, new Vector4(highlightStrength, rimStrength, rimPower, 0f));
        }

        private void ResetLighting(ScriptableRenderContext context, Camera view)
        {
            Shader.SetGlobalFloat(WeightId, 0f);
        }

        [Header("Scene Outlines")]
        [Tooltip("쌀가게의 모델 외곽선을 한 번에 켜거나 끕니다.")]
        [SerializeField] private bool outlines = true;
        [Tooltip("재질의 Outline Width에 곱하는 배율입니다. 1은 재질 기본값입니다.")]
        [SerializeField, Range(0, 3)] private float outlineScale = 1f;
        [Tooltip("재질의 선 색에 곱하는 색입니다. 흰색은 재질 색을 유지합니다.")]
        [SerializeField] private Color outlineTint = Color.white;

        [System.Serializable]
        private struct IngredientMaterial
        {
            public Material source;
            public Material toon;
        }

        [Header("Ingredient Deliveries")]
        [SerializeField] private StoreKitchen kitchen;
        [SerializeField] private IngredientMaterial[] ingredients;

        private static readonly int ScaleId = Shader.PropertyToID("_YummyOutlineScale");
        private static readonly int TintId = Shader.PropertyToID("_YummyOutlineTint");
        private readonly Dictionary<Material, Material> variants = new();
        private readonly HashSet<IngredientContainer> converted = new();
        private readonly List<MeshRenderer> renderers = new();
        private readonly List<Material> slots = new();
        private RenderObjectsPass outlinePass;

        private void OnEnable()
        {
            outlinePass = new RenderObjectsPass("Rice Shop Outlines", RenderPassEvent.AfterRenderingOpaques,
                new[] { "YummyOutline" }, RenderQueueType.Opaque, ~0, new RenderObjects.CustomCameraSettings());
            RenderPipelineManager.beginCameraRendering += PrepareCamera;
            RenderPipelineManager.endCameraRendering += ResetLighting;

            variants.Clear();
            if (ingredients == null) return;
            foreach (var pair in ingredients)
                if (pair.source && pair.toon) variants[pair.source] = pair.toon;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= PrepareCamera;
            RenderPipelineManager.endCameraRendering -= ResetLighting;
            Shader.SetGlobalFloat(WeightId, 0f);
            converted.Clear();
            variants.Clear();
            renderers.Clear();
            slots.Clear();
        }

        private void PrepareCamera(ScriptableRenderContext context, Camera view)
        {
            if (!view) return;
            if (view.cameraType == CameraType.SceneView)
            {
                if (SceneManager.GetActiveScene() != gameObject.scene) return;
            }
            else if (view.cameraType != CameraType.Game || view.gameObject.scene != gameObject.scene)
                return;

            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset pipeline) return;
            var renderer = view.TryGetComponent<UniversalAdditionalCameraData>(out var data)
                ? data.scriptableRenderer : pipeline.scriptableRenderer;
            if (renderer == null) return;
            ApplyLighting();
            if (!outlines || outlineScale <= 0) return;
            Shader.SetGlobalFloat(ScaleId, outlineScale);
            Shader.SetGlobalColor(TintId, outlineTint);
            renderer.EnqueuePass(outlinePass);
        }

        // 재료는 배송 시 상자 안에 비활성 상태로 생성된다. 새 상자만 한 번 처리하고
        // 이후 진열대나 쟁반으로 이동할 때는 같은 공유 재질과 기존 색상 데이터를 유지한다.
        private void LateUpdate()
        {
            if (!Application.IsPlaying(gameObject) || !kitchen || variants.Count == 0) return;
            foreach (var container in kitchen.Containers)
            {
                if (!container || container.IsShelf || !converted.Add(container)) continue;
                container.GetComponentsInChildren(true, renderers);
                foreach (var part in renderers)
                {
                    part.GetSharedMaterials(slots);
                    bool changed = false;
                    for (int i = 0; i < slots.Count; i++)
                    {
                        if (!slots[i] || !variants.TryGetValue(slots[i], out var toon)) continue;
                        slots[i] = toon;
                        changed = true;
                    }
                    if (changed) part.SetSharedMaterials(slots);
                }
                renderers.Clear();
                slots.Clear();
            }
            if (Time.frameCount % 120 == 0) converted.RemoveWhere(item => !item);
        }
    }
}
